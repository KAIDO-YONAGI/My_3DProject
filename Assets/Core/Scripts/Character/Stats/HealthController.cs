using Core.Scripts.SO.Common;

namespace Core.Scripts.Character.Stats
{
    /// <summary>
    /// 血量显示的控制器，纯 C# 类，由 HealthView 创建并托管。
    /// 订阅生命值变化事件资产，把当前血量推给视图；数值规则在模型，视图只负责显示。
    /// </summary>
    public class HealthController
    {
        private readonly HealthView view;
        private readonly VoidEventSO healthChangedEvent;

        /// <summary>按事件资产订阅生命值变化；由视图在 Start 时调用。</summary>
        /// <param name="view">血量显示视图，控制器把最新数值推给它。</param>
        /// <param name="healthChangedEvent">与 StatsManager 引用同一个事件资产。</param>
        public HealthController(HealthView view, VoidEventSO healthChangedEvent)
        {
            this.view = view;
            this.healthChangedEvent = healthChangedEvent;
            healthChangedEvent.VoidEvent += Refresh;
        }

        /// <summary>退订生命值变化。</summary>
        public void Dispose()
        {
            healthChangedEvent.VoidEvent -= Refresh;
        }

        /// <summary>把当前生命值推给视图。</summary>
        public void Refresh()
        {
            IPlayerStatsReadOnly stats = StatsManager.RequiredInstance.Stats;
            view.SetHp(stats.CurrentHealth, stats.MaxHealth);
        }
    }
}
