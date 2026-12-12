using System.Collections;
using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.Networking.Sync;
using Core.Scripts.SO;
using Mirror;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;

namespace Core.Scripts.Audio
{
    /// <summary>
    /// 全局音频管理：统一响应音效请求，按枚举从 AudioConfigSO 取片段并交给 AudioPlayer 对象池播放；
    /// 背景音乐使用独立音源做淡入淡出，场景加载完成时播放加载音效。
    /// 常驻场景承载，随常驻场景长期存在。
    /// </summary>
    public class AudioPlayerManager : YSingleton<AudioPlayerManager>
    {
        [Header("配置")] [Tooltip("按音效与背景音乐枚举查找片段；音效条目按配置的随机或顺序方式选取片段。")] [FormerlySerializedAs("config")] [SerializeField]
        private AudioConfigSO audioConfig;

        [Tooltip("按需扩容时使用的播放器总数上限，包含正在播放与池内空闲的实例。")] [FormerlySerializedAs("maxPoolSize")] [SerializeField]
        private int maxAudioPlayerCount = 16;

        [Tooltip("启动时预先创建的音效播放器数量。预热按此数量执行，请与池容量配合配置。")] [FormerlySerializedAs("warmupCount")] [SerializeField]
        private int prewarmAudioPlayerCount = 4;

        [Header("背景音乐")]
        [Tooltip("旧音乐淡出与新音乐淡入各自的时长，单位为秒，随游戏时间缩放。")]
        [FormerlySerializedAs("crossfadeDuration")]
        [SerializeField]
        private float bgmFadeDuration = 1f;

        [Header("启动")] [Tooltip("启动时自动播放的背景音乐类型。设为默认类型时不自动播放。")] [FormerlySerializedAs("startupBGM")] [SerializeField]
        private BGMType startupBgmType = BGMType.Gaming;

        [Header("场景事件")] [Tooltip("订阅场景加载完成事件，每次收到通知时播放 LoadScene 音效。")] [SerializeField]
        private SceneLoadedEventSO sceneLoadedEvent;

        [Header("音效请求")] [Tooltip("接收其他模块发布的音效播放请求。")] [SerializeField]
        private FeedbackEventSO audioRequestEvent;

        [Header("音量")] [Tooltip("音效开始播放时使用的音量。")] [Range(0f, 1f)]
        public float sfxVolume = 0.5f;

        [Tooltip("背景音乐淡入的目标音量，淡入完成后保留该音量。")] [Range(0f, 1f)]
        public float bgmVolume = 0.5f;

        // 背景音乐独占一个循环音源，切换时先淡出旧片段，再淡入新片段。
        private AudioSource bgmSource;

        // 队列保存待复用的音效播放器；总创建数还包含正在播放的实例。
        private Queue<AudioPlayer> availableAudioPlayers = new();
        private readonly HashSet<AudioPlayer> activeExplosions = new();
        private int createdAudioPlayerCount;

        // 顺序模式按音效类型累计播放序号，随机模式读取后忽略。
        private readonly Dictionary<AudioType, int> sfxSequenceIndices = new();

        // 记录最近一次接受的背景音乐类型与当前切换协程。
        private BGMType currentBgmType;
        private Coroutine bgmFadeCoroutine;

        // 缓存当前本地网络玩家及其音频转发组件，玩家身份变化时重新获取。
        private NetworkIdentity cachedLocalPlayer;
        private NetworkAudioPlayer cachedNetworkAudioPlayer;

        /// <summary>在单例注册完成后校验必填引用，再创建背景音乐音源。</summary>
        protected override void OnSingletonInitialized()
        {
            ValidateReferences();

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
        }

        // 必填引用只在这里校验一次：缺失时按字段名断言，后续调用点直接解引用，不再逐处判空。
        private void ValidateReferences()
        {
            Debug.Assert(audioConfig != null,
                $"{nameof(audioConfig)} 未指定：音效与 BGM 全部无法播放。", this);
            Debug.Assert(sceneLoadedEvent != null,
                $"{nameof(sceneLoadedEvent)} 未指定：场景加载音效不会播放。", this);
            Debug.Assert(audioRequestEvent != null,
                $"{nameof(audioRequestEvent)} 未指定：外部音效请求不会处理。", this);
        }

        private void OnEnable()
        {
            sceneLoadedEvent.SceneLoadedEvent += OnSceneLoaded;
            audioRequestEvent.AudioRequested += OnAudioRequested;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void Start()
        {
            Prewarm();

            // 启动时自动播放全局 BGM（AudioConfig 未配置该类型时安全跳过）
            if (startupBgmType != BGMType.Default)
            {
                PlayBGM(startupBgmType);
            }
        }

        private void OnDisable()
        {
            sceneLoadedEvent.SceneLoadedEvent -= OnSceneLoaded;
            audioRequestEvent.AudioRequested -= OnAudioRequested;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        /// <summary>卸载场景时回收绑定世界命中点的爆炸音源，保留其他音效和音乐。</summary>
        /// <param name="scene">触发清理的卸载场景。</param>
        private void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene)
        {
            // 播放器归还时同步从集合移除，使用快照避免遍历期间修改集合。
            if (activeExplosions.Count == 0) return;
            foreach (AudioPlayer player in new List<AudioPlayer>(activeExplosions))
                player.StopAndReturn();
        }

        /// <summary>播放收到的音效请求，并在联机时交由本地玩家同步给其他客户端。</summary>
        private void OnAudioRequested(AudioRequest request)
        {
            // 先由统一管理器本地播放，保证反馈不等待网络往返。
            PlaySfx(request.AudioType, request.WorldPosition);

            // 破坏表现与拾取反馈只在本机播放，再转发会重复或在其他客户端产生不存在的拾取。
            if (!IsLocalOnlyAudio(request.AudioType))
                ForwardAudioRequestToNetworkPlayer(request);
        }

        /// <summary>只在本机播放的音效：破坏表现由各客户端各自发布，拾取是客户端本地反馈。</summary>
        /// <param name="audioType">本次播放请求的音效类型。</param>
        /// <returns>音效位置已随命中消息同步或只属于本机时为真。</returns>
        private static bool IsLocalOnlyAudio(AudioType audioType)
        {
            return audioType == AudioType.BarrelExplosion
                   || audioType == AudioType.RockBroken
                   || audioType == AudioType.PickUp;
        }

        /// <summary>按本地玩家身份刷新网络组件缓存，并将音效请求转交给网络播放器。</summary>
        private void ForwardAudioRequestToNetworkPlayer(AudioRequest request)
        {
            // 单机或本地玩家尚未生成时清空缓存，不执行网络转发。
            NetworkIdentity localPlayer = NetworkClient.localPlayer;
            if (!NetworkClient.isConnected || localPlayer == null)
            {
                cachedLocalPlayer = null;
                cachedNetworkAudioPlayer = null;
                return;
            }

            // 本地玩家变化时才查找组件；组件自身校验 Ready 状态后发送 Command。
            if (cachedLocalPlayer != localPlayer)
            {
                cachedLocalPlayer = localPlayer;
                cachedNetworkAudioPlayer = localPlayer.GetComponentInChildren<NetworkAudioPlayer>(true);
            }

            if (cachedNetworkAudioPlayer != null)
            {
                cachedNetworkAudioPlayer.SendAudioRequest(request);
            }
        }

        /// <summary>场景加载完成时播放统一的加载音效。</summary>
        private void OnSceneLoaded(GameSceneSO currentScene)
        {
            PlaySfx(AudioType.LoadScene);
        }

        /// <summary>根据音效枚举播放</summary>
        /// <param name="audioType">配置表中的音效类型，片段由配置表选取。</param>
        /// <param name="worldPosition">传入世界坐标时在该位置播放 3D 音效，省略时播放 2D 音效。</param>
        public void PlaySfx(AudioType audioType, Vector3? worldPosition = null)
        {
            AudioClip sfxClip = audioConfig.GetSFXClip(audioType, TakeSequenceIndex(audioType));
            if (sfxClip == null)
                return;

            AudioPlayer audioPlayer = GetPlayer();
            if (audioPlayer == null)
                return;
            if (audioType == AudioType.BarrelExplosion) activeExplosions.Add(audioPlayer);
            audioPlayer.Play(sfxClip, sfxVolume, worldPosition: worldPosition);
        }

        /// <summary>取出该音效类型的下一个播放序号，并推进按类型维护的游标。</summary>
        private int TakeSequenceIndex(AudioType audioType)
        {
            sfxSequenceIndices.TryGetValue(audioType, out int sequenceIndex);
            sfxSequenceIndices[audioType] = sequenceIndex + 1;
            return sequenceIndex;
        }

        /// <summary>停止子节点中的所有音效播放器，并通过播放器自身的流程归还对象池。</summary>
        public void StopAllSfx()
        {
            foreach (var audioPlayer in GetComponentsInChildren<AudioPlayer>(true))
            {
                audioPlayer.StopAndReturn();
            }
        }

        /// <summary>播放 BGM（带淡入淡出）</summary>
        /// <param name="bgmType">配置表中的背景音乐类型，当前类型正在播放时保持原曲。</param>
        public void PlayBGM(BGMType bgmType)
        {
            if (bgmType == currentBgmType && bgmSource.isPlaying)
            {
                return;
            }

            AudioClip bgmClip = audioConfig.GetBGMClip(bgmType);
            if (bgmClip == null)
            {
                return;
            }

            // 新请求接替正在执行的切换，从音源当前音量继续淡出。
            if (bgmFadeCoroutine != null)
            {
                StopCoroutine(bgmFadeCoroutine);
            }

            bgmFadeCoroutine = StartCoroutine(CrossfadeBGM(bgmClip));
            currentBgmType = bgmType;
        }

        /// <summary>中止背景音乐切换并立即停止当前音乐。</summary>
        public void StopBGM()
        {
            if (bgmFadeCoroutine != null)
            {
                StopCoroutine(bgmFadeCoroutine);
                bgmFadeCoroutine = null;
            }

            bgmSource.Stop();
        }

        /// <summary>使用同一音源依次完成旧片段淡出、片段替换与新片段淡入。</summary>
        private IEnumerator CrossfadeBGM(AudioClip nextBgmClip)
        {
            // Time.deltaTime 让淡入淡出随游戏时间推进，游戏暂停时也暂停计时。
            if (bgmSource.isPlaying && bgmSource.clip != null)
            {
                float fadeOutStartVolume = bgmSource.volume;
                float fadeOutElapsed = 0f;
                while (fadeOutElapsed < bgmFadeDuration)
                {
                    fadeOutElapsed += Time.deltaTime;
                    bgmSource.volume = Mathf.Lerp(fadeOutStartVolume, 0f, fadeOutElapsed / bgmFadeDuration);
                    yield return null;
                }

                bgmSource.Stop();
            }

            bgmSource.clip = nextBgmClip;
            bgmSource.volume = 0f;
            bgmSource.Play();

            float fadeInElapsed = 0f;
            while (fadeInElapsed < bgmFadeDuration)
            {
                fadeInElapsed += Time.deltaTime;
                bgmSource.volume = Mathf.Lerp(0f, bgmVolume, fadeInElapsed / bgmFadeDuration);
                yield return null;
            }

            // 循环退出时明确写入目标音量，消除逐帧插值的尾差。
            bgmSource.volume = bgmVolume;
            bgmFadeCoroutine = null;
        }

        /// <summary>按预热数量创建空闲播放器，集中挂在管理器节点下。</summary>
        private void Prewarm()
        {
            for (int audioPlayerIndex = 0; audioPlayerIndex < prewarmAudioPlayerCount; audioPlayerIndex++)
            {
                var audioPlayerObject = new GameObject("AudioPlayer");
                audioPlayerObject.transform.SetParent(transform);
                var audioPlayer = audioPlayerObject.AddComponent<AudioPlayer>();
                audioPlayer.Init(this);
                audioPlayer.StopAllCoroutines();
                audioPlayerObject.SetActive(false);
                availableAudioPlayers.Enqueue(audioPlayer);
                createdAudioPlayerCount++;
            }
        }

        /// <summary>优先复用池内播放器，容量允许时创建新实例。</summary>
        /// <returns>可用播放器；池内无可用实例且容量已满时返回空，跳过本次音效。</returns>
        private AudioPlayer GetPlayer()
        {
            if (availableAudioPlayers.Count > 0)
            {
                var audioPlayer = availableAudioPlayers.Dequeue();
                if (audioPlayer != null)
                {
                    return audioPlayer;
                }
            }

            if (createdAudioPlayerCount < maxAudioPlayerCount)
            {
                var audioPlayerObject = new GameObject("AudioPlayer");
                audioPlayerObject.transform.SetParent(transform);
                var audioPlayer = audioPlayerObject.AddComponent<AudioPlayer>();
                audioPlayer.Init(this);
                createdAudioPlayerCount++;
                return audioPlayer;
            }

            return null;
        }

        /// <summary>由 AudioPlayer 在播放结束或主动停止时调用，停用实例并归还队列。</summary>
        /// <param name="audioPlayer">由当前管理器创建、需要回收的音效播放器。</param>
        public void ReturnPlayer(AudioPlayer audioPlayer)
        {
            if (audioPlayer == null || !audioPlayer.gameObject.activeSelf)
            {
                return;
            }

            // 结束播放器的等待协程后再入队，避免等待结束回调再次归还同一实例。
            activeExplosions.Remove(audioPlayer);
            audioPlayer.StopAllCoroutines();
            audioPlayer.gameObject.SetActive(false);
            audioPlayer.transform.SetParent(transform);

            availableAudioPlayers.Enqueue(audioPlayer);
        }
    }
}
