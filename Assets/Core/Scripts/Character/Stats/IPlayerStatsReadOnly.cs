namespace Core.Scripts.Character.Stats
{
    /// <summary>
    /// 玩家数值的只读视图。界面与外部系统通过它读取状态，
    /// 数值变化由 StatsManager 经事件资产广播，修改只经过 StatsManager 的写入口。
    /// </summary>
    public interface IPlayerStatsReadOnly
    {
        /// <summary>生命值上限。</summary>
        int MaxHealth { get; }
        /// <summary>当前生命值。</summary>
        int CurrentHealth { get; }
        /// <summary>攻击伤害数值。</summary>
        int Damage { get; }
        /// <summary>移动速度，单位米每秒。</summary>
        float Speed { get; }

        /// <summary>水平攻击破坏半径倍率。</summary>
        float AttackRangeMultiplier { get; }
    }
}
