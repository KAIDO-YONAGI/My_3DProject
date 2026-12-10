using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Core.Scripts.VoxelPlatform.Data
{
    /// <summary>保存方块的落格、遮挡资格、启停状态和几何。</summary>
    public class VoxelPlatformBlock
    {
        // 位置键是放大后的整数，用于索引和掩码比较；对外接口仍使用局部中心坐标。
        public Vector3Int Position;
        // 分块由位置键换算而来，是重建和烘焙的单位。
        public Vector3Int Chunk;
        // 只有标准单位 Cube 才遮挡邻居，其余几何始终保留全部表面。
        public bool Occludes;
        public bool Active;
        // 网格与材质是合并表面、接触面剔除、碰撞和命中反查的前提。
        public Mesh Mesh;
        public Material Material;
        public Matrix4x4 Matrix; // Intact 网格局部空间到平台局部空间。

        public VoxelPlatformBakedBlock ToBaked()
        {
            return new VoxelPlatformBakedBlock
            {
                Position = Position,
                Chunk = Chunk,
                Occludes = Occludes,
                Active = Active,
                Mesh = Mesh,
                Material = Material,
                Matrix = Matrix
            };
        }
    }

    /// <summary>保存占据索引中一个活动方块的所属分块与启停状态。</summary>
    public struct VoxelPlatformBlockOccupancy
    {
        public Vector3Int Chunk;
        public bool Active;
    }

    /// <summary>保存方块的碎块来源 Prefab 与碎块装配矩阵。</summary>
    public struct VoxelPlatformFragmentSpec
    {
        // 碎块 Prefab 为空表示该方块没有碎块表现。
        public GameObject FragmentPrefab;
        public Matrix4x4 FragmentMatrix; // Cube 容器到平台局部空间，保留 Intact 自身偏移。
    }

    /// <summary>保存合并表面与碰撞体沿用的方块渲染配置。</summary>
    public struct VoxelPlatformRenderSettings
    {
        public int Layer;
        public ShadowCastingMode ShadowCastingMode;
        public bool ReceiveShadows;
        public LightProbeUsage LightProbeUsage;
        public ReflectionProbeUsage ReflectionProbeUsage;
        public uint RenderingLayerMask;
        public bool AllowOcclusionWhenDynamic;
    }

    /// <summary>保存编辑布局中方块对应的源对象引用。</summary>
    /// <remarks>只有从源布局采集的方块带有该对象，烘焙加载的方块为空。</remarks>
    public class VoxelPlatformSourceBinding
    {
        public MeshRenderer Renderer;
        public Transform Transform;
        public GameObject Object;
        // 源渲染的原始开关，退出预览时按它恢复。
        public bool OriginalForceOff;
    }

    /// <summary>保存可内联序列化到平台组件的单块烘焙数据。</summary>
    [Serializable]
    public class VoxelPlatformBakedBlock
    {
        public Vector3Int Position;
        public Vector3Int Chunk;
        public bool Occludes;
        public bool Active;
        public Mesh Mesh;
        public Material Material;
        public Matrix4x4 Matrix;

        public VoxelPlatformBlock ToRuntimeBlock()
        {
            // 从烘焙数据还原运行记录，源对象引用保持为空。
            return new VoxelPlatformBlock
            {
                Position = Position,
                Chunk = Chunk,
                Occludes = Occludes,
                Active = Active,
                Mesh = Mesh,
                Material = Material,
                Matrix = Matrix
            };
        }
    }

    /// <summary>保存一条可内联序列化到平台组件的碎块来源记录。</summary>
    [Serializable]
    public class VoxelPlatformBakedFragment
    {
        public Vector3Int Position;
        public GameObject FragmentPrefab;
        public Matrix4x4 FragmentMatrix;
    }

    /// <summary>保存一种材质可内联序列化到平台组件的渲染配置。</summary>
    [Serializable]
    public class VoxelPlatformBakedRenderSettings
    {
        public Material Material;
        public int Layer;
        public ShadowCastingMode ShadowCastingMode;
        public bool ReceiveShadows;
        public LightProbeUsage LightProbeUsage;
        public ReflectionProbeUsage ReflectionProbeUsage;
        public uint RenderingLayerMask;
        public bool AllowOcclusionWhenDynamic;
    }

    /// <summary>记录一个分块表面对象及其网格、三角形统计和烘焙资产状态。</summary>
    [Serializable]
    public class VoxelPlatformSurface
    {
        public GameObject Object;
        public Mesh Mesh;
        // 生成时算好，卸载时直接回减统计，不再遍历网格。
        public int Triangles;
        // true 表示对象属于烘焙资产，替换时只能隐藏。
        public bool Baked;
    }

    /// <summary>记录一个分块碰撞对象及其网格和烘焙资产状态。</summary>
    [Serializable]
    public class VoxelPlatformCollisionSurface
    {
        public GameObject Object;
        public Mesh Mesh;
        // true 表示碰撞对象属于烘焙资产，替换时只能隐藏。
        public bool Baked;
    }

    /// <summary>保存一个 chunk 的全部材质表面和合并碰撞记录。</summary>
    [Serializable]
    public class VoxelPlatformBakedChunk
    {
        public Vector3Int Position;
        // 同一分块可能按多种材质拆成多个表面，所以这里存列表。
        public List<VoxelPlatformSurface> Surfaces;
        // 分块内所有方块合成一份碰撞，没有方块时为空。
        public VoxelPlatformCollisionSurface Collision;
    }
}
