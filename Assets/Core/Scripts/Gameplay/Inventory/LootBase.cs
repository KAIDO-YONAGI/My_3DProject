using Mirror;
using UnityEngine;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>掉落物共有的触发判定、本地玩家过滤、拾取锁定与回收入口。</summary>
    public abstract class LootBase : MonoBehaviour
    {
        private float pickupAvailableAt;
        private bool pickupPending;
        private bool collected;

        protected abstract bool CanCollect { get; }

        protected virtual void Awake()
        {
            Collider pickupCollider = GetComponentInChildren<Collider>();
            Debug.Assert(pickupCollider != null && pickupCollider.isTrigger,
                "掉落物需要触发器碰撞体。", this);
            Rigidbody body = GetComponent<Rigidbody>();
            Debug.Assert(body != null && body.isKinematic,
                "掉落物需要运动学刚体。", this);
        }

        /// <summary>生成后在指定秒数内禁止拾取，离开触发器保持此时间限制。</summary>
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

        protected void OnTriggerEnter(Collider other) => TryPickup(other);
        protected void OnTriggerStay(Collider other) => TryPickup(other);

        protected void OnTriggerExit(Collider other)
        {
            if (IsLocalPlayer(other)) pickupPending = false;
        }

        private void TryPickup(Collider other)
        {
            if (collected || pickupPending || Time.time < pickupAvailableAt || !CanCollect) return;
            if (!IsLocalPlayer(other)) return;
            pickupPending = true;
            OnPickedUp();
        }

        protected abstract void OnPickedUp();

        /// <summary>联机仅接受本机拥有者，单机按玩家根标签识别。</summary>
        public static bool IsLocalPlayer(Collider other)
        {
            NetworkIdentity identity = other.GetComponentInParent<NetworkIdentity>(true);
            if (identity != null) return identity.isLocalPlayer;
            if (NetworkClient.isConnected || NetworkServer.active) return false;
            return other.CompareTag("Player") || other.transform.root.CompareTag("Player");
        }
    }
}
