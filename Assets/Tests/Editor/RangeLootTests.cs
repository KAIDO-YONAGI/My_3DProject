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
            Component loot = prefab.GetComponent(RuntimeType("Inventory.AttackRangeLoot"));
            var fields = new SerializedObject(loot);
            Assert.That(fields.FindProperty("operation").enumValueIndex, Is.EqualTo(operation), name);
            Assert.That(fields.FindProperty("value").floatValue,
                Is.EqualTo(operation == 0 ? 1f + step * 0.1f : step * 0.1f).Within(0.0001f), name);
            Assert.That(prefab.GetComponent<Rigidbody>().isKinematic, Is.True, name);
            Assert.That(prefab.GetComponent<Collider>().isTrigger, Is.True, name);
            Renderer renderer = prefab.GetComponentInChildren<Renderer>();
            Assert.That(renderer.bounds.size.y, Is.EqualTo(0.65f).Within(0.005f), name);
            Assert.That(renderer.bounds.size.z, Is.InRange(0.08f, 0.22f), name);
            Assert.That(renderer.sharedMaterial.shader.isSupported, Is.True, name);
        }
    }

    [Test]
    public void BarrelAndInventoryLootKeepTheSharedBaseAndExistingItemReferences()
    {
        Type baseType = RuntimeType("Inventory.LootBase");
        Assert.That(baseType.IsAssignableFrom(RuntimeType("Inventory.Loot")), Is.True);
        Assert.That(baseType.IsAssignableFrom(RuntimeType("Inventory.AttackRangeLoot")), Is.True);
        GameObject barrel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Core/Prefabs/GamePlay/Inventory/BarrelLoot.prefab");
        Component loot = barrel.GetComponent(RuntimeType("Inventory.Loot"));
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
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Core/Prefabs/System/NetworkPlayer.prefab");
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
        ScriptableObject config = ScriptableObject.CreateInstance(RuntimeType("SO.PlayerStatsSO"));
        ScriptableObject health = ScriptableObject.CreateInstance(RuntimeType("SO.VoidEventSO"));
        ScriptableObject changed = ScriptableObject.CreateInstance(RuntimeType("SO.VoidEventSO"));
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
        Component loot = root.AddComponent(RuntimeType("Inventory.AttackRangeLoot"));
        SetField(loot, "value", 1.5f);
        GameObject other = NewObject("PickupVisitor");
        Collider collider = other.AddComponent<BoxCollider>();
        MethodInfo enter = loot.GetType().BaseType.GetMethod("OnTriggerEnter", Members);
        enter.Invoke(loot, new object[] { collider });
        Assert.That(Multiplier(stats), Is.EqualTo(1f));
        other.tag = "Player";
        loot.GetType().GetMethod("LockPickup").Invoke(loot, new object[] { 10f });
        loot.GetType().BaseType.GetMethod("OnTriggerExit", Members).Invoke(loot, new object[] { collider });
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
