using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class GameplayServiceLifecycleTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();
    private readonly List<Component> attacks = new List<Component>();
    private ScriptableObject gameStart;
    private ScriptableObject retry;

    [SetUp]
    public void SetUp()
    {
        gameStart = CreateEvent("VoidEventSO");
        retry = CreateEvent("VoidEventSO");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Component attack in attacks)
        {
            if (!attack) continue;
            Invoke(attack, "OnDisable");
            Invoke(attack, "OnDestroy");
        }
        attacks.Clear();
        for (int index = objects.Count - 1; index >= 0; index--)
            if (objects[index]) UnityEngine.Object.DestroyImmediate(objects[index]);
        objects.Clear();
    }

    [Test]
    public void DisabledAttackMissesEventsAndRetainsItsOwnRejectionState()
    {
        Component first = CreateAttack("FirstAttack");
        Component second = CreateAttack("SecondAttack");
        Assert.That(Rejected(first), Is.True);
        Assert.That(Rejected(second), Is.True);

        Invoke(first, "OnDisable");
        Raise(gameStart);
        Assert.That(Rejected(first), Is.True);
        Assert.That(Rejected(second), Is.False);
        Invoke(first, "OnEnable");
        Assert.That(Rejected(first), Is.True, "重新启用不补发停用期间的开局事件。");

        Raise(gameStart);
        Assert.That(Rejected(first), Is.False);
        Invoke(first, "OnDisable");
        Raise(retry);
        Assert.That(Rejected(first), Is.False);
        Assert.That(Rejected(second), Is.True);
        Invoke(first, "OnEnable");
        Assert.That(Rejected(first), Is.False, "同实例启停保留原拒绝状态。");
    }

    [Test]
    public void CreatingAttackAndUnstartedCameraDoesNotAllocateInputActions()
    {
        Component attack = CreateAttack("LazyAttack");
        object attackInput = Field(Field(attack, "context"), "input");
        GameObject cameraObject = CreateObject("UnstartedCamera");
        Component camera = cameraObject.AddComponent(RuntimeType("Core.Scripts.Camera.ThirdPersonCamera"));
        Invoke(camera, "OnEnable");
        object cameraContext = Field(camera, "context");
        object cameraInput = Field(cameraContext, "input");

        Assert.That(Field(attackInput, "controls"), Is.Null);
        Assert.That(Field(cameraInput, "controls"), Is.Null);
        Assert.That(Field(cameraContext, "started"), Is.False);
        Assert.That(Field(cameraContext, "initialized"), Is.False);
        Invoke(attack, "Update");
        Assert.That(Field(attackInput, "controls"), Is.Null, "拒绝状态在读取输入前终止攻击流程。");
        Invoke(camera, "OnDisable");
        Invoke(camera, "OnDestroy");
    }

    private Component CreateAttack(string name)
    {
        GameObject owner = CreateObject(name);
        Component attack = owner.AddComponent(RuntimeType("Core.Scripts.Character.Interactions.Attack"));
        SetField(attack, "aimSource", owner.transform);
        SetField(attack, "playerRoot", owner.transform);
        SetField(attack, "gameStartEventSO", gameStart);
        SetField(attack, "retryEventSO", retry);
        SetField(attack, "destructionEventSO", CreateEvent("DestructionEventSO"));
        Invoke(attack, "Awake");
        Invoke(attack, "OnEnable");
        attacks.Add(attack);
        return attack;
    }

    private GameObject CreateObject(string name)
    {
        var owner = new GameObject(name);
        owner.SetActive(false);
        objects.Add(owner);
        return owner;
    }

    private ScriptableObject CreateEvent(string name)
    {
        var asset = ScriptableObject.CreateInstance(RuntimeType("Core.Scripts.SO." + name));
        objects.Add(asset);
        return asset;
    }

    private static bool Rejected(Component attack) => (bool)Field(Field(attack, "context"), "attackRejected");
    private static void Raise(ScriptableObject asset) => Invoke(asset, "OnEventRaised");
    private static object Field(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Members);
        Assert.That(field, Is.Not.Null, "找不到运行状态字段 " + name);
        return field.GetValue(target);
    }
    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, Members).SetValue(target, value);
    private static object Invoke(object target, string name, params object[] arguments) =>
        target.GetType().GetMethod(name, Members).Invoke(target, arguments);
    private static Type RuntimeType(string name)
    {
        Type type = Type.GetType(name + ", Assembly-CSharp");
        Assert.That(type, Is.Not.Null, "找不到运行类型 " + name);
        return type;
    }
}
