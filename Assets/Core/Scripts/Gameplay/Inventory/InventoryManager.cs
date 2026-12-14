using System.Collections;
using System.Collections.Generic;
using Core.Scripts.Audio;
using Core.Scripts.Character.Stats;
using Core.Scripts.Common;
using Core.Scripts.SO.Common;
using Core.Scripts.SO.Effects;
using Core.Scripts.SO.Item;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using AudioType = Core.Scripts.Audio.AudioType;
using SceneChanger = Core.Scripts.Scene.SceneChanger;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>
    /// 快捷栏的运行时状态管理器：槽位内容、堆叠、拾取、丢弃与使用都从这里进入。
    /// 界面通过事件资产刷新显示，拾取请求经 <see cref="LootEventSO"/> 事件资产进入。
    /// </summary>
    /// <remarks>
    /// 槽位在常驻场景初始化时从 <see cref="InventoryConfigSO"/> 复制成运行态，之后只改本类的列表。
    /// 掉落物从 <see cref="lootPrefab"/> 实例化到当前玩法场景，随场景卸载一起销毁。
    /// </remarks>
    public class InventoryManager : YSingleton<InventoryManager>
    {
        [Header("数据配置")]
        [Tooltip("快捷栏的初始槽位；常驻场景初始化时复制成运行态。")]
        [SerializeField] private InventoryConfigSO inventoryConfig;

        [Header("掉落物")]
        [Tooltip("掉落物预制体；丢弃物品与放不下的物品都用它生成。")]
        [SerializeField] private Loot lootPrefab;

        [Tooltip("拾取请求事件；掉落物被拾取后经该事件进入快捷栏。")]
        [SerializeField] private LootEventSO lootEvent;

        [Tooltip("掉落物生成位置相对本地玩家根节点的高度偏移。")]
        [SerializeField] private float dropHeight = 0.5f;

        [Header("事件")]
        [Tooltip("快捷栏内容变化后广播的事件资产；快捷栏界面引用同一个资产。")]
        [SerializeField] private VoidEventSO inventoryChangedEvent;

        [Header("音频")]
        [Tooltip("拾取成功时用于请求拾取音效的事件资产；与音频管理器引用同一个资产。")]
        [SerializeField] private FeedbackEventSO feedbackEvent;

        private readonly List<InventorySlotState> hotbar = new();

        // 非联网运行时的掉落原点缓存；联机时始终取本地玩家根节点。
        private Transform fallbackPlayerRoot;

        /// <summary>快捷栏槽位数量。</summary>
        public int HotbarCount => hotbar.Count;
        /// <summary>瞄准槽位的零基下标，未选中时为 -1。</summary>
        public int SelectedSlot { get; private set; } = -1;
        /// <summary>当前瞄准使用的投掷配置，空槽返回空引用。</summary>
        public ThrowableItemSO SelectedItem => GetSlot(SelectedSlot).item as ThrowableItemSO;

        /// <summary>单例注册后把配置里的槽位复制成运行态。</summary>
        protected override void OnSingletonInitialized()
        {
            Debug.Assert(inventoryConfig != null,
                $"{nameof(inventoryConfig)} 未指定：快捷栏没有初始槽位。", this);
            Debug.Assert(lootPrefab != null,
                $"{nameof(lootPrefab)} 未指定：丢弃的物品无法生成到世界中。", this);
            Debug.Assert(lootEvent != null,
                $"{nameof(lootEvent)} 未指定：拾取请求不会进入快捷栏。", this);
            Debug.Assert(inventoryChangedEvent != null,
                $"{nameof(inventoryChangedEvent)} 未指定：快捷栏内容变化不会通知界面。", this);
            Debug.Assert(feedbackEvent != null,
                $"{nameof(feedbackEvent)} 未指定：拾取成功不会播放音效。", this);
            Debug.Assert(lootPrefab.PickupEvent == lootEvent,
                "掉落物预制体与物品栏引用的拾取事件不一致：两端要指向同一个事件资产。", this);

            hotbar.AddRange(inventoryConfig.HotbarSlots);
        }

        /// <summary>接收拾取和场景卸载通知。</summary>
        private void OnEnable()
        {
            lootEvent.LootEvent += OnLootPicked;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        /// <summary>停止接收通知并结束本次瞄准。</summary>
        private void OnDisable()
        {
            lootEvent.LootEvent -= OnLootPicked;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            CancelSelection();
        }

        /// <summary>在常驻快捷栏跨场景保留时清除本局选择。</summary>
        /// <param name="scene">本次卸载的场景。</param>
        private void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene) => CancelSelection();

        /// <summary>读取指定槽位；下标越界时返回空槽。</summary>
        public InventorySlotState GetSlot(int index) =>
            index >= 0 && index < hotbar.Count ? hotbar[index] : default;

        /// <summary>
        /// 把物品放进快捷栏：按槽位顺序填充，同类物品续堆，空槽位新建堆叠。
        /// </summary>
        /// <returns>仍未放下的数量；调用方据此决定掉落物的去留。</returns>
        public int AddItem(ItemSO item, int quantity)
        {
            if (item == null || quantity <= 0) return quantity;

            int remaining = AddToSlots(hotbar, item, quantity);
            if (remaining != quantity)
                inventoryChangedEvent.OnEventRaised();
            return remaining;
        }

        /// <summary>取消瞄准并在选中状态变化时通知视图，保留物品数量。</summary>
        public void CancelSelection()
        {
            if (SelectedSlot < 0) return;
            SelectedSlot = -1;
            inventoryChangedEvent.OnEventRaised();
        }

        /// <summary>投出成功后从原选中槽位扣除一个道具。</summary>
        public void ConsumeThrow()
        {
            int index = SelectedSlot;
            // 移除物品会同步刷新界面，先清除选择使数量与红框同时更新。
            SelectedSlot = -1;
            RemoveFromSlot(index, 1);
        }

        /// <summary>统一处理按键和点击，重复选择或选择空槽时结束瞄准。</summary>
        /// <param name="index">目标槽位的零基下标。</param>
        public void UseSlot(int index)
        {
            InventorySlotState slot = GetSlot(index);
            if (index == SelectedSlot || slot.item == null || slot.quantity <= 0)
            {
                CancelSelection();
                return;
            }
            if (slot.item is ThrowableItemSO)
            {
                // 投掷物允许取消瞄准，选中阶段只刷新红框。
                SelectedSlot = index;
                inventoryChangedEvent.OnEventRaised();
                return;
            }

            SelectedSlot = -1;
            ApplyItemEffects(slot.item);
            RemoveFromSlot(index, 1);
        }

        /// <summary>丢弃指定槽位的一个物品到本地玩家脚下。</summary>
        public void DropSlot(int index)
        {
            InventorySlotState slot = GetSlot(index);
            if (slot.item == null || slot.quantity <= 0) return;

            SpawnLoot(slot.item, 1);
            if (index == SelectedSlot) SelectedSlot = -1;
            RemoveFromSlot(index, 1);
        }

        /// <summary>拾取事件处理：物品先入快捷栏，放不下的数量留在掉落物上。</summary>
        private void OnLootPicked(ItemSO item, int quantity, Loot loot)
        {
            if (item == null || loot == null || quantity <= 0) return;

            Vector3 pickupPosition = loot.transform.position;
            int remaining = AddItem(item, quantity);
            if (quantity > remaining)
            {
                feedbackEvent.RequestAudio(new AudioRequest(AudioType.PickUp, pickupPosition));
            }

            if (remaining <= 0)
                loot.Collect();
            else
                loot.SetQuantity(remaining);
        }

        /// <summary>把物品放进槽位列表，返回仍未放下的数量。</summary>
        private static int AddToSlots(List<InventorySlotState> slots, ItemSO item, int quantity)
        {
            int stackLimit = Mathf.Max(1, item.stackableSize);
            // 优先补满已有堆叠，再使用空槽。
            for (int pass = 0; pass < 2 && quantity > 0; pass++)
            for (int index = 0; index < slots.Count && quantity > 0; index++)
            {
                InventorySlotState slot = slots[index];
                if (pass == 0 ? slot.item != item : slot.item != null) continue;

                int capacity = stackLimit - (slot.item == item ? slot.quantity : 0);
                int placed = Mathf.Min(capacity, quantity);
                if (placed <= 0) continue;

                slot.item = item;
                slot.quantity += placed;
                slots[index] = slot;
                quantity -= placed;
            }

            return quantity;
        }

        /// <summary>从指定槽位移除数量；返回实际移除的数量。</summary>
        private int RemoveFromSlot(int index, int quantity)
        {
            if (index < 0 || index >= hotbar.Count || quantity <= 0) return 0;

            InventorySlotState slot = hotbar[index];
            if (slot.item == null) return 0;

            int removed = Mathf.Min(slot.quantity, quantity);
            slot.quantity -= removed;
            if (slot.quantity <= 0)
                slot = new InventorySlotState(null, 0);
            hotbar[index] = slot;

            inventoryChangedEvent.OnEventRaised();
            return removed;
        }

        /// <summary>在本地玩家脚下生成掉落物。</summary>
        private void SpawnLoot(ItemSO item, int quantity)
        {
            Transform origin = ResolveDropOrigin();
            Loot loot = Instantiate(lootPrefab,
                origin.position + Vector3.up * dropHeight, Quaternion.identity);

            // 掉落物随当前玩法场景卸载。
            UnityEngine.SceneManagement.Scene scene = SceneChanger.RequiredInstance.GetCurrentScene();
            SceneManager.MoveGameObjectToScene(loot.gameObject, scene);
            loot.Initialize(item, quantity);
        }

        /// <summary>
        /// 掉落原点：联机取本地玩家根节点；非联网时按 Player 标签查找一次并缓存，
        /// 找不到玩家时退回管理器自身位置。
        /// </summary>
        private Transform ResolveDropOrigin()
        {
            if (NetworkClient.localPlayer != null)
                return NetworkClient.localPlayer.transform;

            if (fallbackPlayerRoot == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null) fallbackPlayerRoot = player.transform;
            }

            return fallbackPlayerRoot != null ? fallbackPlayerRoot : transform;
        }

        /// <summary>把道具的使用效果结算到本地玩家数值上；持续时间为正时启动还原计时。</summary>
        /// <param name="item">按列表顺序执行属性的道具配置。</param>
        private void ApplyItemEffects(ItemSO item)
        {
            StatsManager stats = StatsManager.RequiredInstance;
            float duration = 0f;
            // 加算和乘算交换顺序会改变结果，执行顺序与详情面板一致。
            foreach (ItemAttribute attribute in item.attributes)
            {
                if (!attribute.Effective) continue;
                float value = attribute.value;
                switch (attribute.type)
                {
                    case ItemAttributeType.Health: stats.UpdateHealth(Mathf.RoundToInt(value)); break;
                    case ItemAttributeType.MaxHealth: stats.UpdateMaxHealth(Mathf.RoundToInt(value)); break;
                    case ItemAttributeType.Speed: stats.UpdateSpeed(value); break;
                    case ItemAttributeType.Damage: stats.UpdateDamage(Mathf.RoundToInt(value)); break;
                    case ItemAttributeType.Duration: duration = value; break;
                    case ItemAttributeType.RangeAdd: stats.AddAttackRange(value); break;
                    case ItemAttributeType.RangeMultiply: stats.MultiplyAttackRange(value); break;
                }
            }
            if (duration > 0f) StartCoroutine(RevertAfter(item, duration));
        }

        /// <summary>持续时间结束后还原道具带来的生命上限、移动速度与攻击伤害变化。</summary>
        /// <param name="item">记录本次增益数值的道具配置。</param>
        /// <param name="duration">增益持续的游戏秒数。</param>
        /// <returns>等待增益到期的协程迭代器。</returns>
        private IEnumerator RevertAfter(ItemSO item, float duration)
        {
            yield return new WaitForSeconds(duration);

            // 允许暂缺：退出播放模式时数值服务可能已先销毁。
            if (StatsManager.Instance == null) yield break;

            StatsManager stats = StatsManager.RequiredInstance;
            foreach (ItemAttribute attribute in item.attributes)
            {
                if (!attribute.Effective) continue;
                switch (attribute.type)
                {
                    case ItemAttributeType.MaxHealth:
                        stats.UpdateMaxHealth(-Mathf.RoundToInt(attribute.value));
                        int overflow = stats.Stats.CurrentHealth - stats.Stats.MaxHealth;
                        if (overflow > 0) stats.UpdateHealth(-overflow);
                        break;
                    case ItemAttributeType.Speed: stats.UpdateSpeed(-attribute.value); break;
                    case ItemAttributeType.Damage: stats.UpdateDamage(-Mathf.RoundToInt(attribute.value)); break;
                }
            }
        }
    }
}
