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
    private Collider playerCollider;
    private int changeCount;

    [SetUp]
    public void SetUp()
    {
        ScriptableObject config = ScriptableObject.CreateInstance(RuntimeType("SO.PlayerStatsSO"));
        ScriptableObject health = ScriptableObject.CreateInstance(RuntimeType("SO.VoidEventSO"));
        ScriptableObject changed = ScriptableObject.CreateInstance(RuntimeType("SO.VoidEventSO"));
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
        changeCount = 0;
    }

    [TearDown]
    public void TearDown()
    {
        for (int index = objects.Count - 1; index >= 0; index--)
            if (objects[index]) UnityEngine.Object.DestroyImmediate(objects[index]);
        objects.Clear();
    }

    [TestCase(0, 1.1f, 1.1f)]
    [TestCase(0, 2f, 2f)]
    [TestCase(1, 0.1f, 1.1f)]
    [TestCase(1, 1f, 2f)]
    public void PickupAppliesTheConfiguredOperationAndBroadcastsOnce(int operation, float value, float expected)
    {
        Component loot = CreateLoot(operation, value);
        Trigger(loot, "OnTriggerEnter");
        Trigger(loot, "OnTriggerStay");
        Trigger(loot, "OnTriggerExit");
        Trigger(loot, "OnTriggerEnter");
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
        Component loot = root.AddComponent(RuntimeType("Inventory.AttackRangeLoot"));
        SetField(loot, "operation", Enum.ToObject(RuntimeType("Inventory.AttackRangeOperation"), operation));
        SetField(loot, "value", value);
        root.SetActive(true);
        return loot;
    }

    private void Trigger(Component loot, string callback)
    {
        loot.GetType().BaseType.GetMethod(callback, Members).Invoke(loot, new object[] { playerCollider });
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
