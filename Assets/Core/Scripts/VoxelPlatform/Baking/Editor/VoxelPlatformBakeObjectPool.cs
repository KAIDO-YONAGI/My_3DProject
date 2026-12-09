using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform.Baking.Editor
{
    /// <summary>复用上一轮烘焙生成的表面与碰撞子对象，未被复用的在烘焙结束时销毁。</summary>
    public class VoxelPlatformBakeObjectPool
    {
        // 表面与碰撞分开排队：构建器按各自分块重建，两边的对象数量与顺序都不一样。
        private readonly Queue<GameObject> surfaces = new();
        private readonly Queue<GameObject> collisions = new();

        /// <summary>收集上一轮烘焙记录里的表面与碰撞对象。</summary>
        /// <param name="chunks">平台组件上序列化的分块烘焙记录。</param>
        public VoxelPlatformBakeObjectPool(IReadOnlyList<VoxelPlatformBakedChunk> chunks)
        {
            for (int index = 0; index < chunks.Count; index++)
            {
                VoxelPlatformBakedChunk chunk = chunks[index];
                // 只有保存了完整几何的旧记录才有可复用对象，其余记录按分块现场重建。
                if (chunk.Surfaces != null)
                    foreach (VoxelPlatformSurface surface in chunk.Surfaces)
                        if (surface.Object)
                            surfaces.Enqueue(surface.Object);
                if (chunk.Collision != null && chunk.Collision.Object)
                    collisions.Enqueue(chunk.Collision.Object);
            }
        }

        /// <summary>取一个可复用的表面对象，池空时新建。</summary>
        /// <param name="name">新建对象使用的名称。</param>
        public GameObject TakeSurface(string name)
        {
            return surfaces.Count > 0 ? surfaces.Dequeue() : new GameObject(name);
        }

        /// <summary>取一个可复用的碰撞对象，池空时新建。</summary>
        /// <param name="name">新建对象使用的名称。</param>
        public GameObject TakeCollision(string name)
        {
            return collisions.Count > 0 ? collisions.Dequeue() : new GameObject(name);
        }

        /// <summary>销毁本轮没有被复用的旧对象。</summary>
        public void Release()
        {
            while (surfaces.Count > 0) VoxelPlatformResources.Release(surfaces.Dequeue());
            while (collisions.Count > 0) VoxelPlatformResources.Release(collisions.Dequeue());
        }
    }
}
