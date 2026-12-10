using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Core.Scripts.VoxelPlatform.Baking.Editor
{
    /// <summary>提供平台网格烘焙的 Unity 编辑器菜单入口，并写回 Prefab 或场景资产。</summary>
    public static class VoxelPlatformRendererBaker
    {
        private const string OutputFolder = "Assets/Materials/Models/MinecraftClassic/Generated";
        private const string AuthoringSuffix = "_Authoring";

        [MenuItem("CONTEXT/VoxelPlatformRenderer/Bake Platform Surface")]
        private static void BakeContext(MenuCommand command)
        {
            // 烘焙会改资产和场景层级，播放中的状态不能作为输入。
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var renderer = (VoxelPlatformRenderer)command.context;
            // Prefab 编辑模式里的对象属于预览场景，只能按资产路径烘焙。
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null)
            {
                BakePrefab(stage.assetPath);
                return;
            }
            // 资产里的组件不能直接改动，交给资产路径分支处理。
            if (EditorUtility.IsPersistent(renderer))
            {
                string path = AssetDatabase.GetAssetPath(renderer);
                BakePrefab(path);
                return;
            }
            // 场景实例先解包，烘焙结果才能直接写回场景层级。
            UnpackPlatform(renderer);
            BakeAndStripSourceHierarchy(renderer, SceneAssetPath(renderer));
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
        }

        [MenuItem("My_3DProject/Platform/Bake Active Scene Surfaces")]
        public static void BakeActiveScene()
        {
            // 批量入口：遍历场景里的所有平台逐个重烤，最后统一保存一次场景。
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (VoxelPlatformRenderer renderer in
                         root.GetComponentsInChildren<VoxelPlatformRenderer>(true))
                {
                    // 已经没有源 Cube 的平台不需要重烤，跳过才能反复执行整场景烘焙。
                    if (!VoxelPlatformSourceSync.HasSourceGeometry(renderer.transform)) continue;
                    UnpackPlatform(renderer);
                    BakeAndStripSourceHierarchy(renderer, SceneAssetPath(renderer));
                }
            }
            EditorSceneManager.SaveScene(scene);
        }

        public static void BakePrefab(string prefabPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string name = Path.GetFileNameWithoutExtension(prefabPath);
            // 允许直接传入 _Authoring 源 Prefab，最终产物仍然落到烘焙 Prefab 上。
            if (name.EndsWith(AuthoringSuffix))
                prefabPath = Path.GetDirectoryName(prefabPath).Replace('\\', '/') + "/" +
                             name.Substring(0, name.Length - AuthoringSuffix.Length) + ".prefab";
            // 首次烘焙时留下 _Authoring 副本：源 Cube 层级保存在副本里，产物 Prefab 只存合并结果。
            string authoringPath = GetAuthoringPrefabPath(prefabPath);
            if (authoringPath != prefabPath &&
                !AssetDatabase.LoadAssetAtPath<GameObject>(authoringPath))
            {
                if (!AssetDatabase.CopyAsset(prefabPath, authoringPath))
                    throw new IOException("无法创建平台源 Prefab：" + authoringPath);
                AssetDatabase.ImportAsset(authoringPath);
            }

            // 在隔离的预览场景里改 Prefab，避免污染当前打开的场景。
            GameObject contents = PrefabUtility.LoadPrefabContents(authoringPath);
            try
            {
                var renderer = contents.GetComponent<VoxelPlatformRenderer>();
                if (!renderer) return;
                string assetPath = GetPrefabAssetPath(prefabPath);
                BakeAndStripSourceHierarchy(renderer, assetPath);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                AssetDatabase.SaveAssets();
                // 新网格是刚加入的子资产，强制重新导入才能立刻被资源库识别。
                AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        public static void BakeToAsset(VoxelPlatformRenderer renderer, string assetPath)
        {
            WriteBakedAsset(renderer, assetPath, null);
        }

        private static void BakeAndStripSourceHierarchy(VoxelPlatformRenderer renderer, string assetPath)
        {
            var successfulSources = new List<GameObject>();
            WriteBakedAsset(renderer, assetPath, successfulSources);
            StripCollectedSourceHierarchy(renderer, successfulSources);
        }

        private static void WriteBakedAsset(VoxelPlatformRenderer renderer, string assetPath,
            List<GameObject> successfulSources)
        {
            // 运行时改资产会与场景里的运行状态冲突，这里直接拒绝。
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("运行时不能覆盖平台烘焙资源。");
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            // 复用已有容器资产并替换其子资产，资产 GUID 和所有外部引用保持不变。
            Object container = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (!container)
            {
                container = new Mesh { name = "PlatformSurface" };
                AssetDatabase.CreateAsset(container, assetPath);
            }
            // 先记下旧子资产，等新网格写入后再删除，中间不会出现引用悬空。
            var previous = new List<Object>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (asset != container) previous.Add(asset);
            }
            Mesh[] meshes = VoxelPlatformBaking.Bake(renderer, successfulSources);
            // 网格必须挂在容器资产下才能持久化，单独建资产会产生大量碎文件。
            foreach (Mesh mesh in meshes)
            {
                AssetDatabase.AddObjectToAsset(mesh, container);
                EditorUtility.SetDirty(mesh);
            }
            EditorUtility.SetDirty(renderer);
            // 代码直接改子对象属性不会自动生成 Prefab 覆盖记录，逐个登记后保存才能保留。
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            Transform group = renderer.transform.Find("CombinedSurface");
            foreach (Transform child in group)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.GetComponent<MeshFilter>());
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.GetComponent<MeshRenderer>());
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(group.gameObject);
            Transform collision = renderer.transform.Find("CombinedCollision");
            if (collision)
            {
                foreach (Transform child in collision)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child.GetComponent<MeshCollider>());
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(collision.gameObject);
            }
            // 新网格已写入容器，这时才删除旧子资产。
            foreach (Object asset in previous) Object.DestroyImmediate(asset, true);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
        }

        public static void StripSourceHierarchy(VoxelPlatformRenderer renderer)
        {
            // 独立调用沿用采集阶段的完整条件，跳过的网格与材质继续保留原有组件。
            var successfulSources = new List<GameObject>();
            foreach (MeshFilter filter in renderer.GetComponentsInChildren<MeshFilter>(true))
                if (VoxelPlatformSourceSync.TryGetSourceRenderer(filter, out _))
                    successfulSources.Add(filter.gameObject);
            StripCollectedSourceHierarchy(renderer, successfulSources);
        }

        private static void StripCollectedSourceHierarchy(VoxelPlatformRenderer renderer,
            List<GameObject> successfulSources)
        {
            // 剥离源层级，场景里只保留合并表面；带排除标记的方块继续留作直接编辑。
            var collectedSources = new HashSet<GameObject>(successfulSources);
            var sourceRoots = new HashSet<GameObject>();
            foreach (GameObject source in successfulSources)
            {
                Transform parent = source.transform.parent;
                if (!parent || parent == renderer.transform)
                {
                    sourceRoots.Add(source);
                    continue;
                }

                // 源 Cube 的根是 Cube_ 容器，删掉容器才能把 Intact 和碎块一起清走。
                // 共用容器包含未采集几何或排除标记时只删成功源，保留其余对象与 Fragments。
                if ((parent.Find("Fragments") || parent.name.StartsWith("Cube_")) &&
                    CanStripSourceContainer(parent, collectedSources))
                    sourceRoots.Add(parent.gameObject);
                else
                    sourceRoots.Add(source);
            }

            foreach (GameObject sourceRoot in sourceRoots)
                Object.DestroyImmediate(sourceRoot);
            // 分组容器在子节点删空后一并移除，场景里不留空组。
            foreach (string sourceGroupName in new[] { "CenterDisk", "OuterDisk" })
            {
                Transform sourceGroup = renderer.transform.Find(sourceGroupName);
                if (sourceGroup && sourceGroup.childCount == 0)
                    Object.DestroyImmediate(sourceGroup.gameObject);
            }
            renderer.UseBakedSurface();
            EditorUtility.SetDirty(renderer);
        }

        private static bool CanStripSourceContainer(Transform container, HashSet<GameObject> collectedSources)
        {
            if (container.GetComponentInChildren<VoxelPlatformBakeExclusion>(true)) return false;
            Transform fragments = container.Find("Fragments");
            foreach (Renderer renderer in container.GetComponentsInChildren<Renderer>(true))
            {
                if (collectedSources.Contains(renderer.gameObject)) continue;
                // 碎块 Prefab 的显示组件随成功源一起移除，其他 Renderer 必须保留所属容器。
                if (fragments && renderer.transform.IsChildOf(fragments) && renderer.gameObject.name != "Intact") continue;
                return false;
            }

            foreach (MeshFilter filter in container.GetComponentsInChildren<MeshFilter>(true))
            {
                if (collectedSources.Contains(filter.gameObject)) continue;
                // 预切碎块随成功源一并移除，其他几何必须由成功名单覆盖。
                if (fragments && filter.transform.IsChildOf(fragments) && filter.name != "Intact") continue;
                return false;
            }
            return true;
        }

        // 场景里的平台没有 Prefab 资产路径，用场景名和全局对象 ID 拼出稳定的资产路径。
        private static string SceneAssetPath(VoxelPlatformRenderer renderer)
        {
            return OutputFolder + "/" + renderer.gameObject.scene.name + "_" +
                   GlobalObjectId.GetGlobalObjectIdSlow(renderer.gameObject) + ".asset";
        }

        // 解包后平台层级归场景所有，烘焙改动能直接写回场景。
        private static void UnpackPlatform(VoxelPlatformRenderer renderer)
        {
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(renderer.gameObject);
            if (!root) return;
            if (root != renderer.gameObject)
                throw new System.InvalidOperationException("请先将平台作为独立 Prefab 实例处理。");
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot,
                InteractionMode.AutomatedAction);
        }

        private static string GetAuthoringPrefabPath(string prefabPath)
        {
            string directory = Path.GetDirectoryName(prefabPath).Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(prefabPath);
            if (name.EndsWith(AuthoringSuffix))
                return prefabPath;
            return directory + "/" + name + AuthoringSuffix + ".prefab";
        }

        // 用路径哈希命名生成资产，同一 Prefab 始终对应同一文件，重新烘焙只替换内容。
        private static string GetPrefabAssetPath(string prefabPath)
        {
            string normalized = prefabPath.Replace('\\', '/');
            string hash = Hash128.Compute(normalized).ToString();
            return OutputFolder + "/" + Path.GetFileNameWithoutExtension(prefabPath) + "_" + hash + ".asset";
        }

        // AssetDatabase.CreateFolder 只建一层，父级要递归补齐。
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
