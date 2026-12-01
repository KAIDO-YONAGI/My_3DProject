using UnityEngine;

namespace Core.Scripts.VoxelPlatform
{
    /// <summary>管理单个平台的生成节点与 Unity 对象释放方式。</summary>
    public class VoxelPlatformResources
    {
        public Transform PlatformRoot { get; }
        public Transform SurfaceRoot { get; private set; }
        public Transform CollisionRoot { get; private set; }
        public Transform FragmentRoot { get; private set; }

        /// <summary>接收平台坐标系和已序列化的节点；缺少的节点在使用时创建。</summary>
        public VoxelPlatformResources(Transform platformRoot, Transform surfaceRoot,
            Transform collisionRoot, Transform fragmentRoot)
        {
            PlatformRoot = platformRoot;
            SurfaceRoot = surfaceRoot;
            CollisionRoot = collisionRoot;
            FragmentRoot = fragmentRoot;
        }

        public Transform EnsureSurfaceRoot()
        {
            if (!SurfaceRoot) SurfaceRoot = CreateRoot("CombinedSurface");
            return SurfaceRoot;
        }

        public Transform EnsureCollisionRoot()
        {
            if (!CollisionRoot) CollisionRoot = CreateRoot("CombinedCollision");
            return CollisionRoot;
        }

        public Transform EnsureFragmentRoot()
        {
            if (!FragmentRoot) FragmentRoot = CreateRoot("FragmentsRuntime");
            return FragmentRoot;
        }

        /// <summary>创建归属此平台且初始关闭的运行对象根节点。</summary>
        private Transform CreateRoot(string name)
        {
            // 运行生成物按平台隔离；烘焙入口把持久化对象改为可保存。
            var group = new GameObject(name);
            group.transform.SetParent(PlatformRoot, false);
            group.hideFlags = HideFlags.DontSave;
            // 子对象挂接完成后再启用整个容器。
            group.SetActive(false);
            return group.transform;
        }

        /// <summary>按播放状态选择延迟销毁或立即销毁 Unity 运行对象。</summary>
        public static void Release(Object value)
        {
            if (!value) return;
            // 编辑模式使用立即销毁，运行模式让 Unity 在帧末回收对象。
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }
    }
}
