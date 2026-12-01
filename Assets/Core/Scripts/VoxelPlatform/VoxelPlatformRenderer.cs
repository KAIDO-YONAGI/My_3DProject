using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Baking;
using Core.Scripts.VoxelPlatform.Data;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform
{
    /// <summary>
    /// 平台的生命周期和局部方块状态入口。ExecuteAlways 使编辑视图也维护合并表面；
    /// 世界破坏由 VoxelPlatformDestruction 统一结算。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public class VoxelPlatformRenderer : MonoBehaviour, ISerializationCallbackReceiver
    {
        // 序列化节点用于烘焙持久化；运行期间由资源对象维护当前引用。
        [SerializeField, HideInInspector] private Transform surfaceRoot;
        [SerializeField, HideInInspector] private Transform collisionRoot;
        [SerializeField, HideInInspector] private Transform fragmentRoot;
        // 烘焙结果内联序列化在组件上，平台不依赖外部资产引用就能独立加载。
        [SerializeField, HideInInspector] private List<VoxelPlatformBakedBlock> bakedBlocks = new ();
        [SerializeField, HideInInspector] private List<VoxelPlatformBakedChunk> bakedChunks = new ();

        private VoxelPlatformRuntime runtime;
        private VoxelPlatformResources resources;
        private float nextRefresh;
        // 运行资源按需创建；破坏结算组件在同一程序集内直接使用该运行状态，不经过转发 API。
        /// <summary>按需创建并返回此平台唯一的运行状态对象。</summary>
        public VoxelPlatformRuntime Runtime => runtime ??= new VoxelPlatformRuntime(Resources, bakedBlocks, bakedChunks);

        private VoxelPlatformResources Resources => resources ??= new VoxelPlatformResources(
            transform, surfaceRoot, collisionRoot, fragmentRoot);

        public Transform SurfaceRoot => resources != null ? resources.SurfaceRoot : surfaceRoot;
        public Transform CollisionRoot => resources != null ? resources.CollisionRoot : collisionRoot;
        public Transform FragmentRoot => resources != null ? resources.FragmentRoot : fragmentRoot;
        public List<VoxelPlatformBakedBlock> BakedBlocks => bakedBlocks;
        public List<VoxelPlatformBakedChunk> BakedChunks => bakedChunks;

        // 统计量取自当前运行资源，平台未创建时不参与统计。
        public int RenderedTriangleCount => runtime?.Meshes.RenderedTriangleCount ?? 0;
        public int SurfaceRendererCount => runtime?.Meshes.SurfaceRendererCount ?? 0;
        public int CollisionColliderCount => runtime?.Meshes.CollisionColliderCount ?? 0;
        // 三样缺任一项都不能算完整烘焙数据，此时只能退回从源几何重建。
        public bool HasBakedSurface => SurfaceRoot && bakedBlocks.Count > 0 && bakedChunks.Count > 0;
        public bool HasBakeSources => VoxelPlatformSourceSync.HasSourceGeometry(transform);

        /// <summary>启用平台，并在适用时加载烘焙表面。</summary>
        private void OnEnable()
        {
#if UNITY_EDITOR
            // 编辑用平台保留源 Cube，避免启用组件时用烘焙结果覆盖编辑视图。
            if (!Application.isPlaying && HasBakeSources) return;
#endif
            // 有烘焙表面就直接复用，运行时不必重新收集源几何。
            if (HasBakedSurface) UseBakedSurface();
        }

        /// <summary>按固定间隔检查源方块变化并刷新运行状态。</summary>
        private void LateUpdate()
        {
            // 编辑模式的源 Cube 由 OnEnable 直接显示，改布局时用菜单重建这个组件。
            if (!Application.isPlaying || Time.unscaledTime < nextRefresh) return;
            // 用固定间隔轮询代替每帧全量扫描；手工改动的速度远低于默认的 20Hz。
            nextRefresh = Time.unscaledTime + VoxelPlatformManager.ResolveSettings().SourceRefreshInterval;
            Runtime.RefreshChangedBlocks();
        }

        /// <summary>清理平台生成的运行资源。</summary>
        private void OnDisable()
        {
            // 禁用后运行表面留在场景里会继续参与渲染和碰撞，必须一并清掉。
            runtime?.Clear();
        }

        /// <summary>清理当前变化并加载烘焙布局，完整表面和碰撞直接复用资产。</summary>
        public void UseBakedSurface()
        {
            Runtime.UseBakedSurface();
            CaptureResourceRoots();
            // 重置轮询计时，避免加载完成后立刻又跑一次全量检查。
            nextRefresh = Time.unscaledTime + VoxelPlatformManager.ResolveSettings().SourceRefreshInterval;
        }

#if UNITY_EDITOR
        /// <summary>在编辑器中把当前源布局烘焙为表面和分块碰撞网格。</summary>
        public Mesh[] Bake() => BakeWithSources(null);

        /// <summary>烘焙当前平台，并返回成功采集的源对象供编辑器保存入口剥离。</summary>
        public Mesh[] BakeWithSources(List<GameObject> sourceObjects)
        {
            // 只在编辑器暴露：烘焙要写资产和序列化字段，运行时代码不参与。
            try
            {
                return VoxelPlatformBaking.Bake(Runtime, sourceObjects);
            }
            finally
            {
                // 烘焙生成的节点在保存场景或 Prefab 前回写到原序列化字段。
                CaptureResourceRoots();
            }
        }
#endif

        /// <summary>源布局重新收集几何；运行资源重新加载烘焙状态。</summary>
        [ContextMenu("Rebuild Platform Surface")]
        public void Rebuild()
        {
            // 同一个入口服务两种来源：编辑布局从源几何重收集，运行资源则重新加载烘焙状态。
            try
            {
                Runtime.Rebuild();
            }
            finally
            {
                CaptureResourceRoots();
            }
        }

        /// <summary>返回是否找到方块，重复设置相同状态也返回成功。</summary>
        public bool SetBlockActive(Vector3 localPosition, bool active)
        {
            // 破坏与恢复共用这一处，保证两种操作的返回值和副作用保持一致。
            return Runtime.SetBlockActive(localPosition, active);
        }

        /// <summary>把当前生成节点同步到组件的烘焙持久化引用。</summary>
        private void CaptureResourceRoots()
        {
            if (resources == null) return;
            surfaceRoot = resources.SurfaceRoot;
            collisionRoot = resources.CollisionRoot;
            fragmentRoot = resources.FragmentRoot;
        }

        /// <summary>保存资源对象当前持有的表面、碰撞与碎块根节点引用。</summary>
        public void OnBeforeSerialize() => CaptureResourceRoots();

        /// <summary>反序列化字段直接作为资源对象的初始引用。</summary>
        public void OnAfterDeserialize()
        {
        }
    }
}
