using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.SO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Core.Scripts.VoxelPlatform.Destruction
{
    /// <summary>一次攻击破坏的结算结果。</summary>
    public readonly struct AttackResult
    {
        /// <summary>本次射线命中的世界坐标点，用作表现中心；射线未命中有效平台时为空。</summary>
        public Vector3? HitPoint { get; }

        /// <summary>本次破坏结算使用的命中方块世界中心；射线未解析到方块时为空。</summary>
        public Vector3? BlockCenter { get; }

        /// <summary>命中点相对目标平台根节点的位置。</summary>
        public Vector3 PlatformLocalPosition { get; }

        /// <summary>命中方块中心相对目标平台根节点的位置，远端据此复算破坏。</summary>
        public Vector3 PlatformLocalBlockCenter { get; }

        /// <summary>命中并结算的平台稳定标识。</summary>
        public int PlatformId { get; }

        /// <summary>本次结算实际破坏的方块数量。</summary>
        public int DestroyedBlockCount { get; }

        /// <summary>本次破坏使用的有效世界空间水平半径。</summary>
        public float Radius { get; }

        /// <summary>创建包含命中点、命中方块中心与结算数据的攻击结果。</summary>
        public AttackResult(Vector3? hitPoint, Vector3? blockCenter,
            Vector3 platformLocalPosition, Vector3 platformLocalBlockCenter,
            int platformId, int destroyedBlockCount, float radius)
        {
            HitPoint = hitPoint;
            BlockCenter = blockCenter;
            PlatformLocalPosition = platformLocalPosition;
            PlatformLocalBlockCenter = platformLocalBlockCenter;
            PlatformId = platformId;
            DestroyedBlockCount = destroyedBlockCount;
            Radius = radius;
        }
    }

    /// <summary>维护跨场景平台注册表，并执行单平台攻击与区域破坏结算。</summary>
    public class VoxelPlatformDestruction : YSingleton<VoxelPlatformDestruction>
    {
        /// <summary>保存平台运行时注册信息及其所属场景，用于按场景卸载清理。</summary>
        public class RegisteredPlatform
        {
            public VoxelPlatformRenderer Renderer;
            public int Id;
            public UnityScene Scene;
        }

        [SerializeField] private PlatformRegisterEventSO platformRegisterEvent;

        [Header("本地准心攻击")]
        [Tooltip("从角色位置起算的可破坏距离，超出后不再命中方块。")]
        [SerializeField, Min(0.1f)] private float reachDistance = 5f;

        [Tooltip("参与破坏检测的层，未勾选的层不会被射线命中。")]
        [SerializeField] private LayerMask hitLayers = ~0;

        [Tooltip("命中位置的水平破坏半径，单位为世界单位。")]
        [SerializeField, Min(0f)] private float destructionRadius = 0.45f;

        /// <summary>射线查询的初始缓冲容量。</summary>
        [Header("射线查询容量")]
        [Tooltip("射线查询的初始缓冲容量。")]
        [SerializeField, Min(1)] private int initialRayHitCapacity = 16;

        /// <summary>射线查询缓冲的扩容上限。</summary>
        [Tooltip("射线查询缓冲的扩容上限，不得小于初始容量。")]
        [SerializeField, Min(1)] private int maxRayHitCapacity = 256;

        // 注册事件是否已订阅：OnDestroy 据此退订，不再对资产做第二次判空。
        private bool subscribed;

        // 注册状态归组件持有，查询缓冲与结算编排归内部服务持有。
        private readonly List<RegisteredPlatform> platforms = new();
        private PlatformDestructionService service;

        /// <summary>订阅平台注册事件和 Unity 场景卸载事件，建立运行时平台注册表。</summary>
        protected override void OnSingletonInitialized()
        {
            base.OnSingletonInitialized();
            Debug.Assert(maxRayHitCapacity >= initialRayHitCapacity,
                $"{nameof(maxRayHitCapacity)} 小于 {nameof(initialRayHitCapacity)}：射线缓冲无法从初始容量开始增长。", this);
            service = new PlatformDestructionService(platforms, initialRayHitCapacity, maxRayHitCapacity, this);
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            Debug.Assert(platformRegisterEvent != null,
                $"{nameof(platformRegisterEvent)} 未指定：跨场景平台不会进入破坏注册表。", this);
            platformRegisterEvent.PlatformRegistrationRequested += RegisterPlatform;
            subscribed = true;
        }

        /// <summary>解除事件订阅并让单例基类清理当前实例引用。</summary>
        protected override void OnDestroy()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            if (subscribed)
            {
                platformRegisterEvent.PlatformRegistrationRequested -= RegisterPlatform;
                subscribed = false;
            }

            base.OnDestroy();
        }

        /// <summary>校验平台注册请求并将平台、稳定 ID 和所属场景加入运行时表。</summary>
        private void RegisterPlatform(VoxelPlatformRenderer platform, int platformId, UnityScene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
#if UNITY_EDITOR
                Debug.LogError("拒绝无效的平台注册请求。", this);
#endif
                return;
            }

            RegisteredPlatform existingPlatform = null;
            for (int index = 0; index < platforms.Count; index++)
            {
                RegisteredPlatform registered = platforms[index];
                if (registered.Renderer == platform)
                {
                    existingPlatform = registered;
                    continue;
                }

                if (registered.Id == platformId)
                {
#if UNITY_EDITOR
                    Debug.LogError("平台列表存在重复 Platform Id，拒绝注册：" + platformId, platform);
#endif
                    return;
                }
            }

            if (existingPlatform != null)
            {
                existingPlatform.Id = platformId;
                existingPlatform.Scene = scene;
                return;
            }

            platforms.Add(new RegisteredPlatform
            {
                Renderer = platform,
                Id = platformId,
                Scene = scene
            });
        }

        /// <summary>场景卸载时由注册表持有方移除该场景注册的平台。</summary>
        private void OnSceneUnloaded(UnityScene unloadedScene)
        {
            for (int index = platforms.Count - 1; index >= 0; index--)
            {
                if (platforms[index].Scene.handle == unloadedScene.handle)
                    platforms.RemoveAt(index);
            }
        }

        /// <summary>按本地攻击参数从准心提交射线，检测距离从角色位置起算。</summary>
        public AttackResult DestroyFromAim(Transform aimSource, Transform playerRoot)
        {
            // 光标锁定时鼠标坐标恒定在屏幕中心，射线方向因此取相机朝向。
            Ray ray = new Ray(aimSource.position, aimSource.forward);
            // 相机位于角色身后，检测距离从角色位置起算，reachDistance 才是玩家感知到的攻击范围。
            float originDistance = Vector3.Distance(aimSource.position, playerRoot.position);
            return DestroyFromRay(ray, originDistance + reachDistance, hitLayers.value, playerRoot, destructionRadius);
        }

        /// <summary>按平台根节点局部破坏中心、世界水平半径和平台注册 ID 结算破坏。</summary>
        public AttackResult DestroyAt(Vector3 platformLocalPosition, float radius, int platformId)
        {
            return service.DestroyAt(platformLocalPosition, radius, platformId);
        }

        /// <summary>从最近有效的平台射线命中结算破坏，返回目标平台、表面命中点与命中方块中心。</summary>
        /// <param name="ray">用于查找可破坏平台的世界空间射线。</param>
        /// <param name="maxDistance">射线检测的最大世界距离。</param>
        /// <param name="layerMask">允许射线检测的物理层；碎块层会自动排除。</param>
        /// <param name="ignoredRoot">射线需要忽略的对象根节点及其子层级。</param>
        /// <param name="radius">以命中方块中心为圆心的世界 XZ 水平破坏半径。</param>
        /// <returns>包含命中点、命中方块中心、目标平台、实际半径和破坏数量；无有效平台命中时为空结果。</returns>
        public AttackResult DestroyFromRay(Ray ray, float maxDistance, int layerMask,
            Transform ignoredRoot, float radius)
        {
            return service.DestroyFromRay(ray, maxDistance, layerMask, ignoredRoot, radius);
        }

        /// <summary>把区域标记转换为体积，再只结算与这些体积物理重叠的平台。</summary>
        public int DestroyInRegions(IReadOnlyList<Collider> markers, float? collisionDuration = null)
        {
            return service.DestroyInRegions(markers, collisionDuration);
        }
    }
}
