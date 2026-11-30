using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.VoxelPlatform.Baking;
using Core.Scripts.VoxelPlatform.Data;
using Core.Scripts.VoxelPlatform.Fragments;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform
{
    /// <summary>
    /// 平台子系统的常驻服务：提供运行期调优参数，并统一承载源布局收集与命中反查。
    /// 源布局收集同时用于编辑器烘焙和 EditMode 测试，那些场景不加载常驻层，
    /// 因此收集与启停判定保持静态实现，只读取调用方传入的平台实例；
    /// 命中反查只在常驻层存在的破坏链路中调用，按实例方法经单例访问。
    /// </summary>
    public sealed class VoxelPlatformManager : YSingleton<VoxelPlatformManager>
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

        [Header("射线缓冲")]
        [Tooltip("射线查询的初始缓冲容量。")]
        [SerializeField, Min(1)] private int initialRayHitCapacity = 16;

        [Tooltip("射线查询缓冲的扩容上限，不得小于初始容量。")]
        [SerializeField, Min(1)] private int maxRayHitCapacity = 256;

        private VoxelPlatformSettings settings = VoxelPlatformSettings.Default;
        // 碎块层索引在首次使用时解析，静态初始化期不能调用 Unity API。
        private int fragmentLayer = -1;

        /// <summary>
        /// 运行期参数。直接播放单个玩法场景、编辑器烘焙与 EditMode 测试不加载常驻层，
        /// 这些路径按默认参数执行；加载常驻层时使用本组件的配置。
        /// 参数都是运行时分配与刷新节奏的调优值，默认值与组件默认配置一致，
        /// 平台运行状态在管理器初始化之前构造不会改变行为。
        /// </summary>
        internal static VoxelPlatformSettings ResolveSettings()
        {
            return Instance ? Instance.settings : VoxelPlatformSettings.Default;
        }

        /// <summary>碎块层索引，首次访问时解析；工程里没有该层时为 -1。</summary>
        internal int FragmentLayer
        {
            get
            {
                if (fragmentLayer < 0) fragmentLayer = LayerMask.NameToLayer(settings.FragmentLayerName);
                return fragmentLayer;
            }
        }

        /// <summary>解析碎块层索引；没有常驻管理器时按默认层名。</summary>
        internal static int ResolveFragmentLayer()
        {
            return Instance ? Instance.FragmentLayer
                : LayerMask.NameToLayer(VoxelPlatformSettings.Default.FragmentLayerName);
        }

        /// <summary>解析碎块层位掩码，层不存在时为零。</summary>
        internal static int ResolveFragmentMask()
        {
            int layer = ResolveFragmentLayer();
            return layer >= 0 ? 1 << layer : 0;
        }

        protected override void OnSingletonInitialized()
        {
            base.OnSingletonInitialized();
            Debug.Assert(maxRayHitCapacity >= initialRayHitCapacity,
                $"{nameof(maxRayHitCapacity)} 小于 {nameof(initialRayHitCapacity)}：射线缓冲无法从初始容量开始增长。", this);
            settings = new VoxelPlatformSettings(sourceRefreshInterval, fragmentLayerName,
                surfacePoolCapacity, collisionPoolCapacity, fragmentPoolCapacity,
                combineBufferCapacity, initialRayHitCapacity, maxRayHitCapacity);
        }

        /// <summary>编辑布局是否保留参与烘焙的源方块。</summary>
        internal static bool HasSourceGeometry(VoxelPlatformRenderer owner)
        {
            // 只有保留源 Cube 的编辑布局才为真；运行资源查不到 Intact 会走烘焙分支。
            foreach (MeshFilter filter in owner.GetComponentsInChildren<MeshFilter>(true))
                if (IsBakeSource(filter)) return true;
            return false;
        }

        /// <summary>从编辑布局收集参与烘焙的源方块记录。</summary>
        internal static void CollectSourceBlocks(VoxelPlatformRenderer owner, List<VoxelPlatformBlock> blocks)
        {
            Matrix4x4 worldToLocal = owner.transform.worldToLocalMatrix;
            foreach (MeshFilter filter in owner.GetComponentsInChildren<MeshFilter>(true))
            {
                // 生成剔除变体要读取顶点与三角形，不可读的源网格直接跳过。
                if (!IsBakeSource(filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable)
                    continue;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                // 当前合并约定是一块一个材质，烘焙光照对象交由原有渲染流程处理。
                if (!renderer || filter.sharedMesh.subMeshCount != 1 ||
                    renderer.sharedMaterials.Length != 1 || !renderer.sharedMaterial ||
                    renderer.lightmapIndex >= 0)
                    continue;

                Matrix4x4 matrix = worldToLocal * filter.transform.localToWorldMatrix;
                Transform fragmentContainer = VoxelPlatformFragments.FindContainer(filter.transform);
                // 格键取网格包围盒中心，源 Cube 的轴心不在几何中心时也能落进正确的格子。
                Vector3 center = matrix.MultiplyPoint3x4(filter.sharedMesh.bounds.center);
                Vector3Int position = VoxelPlatformGeometry.PositionKeyOf(center);
                var block = new VoxelPlatformBlock
                {
                    // 源对象引用只在编辑布局里有效，烘焙时会被丢掉。
                    Renderer = renderer,
                    Transform = filter.transform,
                    Object = filter.gameObject,
                    FragmentPrefab = VoxelPlatformFragments.FindPrefab(filter.transform),
                    Mesh = filter.sharedMesh,
                    Material = renderer.sharedMaterial,
                    Matrix = matrix,
                    // 碎块实例使用 Cube 容器变换，避免再次叠加 Intact 的局部偏移。
                    FragmentMatrix = fragmentContainer
                        ? worldToLocal * fragmentContainer.localToWorldMatrix
                        : matrix,
                    Position = position,
                    Chunk = VoxelPlatformGeometry.ChunkOfPosition(position),
                    Occludes = VoxelPlatformGeometry.IsUnitCube(filter.sharedMesh, matrix),
                    // 记下原始开关，退出预览时按原样恢复。
                    OriginalForceOff = renderer.forceRenderingOff,
                    Layer = filter.gameObject.layer,
                    ShadowCastingMode = renderer.shadowCastingMode,
                    ReceiveShadows = renderer.receiveShadows,
                    LightProbeUsage = renderer.lightProbeUsage,
                    ReflectionProbeUsage = renderer.reflectionProbeUsage,
                    RenderingLayerMask = renderer.renderingLayerMask,
                    AllowOcclusionWhenDynamic = renderer.allowOcclusionWhenDynamic
                };
                // 源组件的当前启停就是初始显示状态。
                block.Active = IsSourceBlockActive(block);
                blocks.Add(block);
                // 源 Cube 与合并表面同时绘制会重影，收集后立即关掉源渲染。
                renderer.forceRenderingOff = true;
                // 清掉初始变更标记，避免下一次轮询把首次收集当成方块被移动。
                block.Transform.hasChanged = false;
            }
        }

        /// <summary>编辑期以源组件的启停作为唯一真相；原本就关闭的渲染不参与显示。</summary>
        internal static bool IsSourceBlockActive(VoxelPlatformBlock block)
        {
            return block.Object && block.Renderer && block.Object.activeInHierarchy &&
                block.Renderer.enabled && !block.OriginalForceOff;
        }

        /// <summary>
        /// 仅在命中指定碰撞根时，将命中点解析为最近的活动方块局部中心。
        /// 只在破坏结算链路调用，该链路与常驻层同时存在，因此经单例访问。
        /// </summary>
        internal bool TryResolveBlockPosition(Transform platform, Transform collisionRoot,
            List<VoxelPlatformBlock> blocks, RaycastHit hit, out Vector3 localPosition)
        {
            localPosition = default;
            // 未生成合并碰撞根的平台不会有碰撞分块命中，collisionRoot 为空说明该平台没有可反查的表面。
            // 其余碰撞体交给各自的逻辑。
            if (!collisionRoot || !hit.collider.transform.IsChildOf(collisionRoot))
                return false;

            // 命中点先换到平台局部空间，后续比较都在同一套坐标里进行。
            Vector3 platformPoint = platform.InverseTransformPoint(hit.point);
            VoxelPlatformBlock result = null;
            // 命中点可能压在相邻方块的公共边界上，取包围盒距离最小的那个。
            float closestDistance = float.MaxValue;
            foreach (VoxelPlatformBlock block in blocks)
            {
                // 已破坏的方块不参与反查。
                if (!block.Active) continue;

                // 先撤销平台变换，再撤销方块变换，兼容平台旋转和 Cube 自身偏移。
                Vector3 meshPoint = block.Matrix.inverse.MultiplyPoint3x4(platformPoint);
                Bounds bounds = block.Mesh.bounds;
                // 把点夹到包围盒内再求距离，点落在盒外时得到的就是最近距离。
                Vector3 closestPoint = new Vector3(
                    Mathf.Clamp(meshPoint.x, bounds.min.x, bounds.max.x),
                    Mathf.Clamp(meshPoint.y, bounds.min.y, bounds.max.y),
                    Mathf.Clamp(meshPoint.z, bounds.min.z, bounds.max.z));
                float distance = (meshPoint - closestPoint).sqrMagnitude;
                // 距离为零说明命中点落在该方块网格的包围盒内；容差吸收浮点误差。
                if (distance > 0.000001f || distance >= closestDistance) continue;
                closestDistance = distance;
                result = block;
            }

            if (result == null) return false;
            // 按与 SetBlockActive 相同的精度还原局部中心，反查结果可以直接用于破坏与恢复。
            // 中心从位置键换回浮点，平台平移旋转后仍是同一方块的稳定标识。
            localPosition = (Vector3)result.Position / VoxelPlatformGeometry.PositionPrecision;
            return true;
        }

        private static bool IsBakeSource(MeshFilter filter)
        {
            // 独立编辑区使用自己的 renderer 和 Collider，外围合批不接管它的状态。
            return filter.name == "Intact" &&
                !filter.GetComponentInParent<VoxelPlatformBakeExclusion>(true);
        }
    }
}
