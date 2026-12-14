using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class RangeLootTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();

    private static Type RuntimeType(string name) => Type.GetType("Core.Scripts." + name + ", Assembly-CSharp", true);

    [TearDown]
    public void TearDown()
    {
        for (int index = objects.Count - 1; index >= 0; index--)
            if (objects[index]) UnityEngine.Object.DestroyImmediate(objects[index]);
        objects.Clear();
    }

    [Test]
    public void MultiplyAndAddUseTheCurrentMultiplierAndKeepTheTemplateIndependent()
    {
        object template = Activator.CreateInstance(RuntimeType("Character.Stats.PlayerStatsData"));
        object model = Activator.CreateInstance(RuntimeType("Character.Stats.PlayerStatsModel"), template);
        model.GetType().GetMethod("MultiplyAttackRange").Invoke(model, new object[] { 1.5f });
        model.GetType().GetMethod("AddAttackRange").Invoke(model, new object[] { 0.3f });
        model.GetType().GetMethod("MultiplyAttackRange").Invoke(model, new object[] { 2f });
        Assert.That((float)model.GetType().GetProperty("AttackRangeMultiplier").GetValue(model), Is.EqualTo(3.6f).Within(0.0001f));
        Assert.That((float)template.GetType().GetField("attackRangeMultiplier").GetValue(template), Is.EqualTo(1f));
    }

    [Test]
    public void EveryTextPrefabContainsItsMatchingOperationValueModelAndTrigger()
    {
        string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Core/Prefabs/GamePlay/Inventory/AttackRange" });
        Assert.That(paths.Length, Is.EqualTo(20));
        for (int operation = 0; operation < 2; operation++)
        for (int step = 1; step <= 10; step++)
        {
            string name = "Range" + (operation == 0 ? "Multiply_" : "Add_") + step.ToString("00");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Core/Prefabs/GamePlay/Inventory/AttackRange/" + name + ".prefab");
            Component loot = prefab.GetComponent(RuntimeType("Gameplay.Inventory.Loot"));
            var item = new SerializedObject(loot).FindProperty("item").objectReferenceValue;
            Assert.That(item.name, Is.EqualTo(name));
            var fields = new SerializedObject(item);
            Assert.That(fields.FindProperty("icon").objectReferenceValue, Is.Not.Null);
            var entry = fields.FindProperty("attributes").GetArrayElementAtIndex(0);
            var type = entry.FindPropertyRelative("type");
            Assert.That(type.enumNames[type.enumValueIndex], Is.EqualTo(operation == 0 ? "RangeMultiply" : "RangeAdd"));
            Assert.That(entry.FindPropertyRelative("value").floatValue,
                Is.EqualTo(operation == 0 ? 1f + step * 0.1f : step * 0.1f).Within(0.0001f), name);
            Assert.That(prefab.GetComponent<Rigidbody>().isKinematic, Is.True, name);
            Assert.That(prefab.GetComponent<Collider>().isTrigger, Is.True, name);
            Renderer renderer = prefab.GetComponentInChildren<Renderer>();
            Assert.That(renderer.bounds.size.y, Is.EqualTo(0.65f).Within(0.005f), name);
            Assert.That(renderer.bounds.size.z, Is.InRange(0.08f, 0.22f), name);
            Assert.That(renderer.sharedMaterial.shader.isSupported, Is.True, name);
        }
    }

    /// <summary>验证详情只显示有效属性并保留配置顺序，且面板在画布边缘仍完整可见。</summary>
    [Test]
    public void DetailsRespectAttributeOrderAndCanvasEdges()
    {
        var item = ScriptableObject.CreateInstance(RuntimeType("SO.Item.ItemSO"));
        objects.Add(item);
        var data = new SerializedObject(item);
        data.FindProperty("itemName").stringValue = "范围测试";
        var entries = data.FindProperty("attributes");
        entries.arraySize = 4;
        var types = new[] { "Speed", "RangeMultiply", "Damage", "Health" };
        var values = new[] { 3f, 1f, 0f, 2f };
        for (int i = 0; i < types.Length; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i);
            var type = entry.FindPropertyRelative("type");
            type.enumValueIndex = Array.IndexOf(type.enumNames, types[i]);
            entry.FindPropertyRelative("value").floatValue = values[i];
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        var tooltipType = RuntimeType("Gameplay.Inventory.ItemTooltip");
        var text = (string)tooltipType.GetMethod("Describe").Invoke(null, new object[] { item });
        StringAssert.DoesNotContain("范围倍率", text);
        StringAssert.DoesNotContain("攻击伤害", text);
        StringAssert.Contains("移动速度", text);
        Assert.Less(text.IndexOf("移动速度", StringComparison.Ordinal), text.IndexOf("生命值", StringComparison.Ordinal));
        var canvas = new GameObject("Canvas", typeof(RectTransform)).GetComponent<RectTransform>();
        objects.Add(canvas.gameObject);
        canvas.sizeDelta = new Vector2(640, 360);
        var slot = new GameObject("Slot", typeof(RectTransform)).GetComponent<RectTransform>();
        slot.SetParent(canvas, false);
        // 显式指定参数数组，避免 Unity 对象隐式转成布尔值后匹配无参构造重载。
        var tooltip = Activator.CreateInstance(tooltipType, new object[] { canvas });
        var panel = (RectTransform)canvas.Find("ItemDetails");
        // 同时覆盖左上和右下角，验证局部坐标换算及宽高限制。
        foreach (var edge in new[] { canvas.rect.min, canvas.rect.max })
        {
            slot.localPosition = edge;
            tooltipType.GetMethod("Show").Invoke(tooltip, new object[] { slot, item });
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            foreach (var p in corners) Assert.IsTrue(canvas.rect.Contains(canvas.InverseTransformPoint(p)));
        }
    }

    /// <summary>验证不同俯仰角共用固定初速，四十五度同高射程符合配置。</summary>
    /// <param name="pitch">镜头向上为正的俯仰角，单位为度。</param>
    [TestCase(0f)]
    [TestCase(45f)]
    [TestCase(75f)]
    [TestCase(-30f)]
    public void ThrowVelocityUsesConfiguredRange(float pitch)
    {
        var item = ScriptableObject.CreateInstance(RuntimeType("SO.Item.ThrowableItemSO"));
        objects.Add(item);
        item.GetType().GetField("maxRange").SetValue(item, 32f);
        item.GetType().GetField("gravity").SetValue(item, 8f);
        var forward = Quaternion.AngleAxis(-pitch, Vector3.right) * Vector3.forward;
        var velocity = (Vector3)item.GetType().GetMethod("Velocity").Invoke(item, new object[] { forward });
        Assert.That(Vector3.Distance(velocity, forward * 16), Is.LessThan(0.0001f));
        if (pitch != 45f) return;
        // 从竖直分量求回到出手高度的时刻，再用实际轨迹函数核对水平位移。
        var launch = Activator.CreateInstance(RuntimeType("SO.Platform.ProjectileLaunchPack"));
        launch.GetType().GetField("Velocity").SetValue(launch, velocity);
        launch.GetType().GetField("Gravity").SetValue(launch, 8f);
        var point = (Vector3)launch.GetType().GetMethod("Position").Invoke(launch, new object[] { velocity.y / 4f });
        Assert.That(Vector3.Distance(point, Vector3.forward * 32), Is.LessThan(0.0001f));
    }

    [Test]
    public void BarrelAndInventoryLootKeepTheSharedBaseAndExistingItemReferences()
    {
        Type baseType = RuntimeType("Gameplay.Inventory.Loot");
        Assert.That(baseType.IsAssignableFrom(RuntimeType("Gameplay.Inventory.ThrowableLoot")), Is.True);
        GameObject barrel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Core/Prefabs/GamePlay/Inventory/BarrelLoot.prefab");
        Component loot = barrel.GetComponent(RuntimeType("Gameplay.Inventory.ThrowableLoot"));
        Assert.That(loot.GetType().GetField("item").GetValue(loot), Is.Not.Null);
        Assert.That(loot.GetType().GetField("lootEvent").GetValue(loot), Is.Not.Null);
    }

    [TestCase(5f, 0f, 0.5f, 0.5f, 10f, true)]
    [TestCase(0f, 5f, 0.5f, 0.5f, 10f, false)]
    [TestCase(0f, 0f, 0.5f, 0.5f, 10f, false)]
    [TestCase(5f, 0f, 0.5f, 0.5f, -10f, false)]
    [TestCase(5f, 0f, 1.5f, 0.5f, 10f, false)]
    public void FootArrowVisibilityFollowsHeightAndViewport(float enemyY, float localY, float x, float y,
        float depth, bool expected)
    {
        Type tracker = RuntimeType("Networking.CharacterPresentation.EnemyFootTracker");
        bool visible = (bool)tracker.GetMethod("ShouldShow").Invoke(null,
            new object[] { enemyY, localY, 0.3f, new Vector3(x, y, depth) });
        Assert.That(visible, Is.EqualTo(expected));
    }

    [Test]
    public void GameplayModuleWiresTheArrowTipToTheFootOrigin()
    {
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Core/Prefabs/Characters/NetworkPlayer.prefab");
        foreach (MonoBehaviour component in player.GetComponents<MonoBehaviour>())
            if (component.GetType().Name == "NetworkIdentity")
                Assert.That(new SerializedObject(component).FindProperty("_assetId").longValue, Is.GreaterThan(0));

        Type trackerType = RuntimeType("Networking.CharacterPresentation.EnemyFootTracker");
        Assert.That(player.GetComponent(trackerType), Is.Null, "脚底示踪组件挂在玩法模块上，不占用网络根。");
        Assert.That(player.transform.Find("NetworkGamePlayModule"), Is.Not.Null);

        GameObject module = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Core/Prefabs/Characters/NetworkGamePlayModule.prefab");
        Component tracker = module.GetComponent(trackerType);
        Assert.That(tracker, Is.Not.Null);
        var fields = new SerializedObject(tracker);
        Transform visual = (Transform)fields.FindProperty("arrowVisual").objectReferenceValue;
        Renderer renderer = (Renderer)fields.FindProperty("arrowRenderer").objectReferenceValue;
        Assert.That(visual, Is.Not.Null);
        Assert.That(renderer, Is.Not.Null);
        Assert.That(renderer.enabled, Is.False);
        Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("My_3DProject/EnemyTrackingArrow"));
        Bounds bounds = renderer.bounds;
        Assert.That(bounds.max.y - visual.position.y, Is.EqualTo(0f).Within(0.02f));
        Assert.That(bounds.min.y - visual.position.y, Is.LessThan(-0.9f));
    }

    [Test]
    public void PickupIgnoresObjectsWithoutPlayerIdentityAndKeepsTheSpawnLockOnExit()
    {
        ScriptableObject config = ScriptableObject.CreateInstance(RuntimeType("SO.Player.PlayerStatsSO"));
        ScriptableObject health = ScriptableObject.CreateInstance(RuntimeType("SO.Common.VoidEventSO"));
        ScriptableObject changed = ScriptableObject.CreateInstance(RuntimeType("SO.Common.VoidEventSO"));
        objects.Add(config); objects.Add(health); objects.Add(changed);
        GameObject service = NewObject("RangeStats");
        Component stats = service.AddComponent(RuntimeType("Character.Stats.StatsManager"));
        SetField(stats, "statsConfig", config);
        SetField(stats, "healthChangedEvent", health);
        SetField(stats, "statsChangedEvent", changed);
        stats.GetType().GetMethod("Awake", Members).Invoke(stats, null);
        GameObject root = NewObject("RangePickup");
        root.AddComponent<Rigidbody>().isKinematic = true;
        root.AddComponent<SphereCollider>().isTrigger = true;
        Component loot = root.AddComponent(RuntimeType("Gameplay.Inventory.Loot"));
        SetField(loot, "item", AssetDatabase.LoadMainAssetAtPath("Assets/Core/SO/Inventory/AttackRange/RangeMultiply_05.asset"));
        GameObject other = NewObject("PickupVisitor");
        Collider collider = other.AddComponent<BoxCollider>();
        MethodInfo enter = loot.GetType().GetMethod("OnTriggerEnter", Members);
        enter.Invoke(loot, new object[] { collider });
        Assert.That(Multiplier(stats), Is.EqualTo(1f));
        other.tag = "Player";
        loot.GetType().GetMethod("LockPickup").Invoke(loot, new object[] { 10f });
        loot.GetType().GetMethod("OnTriggerExit", Members).Invoke(loot, new object[] { collider });
        enter.Invoke(loot, new object[] { collider });
        Assert.That(Multiplier(stats), Is.EqualTo(1f));
    }

    private GameObject NewObject(string name)
    {
        var result = new GameObject(name);
        result.SetActive(false);
        objects.Add(result);
        return result;
    }

    private static float Multiplier(Component stats)
    {
        object view = stats.GetType().GetProperty("Stats").GetValue(stats);
        return (float)view.GetType().GetProperty("AttackRangeMultiplier").GetValue(view);
    }

    private static void SetField(Component target, string name, object value)
    {
        Type type = target.GetType();
        FieldInfo field = null;
        while (type != null && field == null)
        {
            field = type.GetField(name, Members);
            type = type.BaseType;
        }
        field.SetValue(target, value);
    }
}
