namespace Core.Scripts.VoxelPlatform
{
    /// <summary>
    /// 平台子系统的运行期调优参数。只影响运行时分配与刷新节奏，不写入烘焙记录，
    /// 因此调整取值不需要重烤平台。
    /// </summary>
    internal readonly struct VoxelPlatformSettings
    {
        /// <summary>没有管理器实例时的参数：编辑器烘焙与 EditMode 测试不加载常驻场景，按它执行。</summary>
        internal static readonly VoxelPlatformSettings Default = new VoxelPlatformSettings(
            0.05f, "Fragment", 64, 64, 16, 8, 16, 256);

        internal VoxelPlatformSettings(float sourceRefreshInterval, string fragmentLayerName,
            int surfacePoolCapacity, int collisionPoolCapacity, int fragmentPoolCapacity,
            int combineBufferCapacity, int initialRayHitCapacity, int maxRayHitCapacity)
        {
            SourceRefreshInterval = sourceRefreshInterval;
            FragmentLayerName = fragmentLayerName;
            SurfacePoolCapacity = surfacePoolCapacity;
            CollisionPoolCapacity = collisionPoolCapacity;
            FragmentPoolCapacity = fragmentPoolCapacity;
            CombineBufferCapacity = combineBufferCapacity;
            InitialRayHitCapacity = initialRayHitCapacity;
            MaxRayHitCapacity = maxRayHitCapacity;
        }

        /// <summary>运行时检查源方块变化的轮询间隔，单位为秒。</summary>
        internal float SourceRefreshInterval { get; }

        /// <summary>碎块实例使用的层名。</summary>
        internal string FragmentLayerName { get; }

        /// <summary>分块表面对象与网格的对象池上限。</summary>
        internal int SurfacePoolCapacity { get; }

        /// <summary>分块碰撞对象与网格的对象池上限。</summary>
        internal int CollisionPoolCapacity { get; }

        /// <summary>每个来源 Prefab 的碎块闲置池上限。</summary>
        internal int FragmentPoolCapacity { get; }

        /// <summary>合并数组缓存的桶上限。</summary>
        internal int CombineBufferCapacity { get; }

        /// <summary>射线查询的初始缓冲容量。</summary>
        internal int InitialRayHitCapacity { get; }

        /// <summary>射线查询缓冲的扩容上限。</summary>
        internal int MaxRayHitCapacity { get; }
    }
}
