using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class CharacterAudioEmitterTests
{
    private const string EmitterTypeName =
        "Core.Scripts.Character.Presentation.CharacterAudioEmitter, Assembly-CSharp";

    private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.NonPublic;

    [Test]
    public void LocalGameplayModuleCarriesTheCharacterAudioEmitter()
    {
        GameObject module = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab");
        Assert.That(module, Is.Not.Null);

        Type emitterType = Type.GetType(EmitterTypeName, true);
        Component emitter = module.GetComponent(emitterType);
        Assert.That(emitter, Is.Not.Null);

        var fields = new SerializedObject(emitter);
        Assert.That(fields.FindProperty("audioRequestEvent").objectReferenceValue, Is.Not.Null);
        Assert.That(fields.FindProperty("playerDamagedEvent").objectReferenceValue, Is.Not.Null);
        Assert.That(fields.FindProperty("runStepInterval").floatValue, Is.GreaterThan(0f));
        Assert.That(fields.FindProperty("sprintStepInterval").floatValue, Is.GreaterThan(0f));

        GameObject networkModule = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Core/Prefabs/Characters/NetworkGamePlayModule.prefab");
        Assert.That(networkModule.GetComponent(emitterType), Is.Null,
            "远端玩家的玩法模块不装配本地角色音效。");
    }

    [Test]
    public void JumpEdgeRequiresAGroundedPreviousState()
    {
        Type emitterType = Type.GetType(EmitterTypeName, true);
        MethodInfo isJumpStart = emitterType.GetMethod("IsJumpStart", StaticMembers);
        Assert.That(isJumpStart, Is.Not.Null);

        Type stateType = Type.GetType(
            "Core.Scripts.Character.Movement.States.CharacterMovementStateId, Assembly-CSharp", true);
        AssertJump(isJumpStart, stateType, "Idle", "Rising", true);
        AssertJump(isJumpStart, stateType, "Run", "Rising", true);
        AssertJump(isJumpStart, stateType, "Sprint", "Rising", true);
        AssertJump(isJumpStart, stateType, "Falling", "Rising", false);
        AssertJump(isJumpStart, stateType, "Rising", "Rising", false);
        AssertJump(isJumpStart, stateType, "Rising", "Falling", false);
        AssertJump(isJumpStart, stateType, "Run", "Falling", false);
    }

    private static void AssertJump(MethodInfo method, Type stateType, string previous, string current,
        bool expected)
    {
        object[] arguments = { Enum.Parse(stateType, previous), Enum.Parse(stateType, current) };
        Assert.That((bool)method.Invoke(null, arguments), Is.EqualTo(expected), previous + " -> " + current);
    }
}
