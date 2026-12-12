using Core.Scripts.SO;
using UnityEngine;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>
    /// 世界中的掉落物：本地玩家进入触发器时经 <see cref="LootEventSO"/> 发出拾取请求。
    /// 通用掉落物用 <see cref="sr"/> 显示道具图标；专用掉落物预制体可装配自己的外观并配置道具与数量。
    /// </summary>
    /// <remarks>
    /// 预制体需要带 isTrigger 的 Collider 与 Rigidbody（isKinematic），才能与玩家根节点的
    /// CharacterController 产生触发事件。
    /// </remarks>
    public class Loot : LootBase
    {
        /// <summary>
        /// 掉落物承载的道具，可在预制体实例上单独配置。
        /// 留空时该掉落物不可拾取，也不会覆盖预制体自带的外观。
        /// </summary>
        public ItemSO item;

        /// <summary>图标渲染器；通用掉落物在生成时把道具图标写到这里。</summary>
        public SpriteRenderer sr;

        /// <summary>拾取请求事件资产；掉落物被拾取时经该事件交给物品栏。</summary>
        public LootEventSO lootEvent;

        /// <summary>掉落物承载的剩余数量，可在预制体实例上单独配置。</summary>
        public int quantity = 1;

        protected override bool CanCollect => item != null && quantity > 0;

        /// <summary>本掉落物使用的拾取事件资产；管理器用它校验两端引用一致。</summary>
        public LootEventSO PickupEvent => lootEvent;

        protected override void Awake()
        {
            base.Awake();
            Debug.Assert(lootEvent != null,
                $"{nameof(lootEvent)} 未指定：拾取请求不会交给物品栏。", this);
            ApplyVisual();
        }

        private void OnValidate()
        {
            ApplyVisual();
        }

        /// <summary>用道具与数量初始化掉落物，并短暂禁止拾取。</summary>
        public void Initialize(ItemSO item, int quantity)
        {
            LockPickup();
            this.item = item;
            this.quantity = quantity;
            gameObject.SetActive(true);
            ApplyVisual();
            if (!string.IsNullOrEmpty(item.itemName))
                gameObject.name = item.itemName;
        }

        /// <summary>拾取请求发出后更新剩余数量；由物品栏在放不下时调用。</summary>
        public void SetQuantity(int remaining)
        {
            quantity = Mathf.Max(0, remaining);
        }

        protected override void OnPickedUp()
        {
            // 拾取期间保持锁定，物品栏放不下时等到离开触发器再允许重试。
            lootEvent.RaiseLootEvent(item, quantity, this);
        }

        /// <summary>把道具图标写到图标渲染器上；没有配置图标渲染器的专用掉落物保留自带外观。</summary>
        private void ApplyVisual()
        {
            if (item == null || sr == null) return;
            sr.sprite = item.icon;
            sr.enabled = item.icon != null;
        }
    }
}
