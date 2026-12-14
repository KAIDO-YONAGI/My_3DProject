using Core.Scripts.Common;
using Core.Scripts.SO.Common;
using Core.Scripts.SO.Player;
using UnityEngine;

namespace Core.Scripts.Character.Stats
{
    /// <summary>
    /// 本地玩家的数值服务。持有运行时模型，初始值由 PlayerStatsSO 资产提供。
    /// 每个客户端只维护本机玩家的一份数值；数值变化经事件资产广播，界面按同一资产接线订阅。
    /// </summary>
    public class StatsManager : YSingleton<StatsManager>
    {
        [SerializeField] private PlayerStatsSO statsConfig;

        [Header("事件")]
        [Tooltip("生命值与生命上限变化后广播的事件资产；血量界面引用同一个资产。")]
        [SerializeField] private VoidEventSO healthChangedEvent;

        [Tooltip("伤害、速度等属性变化后广播的事件资产；属性界面引用同一个资产。")]
        [SerializeField] private VoidEventSO statsChangedEvent;

        // 运行时模型由本类持有，外部只能通过只读入口访问。
        private PlayerStatsModel model;

        /// <summary>运行时数值的只读入口；单例初始化完成后可用。</summary>
        public IPlayerStatsReadOnly Stats => model;

        /// <summary>单例注册后按资产初始值建立运行时模型。</summary>
        protected override void OnSingletonInitialized()
        {
            Debug.Assert(statsConfig != null,
                $"{nameof(statsConfig)} 未指定：玩家数值没有初始值。", this);
            Debug.Assert(healthChangedEvent != null,
                $"{nameof(healthChangedEvent)} 未指定：生命值变化不会通知界面。", this);
            Debug.Assert(statsChangedEvent != null,
                $"{nameof(statsChangedEvent)} 未指定：属性变化不会通知界面。", this);
            model = new PlayerStatsModel(statsConfig.CreateInitialData());
        }

        /// <summary>死亡后复活：把当前生命恢复到上限。仍存活时保持原值。</summary>
        public void Respawn()
        {
            if (model.CurrentHealth <= 0)
            {
                model.SetCurrentHealth(model.MaxHealth);
                healthChangedEvent.OnEventRaised();
            }
        }

        /// <summary>调整生命上限。</summary>
        public void UpdateMaxHealth(int amount)
        {
            model.UpdateMaxHealth(amount);
            healthChangedEvent.OnEventRaised();
        }

        /// <summary>调整当前生命。</summary>
        public void UpdateHealth(int amount)
        {
            model.UpdateHealth(amount);
            healthChangedEvent.OnEventRaised();
        }

        /// <summary>调整攻击伤害。</summary>
        public void UpdateDamage(int amount)
        {
            model.UpdateDamage(amount);
            statsChangedEvent.OnEventRaised();
        }

        /// <summary>调整移动速度。</summary>
        public void UpdateSpeed(float amount)
        {
            model.UpdateSpeed(amount);
            statsChangedEvent.OnEventRaised();
        }

        /// <summary>乘算本机玩家的攻击范围倍率并广播属性事件。</summary>
        public void MultiplyAttackRange(float multiplier)
        {
            model.MultiplyAttackRange(multiplier);
            statsChangedEvent.OnEventRaised();
        }

        /// <summary>为本机玩家的攻击范围倍率增加数值并广播属性事件。</summary>
        public void AddAttackRange(float amount)
        {
            model.AddAttackRange(amount);
            statsChangedEvent.OnEventRaised();
        }
    }
}
