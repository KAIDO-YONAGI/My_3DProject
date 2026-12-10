using System;
using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform.Baking.Editor
{
    /// <summary>将平台源布局转换为可序列化的方块、表面和碰撞分块数据。</summary>
    public static class VoxelPlatformBaking
    {
        /// <summary>烘焙当前源布局并返回生成的网格。</summary>
        /// <param name="renderer">承载源布局与烘焙数据的平台组件。</param>
        public static Mesh[] Bake(VoxelPlatformRenderer renderer) => Bake(renderer, null);

        /// <summary>烘焙当前源布局，并把成功采集的源对象追加到调用方名单。</summary>
        /// <param name="renderer">承载源布局与烘焙数据的平台组件。</param>
        /// <param name="sourceObjects">接收本轮成功采集的源对象；剥离阶段只处理这份名单。</param>
        /// <returns>本轮生成的表面与碰撞网格。</returns>
        public static Mesh[] Bake(VoxelPlatformRenderer renderer, List<GameObject> sourceObjects)
        {
            // 烘焙会写序列化字段和资产，播放中执行会让运行状态和磁盘数据分叉。
            if (Application.isPlaying)
                throw new InvalidOperationException("请在编辑模式预生成平台网格。");
            VoxelPlatformRuntime runtime = renderer.Runtime;
            // 没有源 Cube 就没有可采集的几何，重复烘焙只会清掉已有结果。
            if (!runtime.HasBakeSources)
                throw new InvalidOperationException("请从保留 Intact 的编辑用平台生成烘焙数据。");

            // 先清掉上一轮运行表面，避免旧表面混进本次烘焙的分块统计。
            runtime.Clear();
            // 上一轮烘焙生成的子对象交给构建器复用，平台内的序列化对象引用因此保持不变。
            var objects = new VoxelPlatformBakeObjectPool(renderer.BakedChunks);
            VoxelPlatformMeshBuilder builder = runtime.Meshes;
            builder.SurfaceObjectSource = objects.TakeSurface;
            builder.Collisions.CollisionObjectSource = objects.TakeCollision;
            // 先清旧记录，本次烘焙只写当前源布局的结果。
            runtime.BakedBlocks.Clear();
            runtime.BakedChunks.Clear();
            runtime.BakedFragments.Clear();
            runtime.BakedRenderSettings.Clear();
            var meshes = new List<Mesh>();
            try
            {
                runtime.Rebuild();
                // 根节点创建时带 DontSave，烘焙产物要写进资产，这里必须去掉该标记。
                runtime.Resources.SurfaceRoot.gameObject.hideFlags = HideFlags.None;
                runtime.Resources.CollisionRoot.gameObject.hideFlags = HideFlags.None;
                // 存档只保留运行时需要的字段，源组件引用不写入烘焙数据。
                // 可选名单与烘焙记录来自同一轮成功采集，剥离阶段据此保留跳过的源对象。
                runtime.Blocks.AppendBakedBlocks(runtime.BakedBlocks, runtime.BakedFragments,
                    runtime.BakedRenderSettings, sourceObjects);

                foreach (KeyValuePair<Vector3Int, List<VoxelPlatformSurface>> chunk in builder.Surfaces)
                {
                    // 按分块保存：一个分块一份表面列表加一份碰撞，重建时以分块为单位整体替换。
                    foreach (VoxelPlatformSurface surface in chunk.Value)
                    {
                        // 去掉 DontSave，网格随后作为子资产写入平台资产。
                        surface.Baked = true;
                        surface.Object.hideFlags = HideFlags.None;
                        surface.Mesh.hideFlags = HideFlags.None;
                        meshes.Add(surface.Mesh);
                    }

                    VoxelPlatformCollisionSurface collision = null;
                    if (builder.Collisions.Surfaces.TryGetValue(chunk.Key,
                            out VoxelPlatformCollisionSurface generatedCollision))
                    {
                        collision = generatedCollision;
                        collision.Baked = true;
                        collision.Object.hideFlags = HideFlags.None;
                        collision.Mesh.hideFlags = HideFlags.None;
                        meshes.Add(collision.Mesh);
                    }

                    runtime.BakedChunks.Add(new VoxelPlatformBakedChunk
                    {
                        Position = chunk.Key,
                        Surfaces = chunk.Value,
                        Collision = collision
                    });
                }
            }
            finally
            {
                // 失败时同样要收回复用池、清空运行表面并回写节点引用，否则残留对象会污染下一次烘焙。
                builder.SurfaceObjectSource = null;
                builder.Collisions.CollisionObjectSource = null;
                objects.Release();
                runtime.Clear();
                renderer.CaptureResourceRoots();
            }
            return meshes.ToArray();
        }
    }
}
