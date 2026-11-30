using Core.Scripts.Common;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform
{
    /// <summary>提供平台运行期调优参数与碎块层解析。</summary>
    public class VoxelPlatformManager : YSingleton<VoxelPlatformManager>
    {
        [Header("源对象刷新")]
        [Tooltip("运行时检查源方块变化的轮询间隔，单位为秒。")]
        [SerializeField, Min(0.01f)] private float sourceRefreshInterval = 0.05f;

        [Header("碎块")]
        [Tooltip("碎块实例使用的层名；工程里没有该层时碎块保持原有层。")]
        [SerializeField] private string fragmentLayerName = "Fragment";

        [Tooltip("每个来源 Prefab 的碎块闲置池上限。")]
        [SerializeField, Min(1)] private int fragmentPoolCapacity = 16;

        [Header("分块资源池")]
        [Tooltip("分块表面对象与网格的对象池上限。")]
        [SerializeField, Min(1)] private int surfacePoolCapacity = 64;

        [Tooltip("分块碰撞对象与网格的对象池上限。")]
        [SerializeField, Min(1)] private int collisionPoolCapacity = 64;

        [Tooltip("合并数组缓存的桶上限。")]
        [SerializeField, Min(1)] private int combineBufferCapacity = 8;

        private Settings settings = Settings.Default;
        // 碎块层索引在首次使用时解析，静态初始化期不能调用 Unity API。
        private int fragmentLayer = -1;

        /// <summary>
        /// 运行期参数。直接播放单个玩法场景、编辑器烘焙与 EditMode 测试不加载常驻层，
        /// 这些路径按默认参数执行；加载常驻层时使用本组件的配置。
        /// 参数都是运行时分配与刷新节奏的调优值，默认值与组件默认配置一致，
        /// 平台运行状态在管理器初始化之前构造不会改变行为。
        /// </summary>
        public static Settings ResolveSettings()
        {
            return Instance ? Instance.settings : Settings.Default;
        }

        /// <summary>碎块层索引，首次访问时解析；工程里没有该层时为 -1。</summary>
        public int FragmentLayer
        {
            get
            {
                if (fragmentLayer < 0) fragmentLayer = LayerMask.NameToLayer(settings.FragmentLayerName);
                return fragmentLayer;
            }
        }

        /// <summary>解析碎块层索引；没有常驻管理器时按默认层名。</summary>
        public static int ResolveFragmentLayer()
        {
            return Instance ? Instance.FragmentLayer
                : LayerMask.NameToLayer(Settings.Default.FragmentLayerName);
        }

        /// <summary>解析碎块层位掩码，层不存在时为零。</summary>
        public static int ResolveFragmentMask()
        {
            int layer = ResolveFragmentLayer();
            return layer >= 0 ? 1 << layer : 0;
        }

        protected override void OnSingletonInitialized()
        {
            base.OnSingletonInitialized();
            settings = new Settings(sourceRefreshInterval, fragmentLayerName,
                surfacePoolCapacity, collisionPoolCapacity, fragmentPoolCapacity,
                combineBufferCapacity);
        }

        /// <summary>
        /// 平台子系统的运行期调优参数。只影响运行时分配与刷新节奏，不写入烘焙记录，
        /// 因此调整取值不需要重烤平台。
        /// </summary>
        public readonly struct Settings
        {
            /// <summary>没有管理器实例时的参数：编辑器烘焙与 EditMode 测试不加载常驻场景，按它执行。</summary>
            public static readonly Settings Default = new(
                0.05f, "Fragment", 64, 64, 16, 8);

            public Settings(float sourceRefreshInterval, string fragmentLayerName,
                int surfacePoolCapacity, int collisionPoolCapacity, int fragmentPoolCapacity,
                int combineBufferCapacity)
            {
                SourceRefreshInterval = sourceRefreshInterval;
                FragmentLayerName = fragmentLayerName;
                SurfacePoolCapacity = surfacePoolCapacity;
                CollisionPoolCapacity = collisionPoolCapacity;
                FragmentPoolCapacity = fragmentPoolCapacity;
                CombineBufferCapacity = combineBufferCapacity;
            }

            /// <summary>运行时检查源方块变化的轮询间隔，单位为秒。</summary>
            public float SourceRefreshInterval { get; }

            /// <summary>碎块实例使用的层名。</summary>
            public string FragmentLayerName { get; }

            /// <summary>分块表面对象与网格的对象池上限。</summary>
            public int SurfacePoolCapacity { get; }

            /// <summary>分块碰撞对象与网格的对象池上限。</summary>
            public int CollisionPoolCapacity { get; }

            /// <summary>每个来源 Prefab 的碎块闲置池上限。</summary>
            public int FragmentPoolCapacity { get; }

            /// <summary>合并数组缓存的桶上限。</summary>
            public int CombineBufferCapacity { get; }
        }
    }
}
