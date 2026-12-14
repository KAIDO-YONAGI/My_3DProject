using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Baking;
using Core.Scripts.VoxelPlatform.Data;
using Core.Scripts.VoxelPlatform.Destruction;
using Core.Scripts.VoxelPlatform.Fragments;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform
{
    /// <summary>编排平台运行状态的生命周期、方块变化与破坏结算。</summary>
    public class VoxelPlatformRuntime
    {
        private readonly VoxelPlatformFragments fragments;
        private readonly VoxelPlatformMeshBuilder meshes;
        private readonly VoxelPlatformBlockTable blocks;
        private readonly VoxelPlatformChunkUpdates chunkUpdates;
        private readonly VoxelPlatformDestructionTargeting destructionTargeting;
        private readonly VoxelPlatformSourceSync sourceSync;
        // 三条破坏入口共用的目标缓冲，填写方在入口先清空再填。
        private readonly List<VoxelPlatformBlock> destroyTargets = new();
        // 批量破坏的收集缓冲，避免每次破坏都分配临时列表。
        private readonly List<VoxelPlatformBlock> destroyedBlocks = new();

        /// <summary>网格构建器，供平台统计读取分块结果。</summary>
        public VoxelPlatformMeshBuilder Meshes => meshes;

        /// <summary>方块表，供烘焙导出读取运行方块记录。</summary>
        public VoxelPlatformBlockTable Blocks => blocks;

        public VoxelPlatformResources Resources { get; }
        public List<VoxelPlatformBakedBlock> BakedBlocks { get; }
        public List<VoxelPlatformBakedChunk> BakedChunks { get; }
        public List<VoxelPlatformBakedFragment> BakedFragments { get; }
        public List<VoxelPlatformBakedRenderSettings> BakedRenderSettings { get; }
        public bool HasBakedSurface => Resources.SurfaceRoot && BakedBlocks.Count > 0 && BakedChunks.Count > 0;
        public bool HasBakeSources => VoxelPlatformSourceSync.HasSourceGeometry(Resources.PlatformRoot);

        /// <summary>创建平台运行状态，并连接方块表、破坏、源同步和网格构建器。</summary>
        public VoxelPlatformRuntime(VoxelPlatformResources resources, List<VoxelPlatformBakedBlock> bakedBlocks,
            List<VoxelPlatformBakedChunk> bakedChunks, List<VoxelPlatformBakedFragment> bakedFragments,
            List<VoxelPlatformBakedRenderSettings> bakedRenderSettings)
        {
            Resources = resources;
            BakedBlocks = bakedBlocks;
            BakedChunks = bakedChunks;
            BakedFragments = bakedFragments;
            BakedRenderSettings = bakedRenderSettings;
            fragments = new VoxelPlatformFragments(resources);
            blocks = new VoxelPlatformBlockTable();
            meshes = new VoxelPlatformMeshBuilder(resources, blocks);
            chunkUpdates = new VoxelPlatformChunkUpdates(blocks, meshes);
            destructionTargeting = new VoxelPlatformDestructionTargeting(resources.PlatformRoot, blocks);
            sourceSync = new VoxelPlatformSourceSync(resources.PlatformRoot, blocks, chunkUpdates);
        }

        /// <summary>从烘焙记录重建运行索引并启用已保存的网格。</summary>
        public void UseBakedSurface()
        {
            // 启用运行资源只恢复数据索引和已保存的网格，不重新收集源 Cube。
            Clear();
            if (!HasBakedSurface) return;
            List<VoxelPlatformBakedBlock> saved = BakedBlocks;
            for (int index = 0; index < saved.Count; index++) blocks.Index(saved[index].ToRuntimeBlock());
            for (int index = 0; index < BakedRenderSettings.Count; index++)
            {
                VoxelPlatformBakedRenderSettings settings = BakedRenderSettings[index];
                blocks.SetRenderSettings(settings.Material, new VoxelPlatformRenderSettings
                {
                    Layer = settings.Layer,
                    ShadowCastingMode = settings.ShadowCastingMode,
                    ReceiveShadows = settings.ReceiveShadows,
                    LightProbeUsage = settings.LightProbeUsage,
                    ReflectionProbeUsage = settings.ReflectionProbeUsage,
                    RenderingLayerMask = settings.RenderingLayerMask,
                    AllowOcclusionWhenDynamic = settings.AllowOcclusionWhenDynamic
                });
            }

            for (int index = 0; index < BakedFragments.Count; index++)
            {
                VoxelPlatformBakedFragment fragment = BakedFragments[index];
                blocks.SetFragments(fragment.Position, new VoxelPlatformFragmentSpec
                {
                    FragmentPrefab = fragment.FragmentPrefab,
                    FragmentMatrix = fragment.FragmentMatrix
                });
            }

            blocks.RebuildOccupancy();
            destructionTargeting.RebuildIndex();
            meshes.UseBakedChunks(BakedChunks);
        }

        /// <summary>从源几何或烘焙记录重新建立平台运行状态。</summary>
        public void Rebuild()
        {
            // 运行资源已剥离源层级，没有可采集的源几何，只能沿用现有烘焙表面。
            if (HasBakedSurface && !HasBakeSources)
            {
                UseBakedSurface();
                return;
            }

            Clear();
            // 根节点平时是关闭的，重建前先启用，新生成的子对象才会显示。
            meshes.ActivateRoots();
            // 从保留源组件的编辑布局重新收集方块记录。
            sourceSync.IndexSourceBlocks();
            // 占据关系必须先建好，逐分块重建时才能正确剔除接触面。
            blocks.RebuildOccupancy();
            destructionTargeting.RebuildIndex();
            blocks.ForEachChunk(meshes.RebuildChunk);
        }

        /// <summary>按平台局部位置启用或破坏单个方块。</summary>
        public bool SetBlockActive(Vector3 localPosition, bool active)
        {
            // 返回值表示是否找到目标；重复设置同一状态不重复生成碎块。
            if (!blocks.TryGetBlock(VoxelPlatformGeometry.PositionKeyOf(localPosition), out VoxelPlatformBlock block))
                return false;
            if (block.Active == active) return true;
            if (active)
            {
                block.Active = true;
                // 源引用只在编辑布局中存在，烘焙加载的方块没有可恢复的源对象。
                if (blocks.TryGetSource(block.Position, out VoxelPlatformSourceBinding source) && source.Object)
                    source.Object.SetActive(true);
                fragments.Remove(block.Position);
                chunkUpdates.Clear();
                // 先查询变化前的占据索引，确保跨分块的相邻表面也进入刷新范围。
                chunkUpdates.Mark(block);
                blocks.UpdateOccupancyForBlock(block);
                chunkUpdates.Flush();
                return true;
            }

            destroyTargets.Clear();
            destroyTargets.Add(block);
            // 单块破坏沿用 Prefab 上的碎块碰撞配置。
            DestroyBlocks(destroyTargets);
            return true;
        }

        /// <summary>由命中 Collider 找到对应 chunk，并解析命中方块的位置键。</summary>
        public bool TryGetBlockPosition(RaycastHit hit, out Vector3Int positionKey)
            => TryGetContactBlock(hit.collider, hit.point, out positionKey);

        /// <summary>从分块碰撞体和表面位置反查方块，供射线与触发器共用。</summary>
        /// <param name="collider">目标平台的分块碰撞体。</param>
        /// <param name="point">世界空间接触点。</param>
        /// <param name="positionKey">找到的方块局部整数键。</param>
        /// <returns>接触点能定位到有效方块时为真。</returns>
        public bool TryGetContactBlock(Collider collider, Vector3 point, out Vector3Int positionKey)
        {
            if (!meshes.Collisions.TryGetChunk(collider, out Vector3Int chunk) ||
                !blocks.TryGetChunkBlocks(chunk, out List<VoxelPlatformBlock> candidates))
            {
                positionKey = default;
                return false;
            }

            positionKey = default;

            // 命中点先换到平台局部空间，后续比较都在同一套坐标里进行。
            Vector3 platformPoint = Resources.PlatformRoot.InverseTransformPoint(point);
            VoxelPlatformBlock result = null;
            // 命中点可能压在相邻方块的公共边界上，取包围盒距离最小的那个。
            float closestDistance = float.MaxValue;
            foreach (VoxelPlatformBlock block in candidates)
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
            // 位置键是方块在平台局部空间里的稳定标识，命中结果与网络载荷都带它；
            // 需要浮点中心时用 VoxelPlatformGeometry.CenterOf 换算。
            positionKey = result.Position;
            return true;
        }

        /// <summary>按区域体积收集命中方块并执行一次批量破坏。</summary>
        public int DestroyBlocksIn(IReadOnlyList<VoxelPlatformDestructionVolume> volumes, float? collisionDuration)
        {
            destructionTargeting.CollectInVolumes(volumes, Resources.PlatformRoot.localToWorldMatrix, destroyTargets);
            return DestroyBlocks(destroyTargets, collisionDuration);
        }

        /// <summary>从破坏中心向邻接水平 chunk 列扩展并精确筛选命中方块。</summary>
        public int DestroyBlocksAroundWorldCenter(Vector3 worldCenter, float worldRadius,
            float? collisionDuration = null)
        {
            destructionTargeting.CollectAroundWorldCenter(worldCenter, worldRadius, destroyTargets);
            return DestroyBlocks(destroyTargets, collisionDuration);
        }

        /// <summary>同步源对象的启停与移动，并局部刷新或整体重建平台。</summary>
        public void RefreshChangedBlocks()
        {
            // 运行资源只有数据，没有源组件，直接跳过编辑预览用的轮询。
            if (!sourceSync.HasSourceBlocks) return;
            // 移动检测需要整体重建，重建会清空区块表，必须等轮询结束再执行。
            if (sourceSync.PollAndApply()) Rebuild();
        }

        /// <summary>恢复源渲染状态并释放平台的网格、碎块和空间索引。</summary>
        public void Clear()
        {
            // 源渲染状态只能从方块表恢复，必须在表清空之前执行。
            sourceSync.Reset();
            meshes.Clear();
            fragments.Clear();
            blocks.Clear();
            chunkUpdates.Clear();
            destructionTargeting.Clear();
            destroyTargets.Clear();
            destroyedBlocks.Clear();
        }

        /// <summary>停用目标方块、创建碎块并对受影响 chunk 各重建一次。</summary>
        private int DestroyBlocks(IReadOnlyList<VoxelPlatformBlock> targets, float? collisionDuration = null)
        {
            destroyedBlocks.Clear();
            for (int index = 0; index < targets.Count; index++)
            {
                VoxelPlatformBlock block = targets[index];
                block.Active = false;
                // 源引用只在编辑布局中存在，烘焙加载的方块没有可关闭的源对象。
                if (blocks.TryGetSource(block.Position, out VoxelPlatformSourceBinding source) && source.Object)
                    source.Object.SetActive(false);
                // 未登记碎块来源表示该方块没有碎块表现，碎块池按空来源直接跳过。
                blocks.TryGetFragments(block.Position, out VoxelPlatformFragmentSpec fragment);
                fragments.Spawn(block, fragment, collisionDuration);
                destroyedBlocks.Add(block);
            }

            if (destroyedBlocks.Count == 0) return 0;
            // 保留旧占据状态收集受影响邻块，再只改动本次破坏的占据键。
            chunkUpdates.Clear();
            foreach (VoxelPlatformBlock block in destroyedBlocks) chunkUpdates.Mark(block);
            for (int index = 0; index < destroyedBlocks.Count; index++)
                blocks.UpdateOccupancyForBlock(destroyedBlocks[index]);
            chunkUpdates.Flush();
            return destroyedBlocks.Count;
        }
    }
}
