using System.IO;
using Core.Scripts.Gameplay.Inventory;
using Core.Scripts.SO.Item;
using UnityEditor;
using UnityEngine;

/// <summary>根据立体字模型清单生成范围道具配置和图标，并绑定已有拾取预制体。</summary>
public static class RangeLootAssetBuilder
{
    /// <summary>模型清单中的一条记录，包含资源名、显示文字和运算数值。</summary>
    [System.Serializable]
    private class Model
    {
        public string name = "";
        public string label = "";
        public string operation = "";
        public float value = 0;
    }

    /// <summary>为模型数组提供 JsonUtility 所需的对象根节点。</summary>
    [System.Serializable]
    private class Manifest
    {
        public Model[] models = null;
    }

    /// <summary>按清单重建范围属性、图标和拾取事件引用，保留模型与浮动组件。</summary>
    [MenuItem("Tools/Inventory/Build Range Loot")]
    public static void Build()
    {
        string json = File.ReadAllText("Tools/RangeLoot/models.json");
        var manifest = JsonUtility.FromJson<Manifest>("{\"models\":" + json + "}");
        var pickup = AssetDatabase.LoadAssetAtPath<LootEventSO>("Assets/Core/SO/Events/LootEvent.asset");
        const string folder = "Assets/Core/SO/Inventory/AttackRange";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Core/SO/Inventory", "AttackRange");
        foreach (Model model in manifest.models)
        {
            if (model.operation != "Multiply" && model.operation != "Add") continue;
            string path = $"Assets/Core/Prefabs/GamePlay/Inventory/AttackRange/{model.name}.prefab";
            using var scope = new PrefabUtility.EditPrefabContentsScope(path);
            GameObject root = scope.prefabContentsRoot;
            var loot = root.GetComponent<Loot>();
            var type = model.operation == "Multiply" ? ItemAttributeType.RangeMultiply : ItemAttributeType.RangeAdd;
            string data = $"{folder}/{model.name}.asset";
            // 原地更新已有配置，保持场景与快捷栏通过 GUID 建立的引用。
            var item = AssetDatabase.LoadAssetAtPath<ItemSO>(data);
            if (!item)
            {
                item = ScriptableObject.CreateInstance<ItemSO>();
                item.stackableSize = 5;
                AssetDatabase.CreateAsset(item, data);
            }
            item.itemName = "范围倍率 " + model.label;
            item.itemDescription = "扩大攻击和油桶爆炸的水平破坏范围。";
            item.attributes.Clear();
            item.attributes.Add(new ItemAttribute { type = type, value = model.value });
            item.icon = RenderIcon(root, $"{folder}/{model.name}.png");
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssetIfDirty(item);
            loot.item = item;
            loot.lootEvent = pickup;
            loot.quantity = 1;
        }
    }

    /// <summary>按模型包围盒正交取景，将透明渲染结果导入为单张图标。</summary>
    /// <param name="root">包含立体字网格和材质的预制体根节点。</param>
    /// <param name="path">项目内目标 PNG 的资源路径。</param>
    /// <returns>重新导入后可绑定到道具的精灵资源。</returns>
    private static Sprite RenderIcon(GameObject root, string path)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var mesh = root.GetComponentInChildren<MeshFilter>();
            var renderer = mesh.GetComponent<MeshRenderer>();
            preview.BeginPreview(new Rect(0, 0, 256, 128), GUIStyle.none);
            var camera = preview.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.orthographic = true;
            // 图标宽高比为二比一，取两个轴所需高度的较大值并保留边距。
            camera.orthographicSize = Mathf.Max(renderer.bounds.extents.y, renderer.bounds.extents.x / 2) * 1.08f;
            camera.transform.SetPositionAndRotation(renderer.bounds.center + Vector3.back * 3,
                Quaternion.identity);
            preview.lights[0].intensity = 1.25f;
            preview.lights[0].transform.rotation = Quaternion.Euler(25, -20, 0);
            preview.ambientColor = Color.gray;
            preview.DrawMesh(mesh.sharedMesh, mesh.transform.localToWorldMatrix, renderer.sharedMaterial, 0);
            preview.Render(true);
            Texture picture = preview.EndPreview();
            var previous = RenderTexture.active;
            var pixels = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = (RenderTexture)picture;
                pixels.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                // 编辑器共用当前渲染目标，即使写盘失败也要恢复现场并释放临时纹理。
                RenderTexture.active = previous;
                Object.DestroyImmediate(pixels);
            }
        }
        finally
        {
            preview.Cleanup();
        }
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
