using System;
using System.Reflection;
using NUnit.Framework;

public class AudioEventRoutingTests
{
    private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    [Test]
    public void LocalOnlyAudioStaysOnTheTriggeringClient()
    {
        Type manager = RuntimeType("Core.Scripts.Audio.AudioPlayerManager");
        MethodInfo isLocalOnly = manager.GetMethod("IsLocalOnlyAudio", StaticMembers);
        Assert.That(isLocalOnly, Is.Not.Null);

        Type audioType = RuntimeType("Core.Scripts.Audio.AudioType");
        Assert.That(IsLocalOnly(isLocalOnly, audioType, "RockBroken"), Is.True);
        Assert.That(IsLocalOnly(isLocalOnly, audioType, "BarrelExplosion"), Is.True);
        Assert.That(IsLocalOnly(isLocalOnly, audioType, "PickUp"), Is.True);
        Assert.That(IsLocalOnly(isLocalOnly, audioType, "Jump"), Is.False);
        Assert.That(IsLocalOnly(isLocalOnly, audioType, "Run"), Is.False);
        Assert.That(IsLocalOnly(isLocalOnly, audioType, "Hurt"), Is.False);
    }

    [Test]
    public void AttackTypesMapToTheirFeedbackAudio()
    {
        Type trigger = RuntimeType("Core.Scripts.Audio.AudioTriggerManager");
        MethodInfo resolve = trigger.GetMethod("TryResolveAudioType", StaticMembers);
        Assert.That(resolve, Is.Not.Null);

        Type attackType = RuntimeType("Core.Scripts.Common.AttackType");
        AssertResolved(resolve, attackType, "Explosion", "RockBroken");
        AssertResolved(resolve, attackType, "BarrelExplosion", "BarrelExplosion");

        object[] unknown = { Enum.ToObject(attackType, 99), null };
        Assert.That((bool)resolve.Invoke(null, unknown), Is.False);
        Assert.That(unknown[1].ToString(), Is.EqualTo("None"));
    }

    private static Type RuntimeType(string name)
    {
        Type type = Type.GetType(name + ", Assembly-CSharp", true);
        Assert.That(type, Is.Not.Null, name);
        return type;
    }

    private static bool IsLocalOnly(MethodInfo method, Type audioType, string name)
    {
        return (bool)method.Invoke(null, new[] { Enum.Parse(audioType, name) });
    }

    private static void AssertResolved(MethodInfo method, Type attackType, string attackName, string audioName)
    {
        object[] arguments = { Enum.Parse(attackType, attackName), null };
        Assert.That((bool)method.Invoke(null, arguments), Is.True, attackName);
        Assert.That(arguments[1].ToString(), Is.EqualTo(audioName), attackName);
    }
}
