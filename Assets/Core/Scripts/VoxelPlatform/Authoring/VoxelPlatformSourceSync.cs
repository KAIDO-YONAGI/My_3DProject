using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
#endif

namespace Core.Scripts.VoxelPlatform.Authoring
{
    /// <summary>维护编辑布局的源方块状态，并把它同步到运行索引。</summary>
    public class VoxelPlatformSourceSync
    {
        private readonly VoxelPlatformRenderer owner;
        private readonly VoxelPlatformBlockTable blocks;
        private readonly VoxelPlatformChunkUpdates chunkUpdates;
        // 启停同步复用同一缓冲，轮询不再分配临时列表。
        private readonly List<VoxelPlatformBlock> changedBlocks = new();

        /// <summary>当前索引是否来自保留源组件的编辑布局。</summary>
        public bool HasSourceBlocks { get; private set; }

        public VoxelPlatformSourceSync(VoxelPlatformRenderer owner, VoxelPlatformBlockTable blocks,
            VoxelPlatformChunkUpdates chunkUpdates)
        {
            this.owner = owner;
            this.blocks = blocks;
            this.chunkUpdates = chunkUpdates;
        }

        /// <summary>从保留源组件的编辑布局重新收集并登记方块。</summary>
        public void IndexSourceBlocks()
        {
            HasSourceBlocks = false;
            Matrix4x4 worldToLocal = owner.transform.worldToLocalMatrix;
            foreach (MeshFilter filter in owner.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!TryGetSourceRenderer(filter, out MeshRenderer renderer)) continue;

                Matrix4x4 matrix = worldToLocal * filter.transform.localToWorldMatrix;
                Transform fragmentContainer = FindContainer(filter.transform);
                // 格键取网格包围盒中心，源 Cube 的轴心不在几何中心时也能落进正确的格子。
                Vector3 center = matrix.MultiplyPoint3x4(filter.sharedMesh.bounds.center);
                Vector3Int position = VoxelPlatformGeometry.PositionKeyOf(center);
                var block = new VoxelPlatformBlock
                {
                    // 源对象引用只在编辑布局里有效，烘焙时会被丢掉。
                    Renderer = renderer,
                    Transform = filter.transform,
                    Object = filter.gameObject,
                    FragmentPrefab = FindPrefab(filter.transform),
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
                blocks.Index(block);
                HasSourceBlocks = true;
                // 源 Cube 与合并表面同时绘制会重影，收集后立即关掉源渲染。
                renderer.forceRenderingOff = true;
                // 清掉初始变更标记，避免下一次轮询把首次收集当成方块被移动。
                block.Transform.hasChanged = false;
            }
        }

        /// <summary>编辑布局是否保留符合采集条件的源方块。</summary>
        public static bool HasSourceGeometry(VoxelPlatformRenderer owner)
        {
            // 源对象全部跳过时使用已有烘焙结果，保留对象继续走自身的渲染与碰撞。
            foreach (MeshFilter filter in owner.GetComponentsInChildren<MeshFilter>(true))
                if (TryGetSourceRenderer(filter, out _)) return true;
            return false;
        }

        /// <summary>按统一的网格与材质条件识别源方块，并取得对应渲染组件。</summary>
        public static bool TryGetSourceRenderer(MeshFilter filter, out MeshRenderer renderer)
        {
            renderer = null;
            // 独立编辑区使用自己的 renderer 和 Collider，外围合批不接管它的状态。
            if (filter.name != "Intact" ||
                filter.GetComponentInParent<VoxelPlatformBakeExclusion>(true)) return false;
            // 生成剔除变体要读取顶点与三角形，不可读的源网格直接跳过。
            if (!filter.sharedMesh || !filter.sharedMesh.isReadable) return false;
            renderer = filter.GetComponent<MeshRenderer>();
            // 当前合并约定是一块一个材质，烘焙光照对象交由原有渲染流程处理。
            return renderer && filter.sharedMesh.subMeshCount == 1 &&
                renderer.sharedMaterials.Length == 1 && renderer.sharedMaterial &&
                renderer.lightmapIndex < 0;
        }

        /// <summary>同步源方块的启停与移动；返回 true 表示需要整体重建。</summary>
        public bool PollAndApply()
        {
            // 脏分块每轮重新累积，上一轮的结果不能带进来。
            chunkUpdates.Clear();
            changedBlocks.Clear();
            // 平台矩阵在循环外求一次逆，避免对每个方块重复计算。
            Matrix4x4 worldToLocal = owner.transform.worldToLocalMatrix;
            bool moved = false;
            blocks.ForEachBlock(block =>
            {
                if (moved) return;
                if (block.Transform && block.Transform.hasChanged)
                {
                    block.Transform.hasChanged = false;
                    // 矩阵变化说明源方块被移动，记录里的落格已经失效，只能整体重建。
                    if (worldToLocal * block.Transform.localToWorldMatrix != block.Matrix)
                    {
                        moved = true;
                        return;
                    }
                }

                // Inspector 中的启停和父级开关只能通过源组件读取，轮询后同步到运行记录。
                bool active = IsSourceBlockActive(block);
                if (active == block.Active) return;
                block.Active = active;
                changedBlocks.Add(block);
                chunkUpdates.Mark(block);
            });

            // 整体重建会清空区块表，必须等遍历结束再交给调用方执行。
            if (moved) return true;

            // 没有任何方块变化时跳过占据重建和分块刷新，轮询开销只剩一次遍历。
            if (changedBlocks.Count == 0) return false;
            for (int index = 0; index < changedBlocks.Count; index++)
                blocks.UpdateOccupancyForBlock(changedBlocks[index]);
            chunkUpdates.Flush();
            return false;
        }

        /// <summary>恢复源渲染状态并清除源布局标记。</summary>
        public void Reset()
        {
            // 恢复源渲染状态，编辑视图才能重新显示被合并表面顶替的源 Cube。
            // 恢复要用到方块记录，这一步必须排在区块表清空之前。
            blocks.ForEachBlock(RestoreSourceRendering);
            HasSourceBlocks = false;
        }

        private static void RestoreSourceRendering(VoxelPlatformBlock block)
        {
            if (block.Renderer) block.Renderer.forceRenderingOff = block.OriginalForceOff;
        }

        /// <summary>编辑期以源组件的启停作为唯一真相；原本就关闭的渲染不参与显示。</summary>
        private static bool IsSourceBlockActive(VoxelPlatformBlock block)
        {
            return block.Object && block.Renderer && block.Object.activeInHierarchy &&
                block.Renderer.enabled && !block.OriginalForceOff;
        }

        private static GameObject FindPrefab(Transform intact)
        {
            Transform container = FindContainer(intact);
            if (!container) return null;
            GameObject source = container.gameObject;
#if UNITY_EDITOR
            // 指向原始 Cube 资源，避免平台剥离源层级后留下失效的场景对象引用。
            GameObject prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(source);
            if (prefab) return PureFragmentPrefab(prefab);
#endif
            return source;
        }

        private static Transform FindContainer(Transform intact)
        {
            // 父级不挂 Fragments 子节点说明这块 Cube 不可碎，返回空让上层退回整块矩阵。
            Transform container = intact ? intact.parent : null;
            return container && container.Find("Fragments") ? container : null;
        }

#if UNITY_EDITOR
        // 烘焙记录指向同目录的纯碎块 Prefab：Cube_stone → Fragments_stone。
        private static GameObject PureFragmentPrefab(GameObject cubePrefab)
        {
            string path = AssetDatabase.GetAssetPath(cubePrefab);
            string name = Path.GetFileNameWithoutExtension(path);
            // 不遵循 Cube_ 命名的资源保持原引用，避免把无关 Prefab 当成碎块来源。
            if (!name.StartsWith("Cube_", StringComparison.Ordinal)) return cubePrefab;
            string fragmentPath = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty,
                "Fragments_" + name.Substring("Cube_".Length) + ".prefab");
            GameObject fragmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fragmentPath);
            // 纯碎块 Prefab 缺失时退回原 Cube，旧资源仍可完成烘焙。
            return fragmentPrefab ? fragmentPrefab : cubePrefab;
        }
#endif
    }
}
