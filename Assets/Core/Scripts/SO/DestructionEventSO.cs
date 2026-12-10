using System;
using Core.Scripts.Common;
using UnityEngine;

namespace Core.Scripts.SO
{
    /// <summary>网络攻击请求与本地表现共用的数据载荷。</summary>
    public struct AttackRequestPack
    {
        public AttackType AttackType;

        /// <summary>射线真实命中的平台局部位置，用于表现。</summary>
        public Vector3 PlatformLocalPosition;

        /// <summary>命中方块的位置键，用于破坏结算；整数键跨端一致，不经过浮点中心换算。</summary>
        public Vector3Int PlatformLocalBlockKey;

        public int Damage;
        public float Radius;
        public int PlatformId;

        /// <summary>创建包含攻击类别、真实命中点、命中方块位置键、伤害、半径和平台 ID 的请求。</summary>
        public AttackRequestPack(AttackType attackType, Vector3 platformLocalPosition,
            Vector3Int platformLocalBlockKey, int damage, float radius, int platformId)
        {
            AttackType = attackType;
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
