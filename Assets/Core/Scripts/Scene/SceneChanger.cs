using System.Collections;
using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.SO.Common;
using Core.Scripts.SO.Scene;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Core.Scripts.Scene
{
    /// <summary>
    /// 场景切换管理器：负责场景组的加载、卸载和过渡动画。
    /// 切换的唯一入口是 <see cref="RequestSceneLoad"/>：先广播 loadEventSO，
    /// 让订阅方在切换开始前同步收尾，再执行切换流程；先后顺序就是入口内两条语句的顺序。
    /// 采用多场景加载：每次请求针对一个完整 Additive 场景组，整组卸载旧内容场景后按顺序加载；
    /// PersistentSceneRegistry 注册的常驻场景不参与卸载。
    /// </summary>
    public class SceneChanger : YSingleton<SceneChanger>
    {
        /// <summary>玩家初始位置</summary>
        [SerializeField] private Vector3 initialPosition = Vector3.zero;

        [Tooltip("启动时自动加载的初始场景组。按列表顺序以 Additive 模式加载，通常配置为菜单场景组。")] [SerializeField]
        private List<GameSceneSO> firstSceneToLoad = new();

        [Header("过渡设置")] [SerializeField, Min(1f)] private float fadeDuration = 1f;

        /// <summary>过渡动画播放器数组</summary>
        [SerializeField] private CanvasGroup fadeCanva;

        [SerializeField] private Animator[] transitionImagesDuringFade;
        
        [Header("事件")] [SerializeField] private SceneLoadEventSO loadEventSO;

        /// <summary>重试请求事件：死亡后重载当前场景组，由 RetryButton 广播</summary>
        [SerializeField] private VoidEventSO retryEventSO;

        [SerializeField] private SceneLoadedEventSO sceneLoadedEvent;
        [SerializeField] private PlayerSpawnEventSO playerSpawnEvent;


        /// <summary>当前已加载的内容场景组（不含常驻场景）</summary>
        private readonly List<LoadedScene> currentScenes = new();

        /// <summary>关联场景配置资产与其当前加载的 Unity 场景实例。</summary>
        private class LoadedScene
        {
            public readonly GameSceneSO Asset;
            public readonly UnityEngine.SceneManagement.Scene SceneInstance;
            //这是运行时实例化后的场景对象的引用，用于卸载时直接取 SceneInstance 调 SceneManager.UnloadSceneAsync,而不是反查

            public LoadedScene(GameSceneSO asset, UnityEngine.SceneManagement.Scene instance)
            {
                Asset = asset;
                SceneInstance = instance;
            }
        }

        /// <summary>接收一次 Additive 加载完成通知，按场景名挑出本次加载的实例。</summary>
        private class AdditiveLoadCapture
        {
            private readonly string sceneName;

            /// <summary>本次加载到的场景实例；没有收到通知时保持无效场景。</summary>
            public UnityEngine.SceneManagement.Scene Loaded { get; private set; }

            public AdditiveLoadCapture(string sceneName)
            {
                this.sceneName = sceneName;
            }

            public void OnSceneLoaded(UnityEngine.SceneManagement.Scene instance, LoadSceneMode mode)
            {
                if (mode == LoadSceneMode.Additive && instance.name == sceneName)
                    Loaded = instance;
            }
        }

        /// <summary>最近一次整组加载完成后的首个内容场景，供 GetCurrentScene/GetCurrentGameScene 回读</summary>
        private GameSceneSO currentScene;

        /// <summary>已加载的场景对象</summary>
        private UnityEngine.SceneManagement.Scene loadedScene;

        private bool isInitialScene = true;

        /// <summary>
        /// 获取当前活动场景
        /// </summary>
        /// <returns>当前场景对象</returns>
        public UnityEngine.SceneManagement.Scene GetCurrentScene()
        {
            return loadedScene.IsValid() && loadedScene.isLoaded
                ? loadedScene
                : SceneManager.GetActiveScene();
        }

        // 供存档系统在切场前读取当前场景 SO。
        public GameSceneSO GetCurrentGameScene()
        {
            return currentScenes.Count > 0 ? currentScenes[0].Asset : null;
        }

        /// <summary>
        /// 当前已加载的场景组副本（整组重载用；
        /// 返回副本是因为本类加载流程中会 Clear 原列表，不能把原引用传回去）。
        /// </summary>
        public List<GameSceneSO> GetCurrentScenes()
        {
            var scenes = new List<GameSceneSO>(currentScenes.Count);
            foreach (LoadedScene scene in currentScenes)
                scenes.Add(scene.Asset);
            return scenes;
        }

        /// <summary>
        /// 启用时订阅重试事件
        /// </summary>
        private void OnEnable()
        {
            // 重试是外部输入，经事件订阅；加载执行由 RequestSceneLoad 直接调用
            retryEventSO.VoidEvent += OnRetryRequest;
        }

        private void OnDisable()
        {
            retryEventSO.VoidEvent -= OnRetryRequest;
        }

        /// <summary>
        /// 场景切换的唯一入口：先广播，后执行。
        /// Raise 同步调用所有订阅方的处理器并等它们全部返回，订阅方在切换开始前完成收尾；
        /// 随后才执行本类的切换流程，两步的先后就是本方法内语句的先后。
        /// 触发场景切换必须调用本方法。直接 Raise loadEventSO 只会通知订阅方，不会切场景。
        /// </summary>
        public void RequestSceneLoad(List<GameSceneSO> scenes, Vector3 position, bool isToFade)
        {
            loadEventSO.RaiseLoadRequestEvent(scenes, position, isToFade);
            OnLoadRequestEvent(scenes, position, isToFade);
        }

        /// <summary>
        /// 首个场景组请求放在 Start：同批所有 Awake/OnEnable 已跑完，
        /// TimeManager 实例与 UIManager 的事件订阅必然就绪，广播不漏听众。
        /// </summary>
        private void Start()
        {
            RequestSceneLoad(firstSceneToLoad, Vector3.zero, false);
        }

        /// <summary>
        /// 播放过渡动画
        /// </summary>
        /// <param name="animName">动画状态名称（FadeIn/FadeOut）</param>
        private void PlayLoadingAnimation(string animName)
        {
            fadeCanva.alpha = 1;
            if (transitionImagesDuringFade == null)
            {
                return;
            }

            foreach (Animator transitionImage in transitionImagesDuringFade)
            {
                transitionImage.Play(animName);
            }
        }

        /// <summary>
        /// 加载请求的执行段，由 RequestSceneLoad 在广播完成后调用。
        /// 暂停操作与玩法收尾，播放淡入过渡，并启动切场总协程。
        /// </summary>
        /// <param name="scenes">目标场景组</param>
        /// <param name="newPosition">玩家新位置</param>
        /// <param name="isToFade">是否显示过渡动画</param>
        private void OnLoadRequestEvent(List<GameSceneSO> scenes, Vector3 newPosition, bool isToFade)
        {
            if (scenes == null || scenes.Count == 0)
                return;

            ForbidInput();
            TimeManager.RequiredInstance.PauseGame();

            Vector3 targetPosition = newPosition == Vector3.zero ? GetInitialPosition(scenes) : newPosition;
            // 传入位置为零向量时使用目标场景组预设的初始位置。
            if (isToFade && !isInitialScene)
            {
                PlayLoadingAnimation("FadeIn");
            }

            StartCoroutine(ChangeScenesRoutine(scenes, targetPosition, isToFade)); //启动切场总协程
        }

        /// <summary>
        /// 切场总流程：先卸载当前内容场景组，再加载目标场景组。
        /// 每次 yield return 都等待整个子协程结束，包含子协程内部的跨帧等待。
        /// </summary>
        /// <param name="targetScenes">目标场景组</param>
        /// <param name="targetPosition">目标场景组加载后的玩家位置</param>
        /// <param name="targetFade">是否在加载完成时播放淡出动画</param>
        private IEnumerator ChangeScenesRoutine(
            List<GameSceneSO> targetScenes,
            Vector3 targetPosition,
            bool targetFade)
        {
            yield return UnloadCurrentScenes(targetFade);
            yield return LoadScenesRoutine(
                targetScenes, targetPosition, targetFade);
        }

        /// <summary>场景组的默认出生点：取首个有效场景 SO 的初始位置。</summary>
        private Vector3 GetInitialPosition(List<GameSceneSO> scenes)
        {
            foreach (GameSceneSO scene in scenes)
            {
                if (scene != null)
                    return scene.initialPosition;
            }

            return Vector3.zero;
        }

        /// <summary>
        /// 重试请求回调：重载当前所在场景组。
        /// 位置传零向量，复用 OnLoadRequestEvent 的初始位置兜底；
        /// 回血、复活玩家与收起 GameOver 面板由本次加载流程统一处理，本回调只发起重载请求。
        /// </summary>
        private void OnRetryRequest()
        {
            RequestSceneLoad(GetCurrentScenes(), Vector3.zero, true);
        }

        /// <summary>
        /// 卸载当前内容场景组，保留注册的常驻场景。
        /// 先等淡入过渡播完，再逐个等待异步卸载完成，卸载在黑屏内进行。
        /// </summary>
        /// <param name="targetFade">本次切换是否播放过渡动画</param>
        private IEnumerator UnloadCurrentScenes(bool targetFade)
        {
            // 淡入由请求段在启动本协程前播放，这里等它播完再碰场景，卸载与加载都在黑屏内完成。
            if (targetFade && !isInitialScene)
                yield return new WaitForSecondsRealtime(fadeDuration);

            for (int i = currentScenes.Count - 1; i >= 0; i--)
            {
                LoadedScene scene = currentScenes[i];
                UnityEngine.SceneManagement.Scene loaded = scene.SceneInstance;

                if (PersistentSceneRegistry.IsPersistent(scene.Asset) ||
                    PersistentSceneRegistry.IsPersistent(loaded.name))
                {
#if UNITY_EDITOR
                    Debug.LogWarning(
                        $"[SceneChanger] Skipped unload of registered persistent scene '{loaded.name}'.");
#endif
                    currentScenes.RemoveAt(i);
                    continue;
                }

                if (loaded.IsValid() && loaded.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(loaded);

                currentScenes.RemoveAt(i);
            }
        }

        /// <summary>
        /// 由切场总流程在卸载协程结束后调用，按列表顺序以 Additive 模式加载场景组，
        /// 全部完成后调用 OnLoadCompleted。
        /// 禁止裸调用：必须经 RequestSceneLoad 入口先广播订阅方再执行，
        /// 否则订阅者收不到切换通知。
        /// </summary>
        private IEnumerator LoadScenesRoutine(
            List<GameSceneSO> targetScenes,
            Vector3 targetPosition,
            bool targetFade)
        {
            GameSceneSO firstLoaded = null;
            foreach (GameSceneSO scene in targetScenes)
            {
                if (scene == null || string.IsNullOrEmpty(scene.sceneName))
                    continue;

                // 每次加载用一个捕获对象接收场景实例，两个加载协程重叠时互不影响。
                AdditiveLoadCapture capture = new(scene.sceneName);

                // 保存本次加载通知中的实际实例，避免同名的未加载条目干扰查找。
                SceneManager.sceneLoaded += capture.OnSceneLoaded;
                try
                {
                    AsyncOperation loadOperation =
                        SceneManager.LoadSceneAsync(scene.sceneName, LoadSceneMode.Additive);
                    while (loadOperation != null && !loadOperation.isDone)
                        yield return null;
                }
                finally
                {
                    SceneManager.sceneLoaded -= capture.OnSceneLoaded;
                }

                if (firstLoaded == null)
                {
                    firstLoaded = scene;
                    loadedScene = capture.Loaded;
                }

                currentScenes.Add(new LoadedScene(scene, capture.Loaded));
            }

            OnLoadCompleted(firstLoaded, targetFade, targetPosition);
        }


        /// <summary>
        /// 场景组加载完成回调
        /// 更新当前场景引用，播放淡出动画
        /// </summary>
        /// <param name="loadedTarget">本次加载的场景组首个场景</param>
        /// <param name="targetFade">本次加载是否需要播放淡出动画</param>
        /// <param name="targetPosition">加载后再设置玩家位置</param>
        private void OnLoadCompleted(GameSceneSO loadedTarget, bool targetFade, Vector3 targetPosition)
        {
            // 不变量：currentScene 赋值必须在 sceneLoadedEvent 广播之前——
            // 订阅方（画布管理器/存档系统等）经 GetCurrentGameScene() 回读
            currentScene = loadedTarget;
            if (targetFade && !isInitialScene)
            {
                PlayLoadingAnimation("FadeOut");
            }

            isInitialScene = false;
            sceneLoadedEvent.RaiseSceneLoadedEvent(currentScene);
            AllowInput();
            TimeManager.RequiredInstance.ForceResumeGame();
            // 出生位置经事件广播，场景加载完成后由玩家预制件上的接收器自行应用。
            playerSpawnEvent.OnPlayerSpawn(targetPosition != Vector3.zero ? targetPosition : initialPosition);
        }

        private void ForbidInput()
        {
            // 框架不依赖具体玩法；宿主项目可重写此方法禁用玩家输入。
        }

        private void AllowInput()
        {
            // 框架不依赖具体玩法；宿主项目可重写此方法恢复玩家输入。
        }
    }
}