using Core.Scripts.Character.Stats;
using UnityEngine;

namespace Core.Scripts.Gameplay.Inventory
{
    public enum AttackRangeOperation
    {
        Multiply,
        Add
    }

    /// <summary>接触即生效的攻击范围倍率掉落物。</summary>
    public class AttackRangeLoot : LootBase
    {
        [Tooltip("Multiply 将当前倍率乘以数值，Add 为当前倍率增加数值。")]
        [SerializeField] private AttackRangeOperation operation;
        [SerializeField, Min(0.1f)] private float value = 1.1f;

        public AttackRangeOperation Operation => operation;
        public float Value => value;
        protected override bool CanCollect => value > 0f;

        protected override void OnPickedUp()
        {
            if (operation == AttackRangeOperation.Multiply)
                StatsManager.RequiredInstance.MultiplyAttackRange(value);
            else
                StatsManager.RequiredInstance.AddAttackRange(value);
            Collect();
        }
    }
}
