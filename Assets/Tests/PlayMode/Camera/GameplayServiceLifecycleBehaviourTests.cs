using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class GameplayServiceLifecycleBehaviourTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();
    private readonly List<Component> attacks = new List<Component>();
    private ScriptableObject gameStart;
    private ScriptableObject retry;
    // 断言回调要访问的待销毁实例。
    private Component lifecycleAttack;

    [SetUp]
    public void SetUp()
    {
        gameStart = CreateEvent("SO.Common.VoidEventSO");
        retry = CreateEvent("SO.Common.VoidEventSO");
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
    public void DisablingOneAttackDisposesOnlyItsOwnInputResources()
    {
        Component first = CreateAttack("FirstAttack");
        Component second = CreateAttack("SecondAttack");
        object firstInput = Field(first, "input");
        object secondInput = Field(second, "input");
        Assert.That(firstInput, Is.Not.SameAs(secondInput));
        Assert.That(Field(firstInput, "controls"), Is.Null);
        Assert.That(Field(secondInput, "controls"), Is.Null);
        Invoke(firstInput, "HasMoveInput");
        Invoke(secondInput, "HasMoveInput");
        object secondControls = Field(secondInput, "controls");
        Assert.That(secondControls, Is.Not.Null);

        Invoke(first, "OnDisable");

        Assert.That(Field(firstInput, "controls"), Is.Null);
        Assert.That(Field(secondInput, "controls"), Is.SameAs(secondControls));
        Invoke(first, "OnEnable");
        Invoke(firstInput, "HasMoveInput");
        Assert.That(Field(firstInput, "controls"), Is.Not.Null);
        Assert.That(Field(secondInput, "controls"), Is.SameAs(secondControls));
    }

    [Test]
    public void DestroyingOneAttackReleasesOnlyItsOwnInputAndSubscriptions()
    {
        Component first = CreateAttack("FirstAttack");
        Component second = CreateAttack("SecondAttack");
        object firstInput = Field(first, "input");
        object secondInput = Field(second, "input");
        Assert.That(firstInput, Is.Not.SameAs(secondInput));
        Invoke(firstInput, "HasMoveInput");
        Invoke(secondInput, "HasMoveInput");
        object secondControls = Field(secondInput, "controls");
        Assert.That(Field(firstInput, "controls"), Is.Not.Null);
        Assert.That(secondControls, Is.Not.Null);
        Raise(gameStart);
        Assert.That(Rejected(first), Is.False);
        Assert.That(Rejected(second), Is.False);

        // 隔离对象保持停用，按正常顺序显式触发退出回调。
        lifecycleAttack = first;
        Assert.DoesNotThrow(DisableLifecycleAttack);
        Assert.DoesNotThrow(DestroyLifecycleAttack);
        Assert.That(Field(firstInput, "controls"), Is.Null);
        Assert.That(Field(secondInput, "controls"), Is.SameAs(secondControls));
        Raise(retry);
        Assert.That(Rejected(first), Is.False, "销毁回调解除实例的重试事件订阅。");
        Assert.That(Rejected(second), Is.True);
        Raise(gameStart);
        Assert.That(Rejected(second), Is.False, "另一个实例的开局事件订阅保持有效。");
        UnityEngine.Object.DestroyImmediate(first.gameObject);
    }

    private Component CreateAttack(string name)
    {
        GameObject owner = CreateObject(name);
        Component attack = owner.AddComponent(RuntimeType("Core.Scripts.Gameplay.Interactions.Attack"));
        SetField(attack, "aimSource", owner.transform);
        SetField(attack, "playerRoot", owner.transform);
        SetField(attack, "gameStartEventSO", gameStart);
        SetField(attack, "retryEventSO", retry);
        SetField(attack, "destructionEventSO", CreateEvent("SO.Platform.DestructionEventSO"));
        Invoke(attack, "Awake");
        Invoke(attack, "OnEnable");
        attacks.Add(attack);
        return attack;
    }

    private void DisableLifecycleAttack()
    {
        Invoke(lifecycleAttack, "OnDisable");
    }

    private void DestroyLifecycleAttack()
    {
        Invoke(lifecycleAttack, "OnDestroy");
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
        var asset = ScriptableObject.CreateInstance(RuntimeType("Core.Scripts." + name));
        objects.Add(asset);
        return asset;
    }

    private static bool Rejected(Component attack) => (bool)Field(attack, "attackRejected");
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
