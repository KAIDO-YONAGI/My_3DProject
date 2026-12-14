using Core.Scripts.SO.Item;
using Mirror;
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
    public class Loot : MonoBehaviour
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

        private float pickupAvailableAt;
        private bool pickupPending;
        private bool collected;

        /// <summary>本掉落物使用的拾取事件资产；管理器用它校验两端引用一致。</summary>
        public LootEventSO PickupEvent => lootEvent;

        /// <summary>校验拾取所需的触发器、运动学刚体和事件，并初始化外观。</summary>
        protected virtual void Awake()
        {
            Collider pickupCollider = GetComponentInChildren<Collider>();
            Debug.Assert(pickupCollider != null && pickupCollider.isTrigger,
                "掉落物需要触发器碰撞体。", this);
            Rigidbody body = GetComponent<Rigidbody>();
            Debug.Assert(body != null && body.isKinematic,
                "掉落物需要运动学刚体。", this);
            Debug.Assert(lootEvent != null,
                $"{nameof(lootEvent)} 未指定：拾取请求不会交给物品栏。", this);
            ApplyVisual();
        }

        /// <summary>编辑器修改道具引用时同步通用掉落物的图标。</summary>
        private void OnValidate()
        {
            ApplyVisual();
        }

        /// <summary>用道具与数量初始化掉落物，并短暂禁止拾取。</summary>
        /// <param name="item">掉落的道具配置。</param>
        /// <param name="quantity">本次生成的数量。</param>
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
        /// <param name="remaining">仍留在场景内的道具数量。</param>
        public void SetQuantity(int remaining)
        {
            quantity = Mathf.Max(0, remaining);
        }

        /// <summary>生成后在指定秒数内禁止拾取，离开触发器保持此时间限制。</summary>
        /// <param name="seconds">防止丢弃后立即拾回的锁定秒数。</param>
        public void LockPickup(float seconds = 0.5f)
        {
            pickupPending = false;
            pickupAvailableAt = Time.time + Mathf.Max(0f, seconds);
        }

        /// <summary>拾取完成后移除世界对象。</summary>
        public void Collect()
        {
            collected = true;
            Destroy(gameObject);
        }

        /// <summary>进入触发区时尝试拾取。</summary>
        /// <param name="other">进入触发区的碰撞体。</param>
        protected void OnTriggerEnter(Collider other) => TryPickup(other);

        /// <summary>允许停留在触发区内的玩家在生成锁到期后拾取。</summary>
        /// <param name="other">仍与掉落物重叠的碰撞体。</param>
        protected void OnTriggerStay(Collider other) => TryPickup(other);

        /// <summary>本地玩家离开时允许下一次进入重新申请拾取。</summary>
        /// <param name="other">离开触发区的碰撞体。</param>
        protected void OnTriggerExit(Collider other)
        {
            if (IsLocalPlayer(other)) pickupPending = false;
        }

        /// <summary>检查生成锁和玩家归属，向快捷栏提交一次入栏请求。</summary>
        /// <param name="other">触发拾取判定的碰撞体。</param>
        private void TryPickup(Collider other)
        {
            if (collected || pickupPending || Time.time < pickupAvailableAt || item == null || quantity <= 0) return;
            if (!IsLocalPlayer(other)) return;
            // 拾取期间保持锁定，物品栏放不下时等到离开触发器再允许重试。
            pickupPending = true;
            lootEvent.RaiseLootEvent(item, quantity, this);
        }

        /// <summary>联机仅接受本机拥有者，单机按玩家根标签识别。</summary>
        /// <param name="other">待确认归属的碰撞体。</param>
        /// <returns>碰撞体属于本地玩家时为真。</returns>
        public static bool IsLocalPlayer(Collider other)
        {
            NetworkIdentity identity = other.GetComponentInParent<NetworkIdentity>(true);
            if (identity != null) return identity.isLocalPlayer;
            if (NetworkClient.isConnected || NetworkServer.active) return false;
            return other.CompareTag("Player") || other.transform.root.CompareTag("Player");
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
