using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class RangeLootBehaviourTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();
    private Component stats;
    private ScriptableObject pickup;
    private Component inventory;
    private Collider playerCollider;
    private int changeCount;

    [SetUp]
    public void SetUp()
    {
        ScriptableObject config = ScriptableObject.CreateInstance(RuntimeType("SO.Player.PlayerStatsSO"));
        ScriptableObject health = ScriptableObject.CreateInstance(RuntimeType("SO.Common.VoidEventSO"));
        ScriptableObject changed = ScriptableObject.CreateInstance(RuntimeType("SO.Common.VoidEventSO"));
        objects.Add(config); objects.Add(health); objects.Add(changed);
        changed.GetType().GetEvent("VoidEvent").AddEventHandler(changed, (Action)OnStatsChanged);
        GameObject service = NewObject("RangeStats");
        stats = service.AddComponent(RuntimeType("Character.Stats.StatsManager"));
        SetField(stats, "statsConfig", config);
        SetField(stats, "healthChangedEvent", health);
        SetField(stats, "statsChangedEvent", changed);
        service.SetActive(true);
        GameObject player = NewObject("RangePlayer");
        player.tag = "Player";
        playerCollider = player.AddComponent<BoxCollider>();
        pickup = NewData("SO.Item.LootEventSO");
        var init = NewData("SO.Item.InventoryConfigSO");
        var slots = Array.CreateInstance(RuntimeType("Gameplay.Inventory.InventorySlotState"), 3);
        init.GetType().GetField("hotbarSlots", Members).SetValue(init, slots);
        GameObject manager = NewObject("Inventory");
        inventory = manager.AddComponent(RuntimeType("Gameplay.Inventory.InventoryManager"));
        SetField(inventory, "inventoryConfig", init);
        SetField(inventory, "inventoryChangedEvent", NewData("SO.Common.VoidEventSO"));
        SetField(inventory, "lootEvent", pickup);
        SetField(inventory, "feedbackEvent", NewData("SO.Effects.FeedbackEventSO"));
        var template = NewObject("Drop").AddComponent(RuntimeType("Gameplay.Inventory.Loot"));
        SetField(template, "lootEvent", pickup);
        SetField(inventory, "lootPrefab", template);
        manager.SetActive(true);
        changeCount = 0;
    }

    [TearDown]
    public void TearDown()
    {
        for (int index = objects.Count - 1; index >= 0; index--)
            if (objects[index]) UnityEngine.Object.DestroyImmediate(objects[index]);
        objects.Clear();
    }

    /// <summary>验证拾取只入栏，使用一次后空槽操作不会再次改变倍率。</summary>
    /// <param name="operation">零代表乘算，一代表加算。</param>
    /// <param name="value">属性配置的运算值。</param>
    /// <param name="expected">消耗一个道具后的预期倍率。</param>
    [TestCase(0, 1.1f, 1.1f)]
    [TestCase(0, 2f, 2f)]
    [TestCase(1, 0.1f, 1.1f)]
    [TestCase(1, 1f, 2f)]
    public void OnlyUseAppliesTheConfiguredOperationAndBroadcastsOnce(int operation, float value, float expected)
    {
        Component loot = CreateLoot(operation, value);
        Trigger(loot, "OnTriggerEnter");
        Trigger(loot, "OnTriggerStay");
        Trigger(loot, "OnTriggerExit");
        Trigger(loot, "OnTriggerEnter");
        Assert.That(Multiplier(), Is.EqualTo(1f));
        Assert.That(changeCount, Is.Zero);
        Use(0);
        Use(0);
        Assert.That(Multiplier(), Is.EqualTo(expected).Within(0.0001f));
        Assert.That(changeCount, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator SpawnLockExpiresForAPlayerWhoStaysInside()
    {
        Component loot = CreateLoot(0, 2f);
        loot.GetType().GetMethod("LockPickup").Invoke(loot, new object[] { 0.05f });
        Trigger(loot, "OnTriggerEnter");
        Trigger(loot, "OnTriggerExit");
        Trigger(loot, "OnTriggerEnter");
        Assert.That(Multiplier(), Is.EqualTo(1f));
        yield return new WaitForSeconds(0.08f);
        Trigger(loot, "OnTriggerStay");
        Assert.That(Multiplier(), Is.EqualTo(1f));
        Use(0);
        Assert.That(Multiplier(), Is.EqualTo(2f));
        Assert.That(changeCount, Is.EqualTo(1));
        yield return null;
        Assert.That(loot == null, Is.True);
    }

    [Test]
    public void RemoteNetworkIdentityCannotCollectTheLocalEffect()
    {
        Type identity = null;
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            identity = assembly.GetType("Mirror.NetworkIdentity");
            if (identity != null) break;
        }
        playerCollider.gameObject.AddComponent(identity);
        playerCollider.gameObject.SetActive(true);
        Component loot = CreateLoot(0, 2f);
        Trigger(loot, "OnTriggerEnter");
        Assert.That(Multiplier(), Is.EqualTo(1f));
        Assert.That(changeCount, Is.Zero);
        Assert.That(loot != null, Is.True);
    }

    private Component CreateLoot(int operation, float value)
    {
        GameObject root = NewObject("RangeLoot");
        root.transform.position = Vector3.one * 10000f;
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        root.AddComponent<SphereCollider>().isTrigger = true;
        Component loot = root.AddComponent(RuntimeType("Gameplay.Inventory.Loot"));
        var item = NewData("SO.Item.ItemSO");
        var attribute = Activator.CreateInstance(RuntimeType("SO.Item.ItemAttribute"));
        attribute.GetType().GetField("type").SetValue(attribute,
            Enum.Parse(RuntimeType("SO.Item.ItemAttributeType"), operation == 0 ? "RangeMultiply" : "RangeAdd"));
        attribute.GetType().GetField("value").SetValue(attribute, value);
        ((IList)item.GetType().GetField("attributes").GetValue(item)).Add(attribute);
        SetField(loot, "item", item);
        SetField(loot, "lootEvent", pickup);
        root.SetActive(true);
        return loot;
    }

    private void Trigger(Component loot, string callback)
    {
        loot.GetType().GetMethod(callback, Members).Invoke(loot, new object[] { playerCollider });
    }

    /// <summary>调用快捷键和槽位点击共用的使用入口。</summary>
    /// <param name="index">从零开始的目标槽位下标。</param>
    private void Use(int index) => inventory.GetType().GetMethod("UseSlot").Invoke(inventory, new object[] { index });

    /// <summary>创建独立测试资产并将其纳入统一清理列表。</summary>
    /// <param name="name">项目脚本命名空间下的相对类型名。</param>
    /// <returns>本测试独占的配置或事件实例。</returns>
    private ScriptableObject NewData(string name)
    {
        var data = ScriptableObject.CreateInstance(RuntimeType(name));
        objects.Add(data);
        return data;
    }

    /// <summary>验证粒子池可扩容、重复停止只归还一次，场景清理后可以复用。</summary>
    [Test]
    public void ParticlePoolReusesInstancesAfterSceneCleanup()
    {
        var config = NewData("SO.Effects.ParticleConfigSO");
        var entryType = RuntimeType("SO.Effects.ParticleConfigSO+Entry");
        var entry = Activator.CreateInstance(entryType);
        var effect = NewObject("Template").AddComponent<ParticleSystem>();
        var main = effect.main;
        main.loop = false;
        main.playOnAwake = false;
        entryType.GetField("prefab").SetValue(entry, effect);
        entryType.GetField("prewarm").SetValue(entry, 1);
        entryType.GetField("capacity").SetValue(entry, 2);
        var entries = Array.CreateInstance(entryType, 1);
        entries.SetValue(entry, 0);
        config.GetType().GetField("entries").SetValue(config, entries);
        var request = NewData("SO.Effects.ParticleEventSO");
        var root = NewObject("Particles");
        var service = root.AddComponent(RuntimeType("Effects.ParticlePlayerManager"));
        SetField(service, "config", config);
        SetField(service, "particleEvent", request);
        root.SetActive(true);
        Assert.AreEqual(1, root.GetComponentsInChildren<ParticleSystem>(true).Length);
        object[] args = { Enum.ToObject(RuntimeType("SO.Effects.ParticleType"), 0), Vector3.right };
        var play = request.GetType().GetMethod("Request");
        // 超过容量的请求不得创建第三个实例。
        for (int i = 0; i < 3; i++) play.Invoke(request, args);
        Assert.AreEqual(2, root.GetComponentsInChildren<ParticleSystem>().Length);
        var player = root.GetComponentInChildren(RuntimeType("Effects.ParticlePlayer"));
        player.GetType().GetMethod("Stop").Invoke(player, null);
        player.GetType().GetMethod("Stop").Invoke(player, null);
        Assert.AreEqual(1, root.GetComponentsInChildren<ParticleSystem>().Length);
        service.GetType().GetMethod("Clear", Members).Invoke(service, new object[] { root.scene });
        Assert.Zero(root.GetComponentsInChildren<ParticleSystem>().Length);
        play.Invoke(request, args);
        Assert.AreEqual(1, root.GetComponentsInChildren<ParticleSystem>().Length);
        Assert.AreEqual(2, root.GetComponentsInChildren<ParticleSystem>(true).Length);
    }

    /// <summary>验证三格装满后的余量、取消选择和切换投掷槽位的单次消耗。</summary>
    [Test]
    public void FullHotbarSelectionCancellationAndSingleConsumption()
    {
        var barrel = NewData("SO.Item.ThrowableItemSO");
        barrel.GetType().GetField("stackableSize").SetValue(barrel, 2);
        var type = inventory.GetType();
        Assert.AreEqual(1, type.GetMethod("AddItem").Invoke(inventory, new object[] { barrel, 7 }));
        Use(1);
        Assert.AreEqual(1, type.GetProperty("SelectedSlot").GetValue(inventory));
        Use(1);
        Assert.AreEqual(-1, type.GetProperty("SelectedSlot").GetValue(inventory));
        Use(0);
        Use(1);
        // 用重新入栏的剩余量验证取消和切换过程中没有额外消耗。
        type.GetMethod("ConsumeThrow").Invoke(inventory, null);
        Assert.AreEqual(-1, type.GetProperty("SelectedSlot").GetValue(inventory));
        Assert.AreEqual(1, type.GetMethod("AddItem").Invoke(inventory, new object[] { barrel, 2 }));
    }

    private float Multiplier()
    {
        object view = stats.GetType().GetProperty("Stats").GetValue(stats);
        return (float)view.GetType().GetProperty("AttackRangeMultiplier").GetValue(view);
    }

    private void OnStatsChanged() => changeCount++;

    private GameObject NewObject(string name)
    {
        var result = new GameObject(name);
        result.SetActive(false);
        objects.Add(result);
        return result;
    }

    private static Type RuntimeType(string name) => Type.GetType("Core.Scripts." + name + ", Assembly-CSharp", true);

    private static void SetField(Component target, string name, object value)
    {
        target.GetType().GetField(name, Members).SetValue(target, value);
    }
}
