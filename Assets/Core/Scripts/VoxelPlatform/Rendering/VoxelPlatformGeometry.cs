using System;
using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform.Rendering
{
    /// <summary>处理方块几何和邻接面剔除，并缓存源网格的可见面变体。</summary>
    public class VoxelPlatformGeometry
    {
        // 位置键保留局部中心的小数部分，避免把半格布局或不同高度压进同一格。
        public const int PositionPrecision = 10000;
        // 分块是重建的最小单位；8 格一块让一次改动只重算附近表面，同时保留足够的合并批量。
        public const int ChunkSize = 8;
        // 顺序与掩码位一一对应，调整顺序会让已缓存的变体和烘焙网格对不上。
        public static readonly Vector3Int[] Directions =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up,
            Vector3Int.down, Vector3Int.forward, Vector3Int.back
        };

        // 变体按源网格加掩码缓存，同一素材的所有方块共用一份剔除后的网格。
        private readonly Dictionary<Mesh, Dictionary<int, Mesh>> meshVariants =new();

        // 局部中心按位置精度取整成方块键，收集与查找共用同一套落格规则。
        public static Vector3Int PositionKeyOf(Vector3 localPosition)
        {
            return Vector3Int.RoundToInt(localPosition * PositionPrecision);
        }

        // 方块键换回平台局部中心；命中结果与网络载荷共用这一套换算，避免两处各写一次除法。
        public static Vector3 CenterOf(Vector3Int position)
        {
            return (Vector3)position / PositionPrecision;
        }

        // 方块键换算区块坐标；整数除法对负坐标向下取整，与局部中心的取整结果一致。
        public static Vector3Int ChunkOfPosition(Vector3Int position)
        {
            const int length = PositionPrecision * ChunkSize;
            return new Vector3Int(FloorDiv(position.x, length),
                FloorDiv(position.y, length), FloorDiv(position.z, length));
        }

        // 局部中心先取方块键再换算区块，负坐标与边界值都只有一种解释。
        public static Vector3Int ChunkOf(Vector3 localCenter)
        {
            return ChunkOfPosition(PositionKeyOf(localCenter));
        }

        // 方块在平台局部空间中的包围盒半尺寸，用于把世界破坏范围保守扩张到方块覆盖范围。
        public static Vector3 LocalHalfSize(VoxelPlatformBlock block)
        {
            return TransformExtents(block.Matrix, block.Mesh.bounds.extents);
        }

        // 3×3 线性部分取绝对值后变换半尺寸，局部与世界空间的轴对齐包围盒共用同一段数学。
        public static Vector3 TransformExtents(Matrix4x4 matrix, Vector3 extents)
        {
            return new Vector3(
                Mathf.Abs(matrix.m00) * extents.x + Mathf.Abs(matrix.m01) * extents.y + Mathf.Abs(matrix.m02) * extents.z,
                Mathf.Abs(matrix.m10) * extents.x + Mathf.Abs(matrix.m11) * extents.y + Mathf.Abs(matrix.m12) * extents.z,
                Mathf.Abs(matrix.m20) * extents.x + Mathf.Abs(matrix.m21) * extents.y + Mathf.Abs(matrix.m22) * extents.z);
        }

        private static int FloorDiv(int value, int divisor)
        {
            // C# 的整数除法向零取整，负余数要再减一才等于向下取整。
            int quotient = value / divisor;
            return value < 0 && quotient * divisor != value ? quotient - 1 : quotient;
        }

        public static bool IsUnitCube(Mesh mesh, Matrix4x4 matrix)
        {
            // 接触面剔除依赖标准单位 Cube；缩放、斜转与镜像几何保留完整表面。
            if (mesh.vertexCount != 24 || mesh.triangles.Length != 36 ||
                (mesh.bounds.size - Vector3.one).sqrMagnitude > 0.000001f ||
                mesh.bounds.center.sqrMagnitude > 0.000001f)
                return false;
            // 三个基轴变换后必须仍是整数坐标的单位向量，方块才是轴对齐等距排布。
            foreach (Vector3 axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
            {
                Vector3 transformed = matrix.MultiplyVector(axis);
                if ((transformed - (Vector3)Vector3Int.RoundToInt(transformed)).sqrMagnitude > 0.000001f ||
                    Mathf.Abs(transformed.sqrMagnitude - 1) > 0.0001f)
                    return false;
            }
            return matrix.determinant > 0;
        }

        public static int VisibleMask(VoxelPlatformBlock block,
            IReadOnlyDictionary<Vector3Int, VoxelPlatformBlockOccupancy> occupied)
        {
            int mask = 0;
            for (int index = 0; index < Directions.Length; index++)
            {
                // 掩码以源网格面为单位，邻居查询方向则转换到平台局部坐标系。
                Vector3Int offset = Vector3Int.RoundToInt(block.Matrix.MultiplyVector(Directions[index]));
                // 位为 1 表示该面朝向空位需要绘制，六个面刚好占满一个 int 的低六位。
                if (!block.Occludes ||
                    !occupied.TryGetValue(block.Position + offset * PositionPrecision,
                        out VoxelPlatformBlockOccupancy neighbor) ||
                    !neighbor.Active)
                    mask |= 1 << index;
            }
            return mask;
        }

        public Mesh GetVariant(VoxelPlatformBlock block, int mask)
        {
            // 六面全可见时没有面可剔，直接返回源网格，省掉一份完全相同的副本。
            if (mask == 63) return block.Mesh;
            // 首次用到该源网格时建立一层子缓存，按掩码分桶。
            if (!meshVariants.TryGetValue(block.Mesh, out Dictionary<int, Mesh> variants))
                meshVariants.Add(block.Mesh, variants = new Dictionary<int, Mesh>());
            // 同一掩码只需生成一次，同素材的其他方块直接复用。
            if (variants.TryGetValue(mask, out Mesh cached)) return cached;

            Vector3[] vertices = block.Mesh.vertices;
            int[] triangles = block.Mesh.triangles;
            var visible = new List<int>();
            // 按三角形法线归入六个轴向面；找不到对应方向的斜转表面无法参与剔除，原样保留。
            for (int index = 0; index < triangles.Length; index += 3)
            {
                Vector3 normal = Vector3.Cross(vertices[triangles[index + 1]] - vertices[triangles[index]],
                    vertices[triangles[index + 2]] - vertices[triangles[index]]).normalized;
                int face = Array.IndexOf(Directions, Vector3Int.RoundToInt(normal));
                if (face >= 0 && (mask & (1 << face)) == 0) continue;
                visible.Add(triangles[index]);
                visible.Add(triangles[index + 1]);
                visible.Add(triangles[index + 2]);
            }

            // 保留 UV、法线等顶点属性，只替换索引；共享源 Mesh 始终保持原样。
            Mesh mesh = UnityEngine.Object.Instantiate(block.Mesh);
            mesh.name = block.Mesh.name + "_Faces_" + mask;
            mesh.hideFlags = HideFlags.DontSave;
            mesh.SetTriangles(visible, 0);
            variants.Add(mask, mesh);
            return mesh;
        }

        public void Clear()
        {
            // 变体是平台自己创建的临时网格，清空时必须逐个释放。
            foreach (Dictionary<int, Mesh> variants in meshVariants.Values)
                foreach (Mesh mesh in variants.Values) VoxelPlatformResources.Release(mesh);
            meshVariants.Clear();
        }
    }
}
