using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform.Destruction
{
    /// <summary>把世界空间的破坏范围映射为平台内候选方块。</summary>
    public class VoxelPlatformDestructionTargeting
    {
        private static readonly Vector2Int[] HorizontalDirections =
        {
            Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down
        };

        private readonly Transform platformRoot;
        private readonly VoxelPlatformBlockTable blocks;
        // 世界水平列索引：键是世界 XZ 坐标按 ChunkSize 划出的列，值是这一列覆盖的全部方块。
        // 攻击半径是不限高度的水平圆，按列组织后一次查询只访问圆覆盖的列，不必遍历平台全部方块。
        private readonly Dictionary<Vector2Int, List<VoxelPlatformBlock>> horizontalColumns = new();
        // 扩展时的关闭表：四邻域会把同一列反复提出，用它保证每列只入队、只扫描一次。
        private readonly HashSet<Vector2Int> visitedHorizontalColumns = new();
        // 待扫描列的队列。用 List 加游标代替 Queue，查询之间复用容量，稳态下查询不再分配。
        private readonly List<Vector2Int> pendingHorizontalColumns = new();
        // 建索引时记录的平台世界矩阵。列坐标在世界空间，平台移动或旋转后旧列失效，靠它判断是否重建。
        private Matrix4x4 horizontalIndexTransform;
        // 索引是否已经建立过。没有这个标志就无法区分“从未建立”和“矩阵恰好为单位矩阵”。
        private bool horizontalIndexInitialized;
        // 重建索引期间的世界矩阵，由回调逐块读取，避免每个方块重复取 localToWorld。
        private Matrix4x4 indexLocalToWorld;

        public VoxelPlatformDestructionTargeting(Transform platformRoot, VoxelPlatformBlockTable blocks)
        {
            this.platformRoot = platformRoot;
            this.blocks = blocks;
        }

        /// <summary>最近一次圆形查询实际检查的水平 chunk 列数。</summary>
        public int LastCandidateColumnCount { get; private set; }

        /// <summary>按当前平台世界变换重建水平 chunk 列索引。</summary>
        public void RebuildIndex()
        {
            horizontalColumns.Clear();
            indexLocalToWorld = platformRoot.localToWorldMatrix;
            blocks.ForEachBlock(IndexBlock);
            horizontalIndexTransform = indexLocalToWorld;
            horizontalIndexInitialized = true;
        }

        // 把一个方块归入它所在的世界水平 chunk 列。
        private void IndexBlock(VoxelPlatformBlock block)
        {
            // 网格是方块表登记时保证非空的必填字段，索引直接按它取中心。
            Vector2Int column = HorizontalColumnOf(GetWorldBlockCenter(block, indexLocalToWorld));
            if (!horizontalColumns.TryGetValue(column, out List<VoxelPlatformBlock> columnBlocks))
                horizontalColumns.Add(column, columnBlocks = new List<VoxelPlatformBlock>());
            columnBlocks.Add(block);
        }

        /// <summary>从破坏中心向邻接水平 chunk 列扩展并精确筛选命中方块。</summary>
        /// <remarks>以破坏中心所在列为起点向四邻域扩展，只进入与圆相交的列，列内按方块中心的水平距离筛选。</remarks>
        public void CollectAroundWorldCenter(Vector3 worldCenter, float worldRadius,
            List<VoxelPlatformBlock> results)
        {
            // 结果与两张工作表都只清空、不释放容量，连续破坏时不再产生新的托管分配。
            results.Clear();
            LastCandidateColumnCount = 0;
            pendingHorizontalColumns.Clear();
            visitedHorizontalColumns.Clear();
            if (blocks.ChunkCount == 0) return;
            // 半径来自攻击配置或网络请求，先挡掉 NaN 与无穷，避免后续平方比较全部失效。
            if (float.IsNaN(worldRadius) || float.IsInfinity(worldRadius)) return;

            // 方块中心与列坐标都在世界空间；平台变换变化后先重建索引，再按本次矩阵查询。
            Matrix4x4 localToWorld = platformRoot.localToWorldMatrix;
            EnsureIndexCurrent(localToWorld);
            float radius = Mathf.Max(0f, worldRadius);
            // 距离比较全程使用平方值，省掉开方，命中集合不变。
            float radiusSquared = radius * radius;
            // 扩展从破坏中心所在的列开始；起点先入关闭表，循环中不会再回到它。
            Vector2Int start = HorizontalColumnOf(worldCenter);
            pendingHorizontalColumns.Add(start);
            visitedHorizontalColumns.Add(start);

            // 宽度优先遍历：游标前进代替出队，表在循环中只增不减。
            for (int cursor = 0; cursor < pendingHorizontalColumns.Count; cursor++)
            {
                Vector2Int column = pendingHorizontalColumns[cursor];
                // 没有登记方块的列只参与扩展，不计入实际扫描的列数。
                if (horizontalColumns.TryGetValue(column, out List<VoxelPlatformBlock> candidates))
                {
                    LastCandidateColumnCount++;
                    for (int index = 0; index < candidates.Count; index++)
                    {
                        VoxelPlatformBlock block = candidates[index];
                        // 已破坏的方块仍留在列里，查询时按活动状态过滤。
                        if (!block.Active) continue;

                        // 只有水平距离参与判定：圆形攻击不限高度，同一列不同高度的方块一视同仁。
                        Vector3 blockCenter = GetWorldBlockCenter(block, localToWorld);
                        float dx = blockCenter.x - worldCenter.x;
                        float dz = blockCenter.z - worldCenter.z;
                        if (dx * dx + dz * dz <= radiusSquared) results.Add(block);
                    }
                }

                // 四邻域扩展；列的 8×8 矩形与圆不相交时不再深入，边缘的列因此被裁掉。
                for (int direction = 0; direction < HorizontalDirections.Length; direction++)
                {
                    Vector2Int neighbor = column + HorizontalDirections[direction];
                    // 先入关闭表再判断相交：访问过的列无论是否相交，之后都不再重复检查。
                    if (visitedHorizontalColumns.Add(neighbor) &&
                        HorizontalColumnIntersectsCircle(neighbor, worldCenter, radiusSquared))
                        pendingHorizontalColumns.Add(neighbor);
                }
            }
        }

        // 先把多份体积合并成保守的局部范围并映射到区块，每区块只扫描一次，
        // 最终仍按世界包围盒精确判定，重叠体积覆盖的同一方块只进入结果一次。
        /// <summary>只在区域体积覆盖的三维 chunk 中收集相交方块，合并重叠体积结果。</summary>
        public void CollectInVolumes(IReadOnlyList<VoxelPlatformDestructionVolume> volumes, Matrix4x4 localToWorld,
            List<VoxelPlatformBlock> results)
        {
            results.Clear();
            if (volumes.Count == 0 || blocks.ChunkCount == 0) return;

            Bounds worldRange = volumes[0].WorldBounds;
            for (int index = 1; index < volumes.Count; index++) worldRange.Encapsulate(volumes[index].WorldBounds);

            // 包围盒角点换到平台局部空间，再按最大方块半尺寸扩张，得到保守的方块覆盖范围。
            Matrix4x4 worldToLocal = localToWorld.inverse;
            Vector3 min = worldRange.min;
            Vector3 max = worldRange.max;
            Vector3 localMin = Vector3.positiveInfinity;
            Vector3 localMax = Vector3.negativeInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                Vector3 local = worldToLocal.MultiplyPoint3x4(point);
                localMin = Vector3.Min(localMin, local);
                localMax = Vector3.Max(localMax, local);
            }

            localMin -= blocks.MaxBlockHalfSize;
            localMax += blocks.MaxBlockHalfSize;
            // 范围映射到区块坐标，不存在的区块直接跳过。
            Vector3Int minChunk = VoxelPlatformGeometry.ChunkOf(localMin);
            Vector3Int maxChunk = VoxelPlatformGeometry.ChunkOf(localMax);
            for (int x = minChunk.x; x <= maxChunk.x; x++)
            for (int y = minChunk.y; y <= maxChunk.y; y++)
            for (int z = minChunk.z; z <= maxChunk.z; z++)
            {
                if (!blocks.TryGetChunkBlocks(new Vector3Int(x, y, z),
                        out List<VoxelPlatformBlock> candidates))
                    continue;
                for (int index = 0; index < candidates.Count; index++)
                {
                    VoxelPlatformBlock block = candidates[index];
                    if (!block.Active) continue;
                    Bounds bounds = GetWorldBounds(block, localToWorld);
                    for (int volume = 0; volume < volumes.Count; volume++)
                    {
                        if (!volumes[volume].Overlaps(bounds)) continue;
                        results.Add(block);
                        break;
                    }
                }
            }
        }

        /// <summary>释放世界列索引、扩展缓冲和查询统计。</summary>
        public void Clear()
        {
            horizontalColumns.Clear();
            visitedHorizontalColumns.Clear();
            pendingHorizontalColumns.Clear();
            // 旧矩阵由初始化标志门控，这里只让索引失效。
            horizontalIndexInitialized = false;
            LastCandidateColumnCount = 0;
        }

        /// <summary>平台世界变换改变时重建水平 chunk 列索引。</summary>
        private void EnsureIndexCurrent(Matrix4x4 localToWorld)
        {
            if (horizontalIndexInitialized && horizontalIndexTransform.Equals(localToWorld)) return;
            RebuildIndex();
        }

        /// <summary>计算方块网格中心在世界空间中的坐标。</summary>
        private static Vector3 GetWorldBlockCenter(VoxelPlatformBlock block, Matrix4x4 localToWorld)
        {
            Vector3 localCenter = block.Matrix.MultiplyPoint3x4(block.Mesh.bounds.center);
            return localToWorld.MultiplyPoint3x4(localCenter);
        }

        /// <summary>将世界 XZ 坐标换算为水平 chunk 列坐标。</summary>
        private static Vector2Int HorizontalColumnOf(Vector3 worldPosition)
        {
            return new Vector2Int(
                Mathf.FloorToInt(worldPosition.x / VoxelPlatformGeometry.ChunkSize),
                Mathf.FloorToInt(worldPosition.z / VoxelPlatformGeometry.ChunkSize));
        }

        /// <summary>判断水平 chunk 列的矩形是否与圆形范围相交。</summary>
        private static bool HorizontalColumnIntersectsCircle(Vector2Int column, Vector3 center,
            float radiusSquared)
        {
            float size = VoxelPlatformGeometry.ChunkSize;
            float minX = column.x * size;
            float minZ = column.y * size;
            float closestX = Mathf.Clamp(center.x, minX, minX + size);
            float closestZ = Mathf.Clamp(center.z, minZ, minZ + size);
            float dx = center.x - closestX;
            float dz = center.z - closestZ;
            return dx * dx + dz * dz <= radiusSquared;
        }

        // 旋转后的轴对齐包围盒；整数 90 度旋转时与方块本身完全重合。
        /// <summary>计算方块网格变换后的世界轴对齐包围盒。</summary>
        private static Bounds GetWorldBounds(VoxelPlatformBlock block, Matrix4x4 localToWorld)
        {
            Matrix4x4 matrix = localToWorld * block.Matrix;
            Bounds local = block.Mesh.bounds;
            Vector3 center = matrix.MultiplyPoint3x4(local.center);
            Vector3 size = VoxelPlatformGeometry.TransformExtents(matrix, local.extents) * 2f;
            return new Bounds(center, size);
        }
    }
}
