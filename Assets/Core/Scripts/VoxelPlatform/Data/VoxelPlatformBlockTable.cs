using System;
using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform.Data
{
    /// <summary>按空间分块保存运行方块，并维护占据索引、材质渲染配置、碎块来源与方块尺寸统计。</summary>
    public class VoxelPlatformBlockTable
    {
        // 运行时唯一的方块集合按区块登记，位置查找与分块重建都从所属区块起步。
        private readonly Dictionary<Vector3Int, List<VoxelPlatformBlock>> chunks = new();
        // 遮挡索引只登记启用且能挡住邻居的方块，供接触面剔除与邻块查询使用。
        private readonly Dictionary<Vector3Int, VoxelPlatformBlockOccupancy> occupied = new();
        // 渲染配置按材质保存，合并表面与碰撞体按材质组读取同一份配置。
        private readonly Dictionary<Material, VoxelPlatformRenderSettings> renderSettings = new();
        // 碎块来源按方块位置保存，破坏时按位置取用。
        private readonly Dictionary<Vector3Int, VoxelPlatformFragmentSpec> fragments = new();
        // 源引用只在编辑布局中存在，烘焙加载的方块不登记。
        private readonly Dictionary<Vector3Int, VoxelPlatformSourceBinding> sources = new();
        // 方块在平台局部空间中的最大包围盒半尺寸，世界破坏范围按它扩张后再映射区块。
        private Vector3 maxBlockHalfSize;

        /// <summary>只读遮挡索引，供接触面剔除与邻块查询使用。</summary>
        public IReadOnlyDictionary<Vector3Int, VoxelPlatformBlockOccupancy> Occupied => occupied;

        /// <summary>只读源引用索引，供源布局轮询与恢复使用。</summary>
        public IReadOnlyDictionary<Vector3Int, VoxelPlatformSourceBinding> Sources => sources;

        /// <summary>已登记分块数量。</summary>
        public int ChunkCount => chunks.Count;

        /// <summary>已索引方块的最大包围盒半尺寸。</summary>
        public Vector3 MaxBlockHalfSize => maxBlockHalfSize;

        /// <summary>登记方块记录、所属分块和尺寸统计。</summary>
        public void Index(VoxelPlatformBlock block)
        {
            // 方块进入运行表的唯一入口：网格与材质是合并表面、接触面剔除和破坏表现的前提，
            // 为空说明烘焙数据不完整或源收集漏筛，这里断言一次，后续调用点直接使用。
            Debug.Assert(block.Mesh, "方块记录缺少网格：接触面剔除与命中反查无法建立。");
            Debug.Assert(block.Material, "方块记录缺少材质：合并表面无法按材质分组。");
            // 区块坐标由位置键统一换算，收集、烘焙加载与位置查找因此指向同一分块。
            block.Chunk = VoxelPlatformGeometry.ChunkOfPosition(block.Position);
            if (!chunks.TryGetValue(block.Chunk, out List<VoxelPlatformBlock> list))
                chunks.Add(block.Chunk, list = new List<VoxelPlatformBlock>());
            list.Add(block);
            maxBlockHalfSize = Vector3.Max(maxBlockHalfSize, VoxelPlatformGeometry.LocalHalfSize(block));
        }

        /// <summary>按位置键从占据索引或所属 chunk 定位方块记录。</summary>
        public bool TryGetBlock(Vector3Int position, out VoxelPlatformBlock block)
        {
            // 占据索引只登记启用方块，先查它能让常见命中早日结束；其余方块退回所属区块。
            if (occupied.TryGetValue(position, out VoxelPlatformBlockOccupancy entry))
            {
                block = FindChunkBlock(entry.Chunk, position);
                if (block != null) return true;
            }

            if (!chunks.TryGetValue(VoxelPlatformGeometry.ChunkOfPosition(position),
                    out List<VoxelPlatformBlock> candidates))
            {
                block = null;
                return false;
            }

            for (int index = 0; index < candidates.Count; index++)
            {
                if (candidates[index].Position != position) continue;
                block = candidates[index];
                return true;
            }

            block = null;
            return false;
        }

        /// <summary>取得一个三维 chunk 内登记的方块候选。</summary>
        public bool TryGetChunkBlocks(Vector3Int chunk, out List<VoxelPlatformBlock> blocks)
        {
            return chunks.TryGetValue(chunk, out blocks);
        }

        /// <summary>按材质取得合并表面与碰撞体沿用的渲染配置。</summary>
        public bool TryGetRenderSettings(Material material, out VoxelPlatformRenderSettings settings)
        {
            return renderSettings.TryGetValue(material, out settings);
        }

        /// <summary>登记一种材质的渲染配置；同一材质只保留首次登记的值。</summary>
        public void SetRenderSettings(Material material, VoxelPlatformRenderSettings settings)
        {
            if (!renderSettings.ContainsKey(material)) renderSettings.Add(material, settings);
        }

        /// <summary>按位置取得碎块来源；未登记表示该方块没有碎块表现。</summary>
        public bool TryGetFragments(Vector3Int position, out VoxelPlatformFragmentSpec fragment)
        {
            return fragments.TryGetValue(position, out fragment);
        }

        /// <summary>登记方块的碎块来源；来源 Prefab 为空时跳过。</summary>
        public void SetFragments(Vector3Int position, VoxelPlatformFragmentSpec fragment)
        {
            if (fragment.FragmentPrefab) fragments[position] = fragment;
        }

        /// <summary>按位置取得编辑布局中的源对象引用。</summary>
        public bool TryGetSource(Vector3Int position, out VoxelPlatformSourceBinding source)
        {
            return sources.TryGetValue(position, out source);
        }

        /// <summary>登记编辑布局中的源对象引用。</summary>
        public void SetSource(Vector3Int position, VoxelPlatformSourceBinding source)
        {
            sources[position] = source;
        }

        /// <summary>对当前已登记的三维 chunk 执行只读回调。</summary>
        public void ForEachChunk(Action<Vector3Int> visitor)
        {
            foreach (Vector3Int chunk in chunks.Keys) visitor(chunk);
        }

        /// <summary>对当前已登记的全部方块执行只读回调。</summary>
        public void ForEachBlock(Action<VoxelPlatformBlock> visitor)
        {
            foreach (List<VoxelPlatformBlock> list in chunks.Values)
                for (int index = 0; index < list.Count; index++)
                    visitor(list[index]);
        }

        /// <summary>将运行索引中的方块记录、碎块来源与渲染配置追加为烘焙数据。</summary>
        public void AppendBakedBlocks(List<VoxelPlatformBakedBlock> results,
            List<VoxelPlatformBakedFragment> bakedFragments,
            List<VoxelPlatformBakedRenderSettings> bakedRenderSettings,
            List<GameObject> sourceObjects = null)
        {
            foreach (List<VoxelPlatformBlock> list in chunks.Values)
                for (int index = 0; index < list.Count; index++)
                {
                    VoxelPlatformBlock block = list[index];
                    results.Add(block.ToBaked());
                    if (fragments.TryGetValue(block.Position, out VoxelPlatformFragmentSpec fragment))
                        bakedFragments.Add(new VoxelPlatformBakedFragment
                        {
                            Position = block.Position,
                            FragmentPrefab = fragment.FragmentPrefab,
                            FragmentMatrix = fragment.FragmentMatrix
                        });
                    // 烘焙剥离仅使用本轮成功登记的源对象；留空表示调用方只读取烘焙数据。
                    if (sourceObjects != null && sources.TryGetValue(block.Position,
                            out VoxelPlatformSourceBinding source) && source.Object)
                        sourceObjects.Add(source.Object);
                }

            foreach (KeyValuePair<Material, VoxelPlatformRenderSettings> entry in renderSettings)
                bakedRenderSettings.Add(new VoxelPlatformBakedRenderSettings
                {
                    Material = entry.Key,
                    Layer = entry.Value.Layer,
                    ShadowCastingMode = entry.Value.ShadowCastingMode,
                    ReceiveShadows = entry.Value.ReceiveShadows,
                    LightProbeUsage = entry.Value.LightProbeUsage,
                    ReflectionProbeUsage = entry.Value.ReflectionProbeUsage,
                    RenderingLayerMask = entry.Value.RenderingLayerMask,
                    AllowOcclusionWhenDynamic = entry.Value.AllowOcclusionWhenDynamic
                });
        }

        /// <summary>按单个方块的当前状态更新遮挡占据索引。</summary>
        public void UpdateOccupancyForBlock(VoxelPlatformBlock block)
        {
            occupied.Remove(block.Position);
            if (!chunks.TryGetValue(block.Chunk, out List<VoxelPlatformBlock> candidates)) return;
            for (int index = 0; index < candidates.Count; index++)
            {
                VoxelPlatformBlock candidate = candidates[index];
                if (candidate.Position != block.Position || !candidate.Occludes || !candidate.Active) continue;
                occupied[block.Position] = new VoxelPlatformBlockOccupancy
                {
                    Chunk = candidate.Chunk,
                    Active = candidate.Active
                };
            }
        }

        /// <summary>从当前运行记录重建启用且具有遮挡作用的方块索引。</summary>
        public void RebuildOccupancy()
        {
            occupied.Clear();
            // 三维中心包含高度；重复键使用赋值建立索引，避免保存资源时抛出重复键异常。
            // 已破坏的方块不再遮挡邻居，建索引时就要排除。
            foreach (List<VoxelPlatformBlock> list in chunks.Values)
                for (int index = 0; index < list.Count; index++)
                {
                    VoxelPlatformBlock block = list[index];
                    if (!block.Occludes || !block.Active) continue;
                    occupied[block.Position] = new VoxelPlatformBlockOccupancy
                    {
                        Chunk = block.Chunk,
                        Active = block.Active
                    };
                }
        }

        /// <summary>释放方块表、占据索引、材质配置、碎块来源、源引用和尺寸统计。</summary>
        public void Clear()
        {
            chunks.Clear();
            occupied.Clear();
            renderSettings.Clear();
            fragments.Clear();
            sources.Clear();
            maxBlockHalfSize = Vector3.zero;
        }

        // 在指定分块里按位置查找方块，供占据索引命中后回到分块列表取记录。
        private VoxelPlatformBlock FindChunkBlock(Vector3Int chunk, Vector3Int position)
        {
            if (!chunks.TryGetValue(chunk, out List<VoxelPlatformBlock> candidates)) return null;
            for (int index = 0; index < candidates.Count; index++)
            {
                if (candidates[index].Position == position) return candidates[index];
            }

            return null;
        }
    }
}
