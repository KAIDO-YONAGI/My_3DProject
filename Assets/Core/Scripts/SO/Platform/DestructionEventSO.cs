using System;
using Core.Scripts.Common;
using UnityEngine;

namespace Core.Scripts.SO.Platform
{
    /// <summary>投掷者和观察者共用的飞行快照，编号在所属玩家的同步组件内解析。</summary>
    public struct ProjectileLaunchPack
    {
        public uint Id;
        public AttackType AttackType;
        public Vector3 Origin;
        public Vector3 Velocity;
        public float Gravity;
        public float RollSpeed;
        public float Lifetime;
        public double LaunchTime;

        /// <summary>用恒定重力解析式计算轨迹，确保预览、本地和远端使用同一时间基准。</summary>
        /// <param name="seconds">从出手开始累计的飞行秒数。</param>
        /// <returns>油桶中心的世界坐标。</returns>
        public Vector3 Position(float seconds) =>
            Origin + Velocity * seconds + Vector3.down * (0.5f * Gravity * seconds * seconds);
    }

    /// <summary>网络攻击请求与本地表现共用的数据载荷。</summary>
    public struct AttackRequestPack
    {
        public AttackType AttackType;
        public uint ProjectileId;
        public Vector3 WorldHitPoint;
        public bool HasPlatform;

        /// <summary>射线真实命中的平台局部位置，用于表现。</summary>
        public Vector3 PlatformLocalPosition;

        /// <summary>命中方块的位置键，用于破坏结算；整数键跨端一致，不经过浮点中心换算。</summary>
        public Vector3Int PlatformLocalBlockKey;

        public int Damage;
        public float Radius;
        public int PlatformId;

        /// <summary>创建包含攻击类别、真实命中点、命中方块位置键、伤害、半径和平台 ID 的请求。</summary>
        /// <param name="attackType">区分普通攻击和油桶的攻击类型。</param>
        /// <param name="platformLocalPosition">表面接触点的平台局部坐标。</param>
        /// <param name="platformLocalBlockKey">用于跨端复算的整数方块键。</param>
        /// <param name="damage">请求携带的伤害值。</param>
        /// <param name="radius">包含玩家倍率的世界水平半径。</param>
        /// <param name="platformId">平台登记编号，零代表非平台命中。</param>
        public AttackRequestPack(AttackType attackType, Vector3 platformLocalPosition,
            Vector3Int platformLocalBlockKey, int damage, float radius, int platformId)
        {
            AttackType = attackType;
            ProjectileId = 0;
            WorldHitPoint = default;
            HasPlatform = platformId > 0;
            PlatformLocalPosition = platformLocalPosition;
            PlatformLocalBlockKey = platformLocalBlockKey;
            Damage = damage;
            Radius = radius;
            PlatformId = platformId;
        }
    }

    /// <summary>通知表现订阅者某种攻击已在本地完成结算。</summary>
    [CreateAssetMenu(fileName = "DestructionEventSO", menuName = "Events/DestructionEventSO", order = 0)]
    public class DestructionEventSO : ScriptableObject
    {
        public event Action<AttackRequestPack> DestructionEvent;

        /// <summary>发布表现通知，供粒子、音效等订阅者响应。</summary>
        public void OnEventRaised(AttackRequestPack request)
        {
            DestructionEvent?.Invoke(request);
        }
    }
}
