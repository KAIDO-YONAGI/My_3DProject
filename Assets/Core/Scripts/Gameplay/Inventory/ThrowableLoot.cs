using Core.Scripts.SO.Item;
using UnityEngine;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>使用通用拾取流程并校验投掷配置的场景掉落物。</summary>
    public class ThrowableLoot : Loot
    {
        /// <summary>先执行通用拾取校验，再确认瞄准和飞行资源齐全。</summary>
        protected override void Awake()
        {
            base.Awake();
            Debug.Assert(item is ThrowableItemSO config && config.projectilePrefab && config.trajectoryMaterial,
                "投掷道具需要投掷配置、飞行预制体和轨迹材质。", this);
        }
    }
}
