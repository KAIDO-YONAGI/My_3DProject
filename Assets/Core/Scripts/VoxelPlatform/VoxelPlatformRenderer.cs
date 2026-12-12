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
    [ExecuteAlways]
    public class VoxelPlatformRenderer : MonoBehaviour, ISerializationCallbackReceiver
    {
        // 三个生成节点的序列化来源；运行状态创建时读取这里的引用，重建后回写。
        [SerializeField, HideInInspector] private Transform surfaceRoot;
        [SerializeField, HideInInspector] private Transform collisionRoot;
        [SerializeField, HideInInspector] private Transform fragmentRoot;
        // 烘焙结果内联序列化在组件上，平台不依赖外部资产引用就能独立加载。
        [SerializeField, HideInInspector] private List<VoxelPlatformBakedBlock> bakedBlocks = new ();
        [SerializeField, HideInInspector] private List<VoxelPlatformBakedChunk> bakedChunks = new ();
        // 碎块来源与材质渲染配置按块和材质分开保存，方块记录不再重复这部分数据。
        [SerializeField, HideInInspector] private List<VoxelPlatformBakedFragment> bakedFragments = new ();
        [SerializeField, HideInInspector] private List<VoxelPlatformBakedRenderSettings> bakedRenderSettings = new ();

        private VoxelPlatformRuntime runtime;
        private float nextRefresh;
        // 破坏结算组件在同一程序集内直接使用该运行状态，不经过转发 API。
        /// <summary>按需创建并返回此平台唯一的运行状态对象。</summary>
        public VoxelPlatformRuntime Runtime => runtime ??= CreateRuntime();

        // 三个生成节点以序列化字段为准，烘焙产物与运行期创建的节点都回写到这里。
        public Transform SurfaceRoot => surfaceRoot;
        public Transform CollisionRoot => collisionRoot;
        public Transform FragmentRoot => fragmentRoot;
        public List<VoxelPlatformBakedBlock> BakedBlocks => bakedBlocks;
        public List<VoxelPlatformBakedChunk> BakedChunks => bakedChunks;
        public List<VoxelPlatformBakedFragment> BakedFragments => bakedFragments;
        public List<VoxelPlatformBakedRenderSettings> BakedRenderSettings => bakedRenderSettings;
        
        // 三样缺任一项都不能算完整烘焙数据，此时只能退回从源几何重建。
        public bool HasBakedSurface => SurfaceRoot && bakedBlocks.Count > 0 && bakedChunks.Count > 0;
        public bool HasBakeSources => VoxelPlatformSourceSync.HasSourceGeometry(transform);

        /// <summary>创建运行状态，资源对象持有平台根节点与三个生成节点的当前引用。</summary>
        private VoxelPlatformRuntime CreateRuntime()
        {
            return new VoxelPlatformRuntime(
                new VoxelPlatformResources(transform, surfaceRoot, collisionRoot, fragmentRoot),
                bakedBlocks, bakedChunks, bakedFragments, bakedRenderSettings);
        }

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



        /// <summary>把当前生成节点同步到组件的烘焙持久化引用。</summary>
        public void CaptureResourceRoots()
        {
            // 运行状态还没创建时序列化字段保持原值，避免用空引用覆盖。
            if (runtime == null) return;
            VoxelPlatformResources resources = runtime.Resources;
            surfaceRoot = resources.SurfaceRoot;
            collisionRoot = resources.CollisionRoot;
            fragmentRoot = resources.FragmentRoot;
        }

        /// <summary>保存资源对象当前持有的表面、碰撞与碎块根节点引用。</summary>
        public void OnBeforeSerialize() => CaptureResourceRoots();

        // 接口要求成对实现；反序列化不建立运行状态，由 Runtime 首次访问时创建。
        public void OnAfterDeserialize()
        {
        }
    }
}
