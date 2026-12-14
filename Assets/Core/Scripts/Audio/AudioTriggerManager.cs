using Core.Scripts.Character.Input;
using Core.Scripts.Common;
using Core.Scripts.Networking.CharacterPresentation;
using Core.Scripts.SO.Effects;
using Core.Scripts.SO.Platform;
using Mirror;
using UnityEngine;

namespace Core.Scripts.Audio
{
    /// <summary>将攻击表现与本地测试输入转换为音频请求。</summary>
    public class AudioTriggerManager : MonoBehaviour
    {

        [SerializeField] private FeedbackEventSO feedbackEvent;
        [SerializeField] private DestructionEventSO destructionEvent;
        private readonly CharacterInputReader input = new();

        private void Awake()
        {
            ValidateReferences();
        }

        // 必填引用只校验一次：缺失时按字段名断言，运行时调用点直接解引用。
        private void ValidateReferences()
        {
            Debug.Assert(destructionEvent, "音效需要攻击表现事件。", this);
            Debug.Assert(feedbackEvent != null,
                $"{nameof(feedbackEvent)} 未指定：按键反馈不会播放也不会同步。", this);
        }

        /// <summary>订阅本地结算与远端重播共用的命中事件。</summary>
        private void OnEnable() => destructionEvent.DestructionEvent += OnDestruction;

        /// <summary>按攻击表现类型请求一次空间音效。</summary>
        /// <param name="hit">携带攻击类型和真实世界接触点的结算结果。</param>
        private void OnDestruction(AttackRequestPack hit)
        {
            // 命中包已经同步位置，音频管理器只需在本机播放。
            if (!TryResolveAudioType(hit.AttackType, out AudioType audioType))
            {
                return;
            }

            feedbackEvent.RequestAudio(new AudioRequest(audioType, hit.WorldHitPoint));
        }

        /// <summary>把攻击表现类型映射到音效类型：油桶爆炸用爆炸音效，普通攻击破坏用岩石碎裂音效。</summary>
        /// <param name="attackType">本地或远端命中事件中的攻击类型。</param>
        /// <param name="audioType">对应的本机音效类型，未映射时为 None。</param>
        /// <returns>该次命中需要播放音效时为真。</returns>
        private static bool TryResolveAudioType(AttackType attackType, out AudioType audioType)
        {
            switch (attackType)
            {
                case AttackType.BarrelExplosion:
                    audioType = AudioType.BarrelExplosion;
                    return true;
                case AttackType.Explosion:
                    audioType = AudioType.RockBroken;
                    return true;
                default:
                    audioType = AudioType.None;
                    return false;
            }
        }

        private void OnDisable()
        {
            destructionEvent.DestructionEvent -= OnDestruction;
            // 输入对象持有 Unity Input System 资源，组件停用时释放，避免重复启用后产生多份输入状态。
            input.Dispose();
        }

        private void Update()
        {
            if (!input.TestPressed)
            {
                return;
            }

            GameObject source = ResolvePlayer();
            if (source == null)
            {
                return;
            }

            // 由 AudioPlayerManager 统一负责本地播放和网络转发。
            feedbackEvent.RequestAudio(new AudioRequest(AudioType.Hurt, source.transform.position));
        }

        private GameObject ResolvePlayer()
        {
            if (NetworkClient.isConnected)
            {
                // 联机模式使用当前连接的本地玩家对象，不能使用场景中预先配置的单机角色引用。
                // 玩家尚未生成时为空属于合法连接状态，调用方跳过本次触发即可。
                NetworkIdentity localPlayer = NetworkClient.localPlayer;
                return localPlayer != null ? localPlayer.gameObject : null;
            }

            // 单机模式的角色由常驻场景的管理器维护，管理器缺失按必需依赖直接失败。
            return NetworkCharacterManager.RequiredInstance.StandalonePlayer;
        }
    }
}
