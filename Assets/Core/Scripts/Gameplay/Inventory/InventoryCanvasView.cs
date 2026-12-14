using Core.Scripts.SO.Common;
using Core.Scripts.SO.Item;
using UnityEngine;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>快捷栏显示层：把 <see cref="InventoryManager"/> 的槽位状态刷新到控件上。</summary>
    public class InventoryCanvasView : MonoBehaviour
    {
        [Header("槽位")]
        [Tooltip("显示用槽位，顺序即管理器中的槽位顺序。")]
        [SerializeField] private InventorySlot[] slots;

        [Tooltip("快捷栏内容变化事件资产；与 InventoryManager 引用同一个资产。")]
        [SerializeField] private VoidEventSO inventoryChangedEvent;

        private bool subscribed;
        [SerializeField, Min(0f)] private float hoverDelay = 0.5f;
        private InventorySlot hovered;
        private ItemSO hoveredItem;
        private float showAt;
        private ItemTooltip tooltip;

        private void Awake()
        {
            Debug.Assert(slots != null,
                $"{nameof(slots)} 未指定：快捷栏没有可显示的槽位。", this);
            Debug.Assert(inventoryChangedEvent != null,
                $"{nameof(inventoryChangedEvent)} 未指定：快捷栏不会随内容变化刷新。", this);

            for (int index = 0; index < slots.Length; index++)
            {
                Debug.Assert(slots[index] != null,
                    $"{nameof(slots)}[{index}] 为空：该槽位不会刷新显示。", this);
            }
        }

        private void Start()
        {
            InventoryManager manager = InventoryManager.RequiredInstance;
            for (int index = 0; index < slots.Length; index++)
                slots[index].ConfigureSlot(index, this);

            Debug.Assert(manager.HotbarCount == slots.Length,
                $"快捷栏槽位数量不一致：管理器 {manager.HotbarCount} 个，控件 {slots.Length} 个。", this);

            subscribed = true;
            inventoryChangedEvent.VoidEvent += Refresh;
            Refresh();
        }

        private void OnEnable()
        {
            if (subscribed) Refresh();
        }

        private void OnDestroy()
        {
            if (subscribed)
                inventoryChangedEvent.VoidEvent -= Refresh;
        }

        /// <summary>按管理器当前槽位状态刷新全部控件；管理器槽位少于控件时多余槽位清空。</summary>
        private void Refresh()
        {
            InventoryManager manager = InventoryManager.Instance;
            // 允许暂缺：移除或销毁阶段不再刷新显示。
            if (manager == null) return;

            for (int index = 0; index < slots.Length; index++)
            {
                InventorySlotState slot = manager.GetSlot(index);
                slots[index].RestoreState(slot.item, slot.quantity, index == manager.SelectedSlot);
            }
        }

        /// <summary>切换悬停目标并重新计算详情显示时间。</summary>
        /// <param name="slot">指针进入的槽位。</param>
        /// <param name="item">该槽位当前显示的道具。</param>
        public void BeginHover(InventorySlot slot, ItemSO item)
        {
            EndHover(hovered);
            hovered = slot;
            hoveredItem = item;
            // 界面等待时间独立于游戏暂停和慢动作。
            showAt = Time.unscaledTime + hoverDelay;
        }

        /// <summary>关闭对应槽位的详情，忽略其他槽位迟到的移出事件。</summary>
        /// <param name="slot">移出指针或内容变化的槽位。</param>
        public void EndHover(InventorySlot slot)
        {
            if (hovered != slot) return;
            hovered = null;
            hoveredItem = null;
            tooltip?.Hide();
        }

        /// <summary>隐藏快捷栏时清除悬停计时和面板。</summary>
        private void OnDisable() => EndHover(hovered);

        /// <summary>在槽位刷新后检查悬停时长和光标状态，按需显示详情。</summary>
        private void LateUpdate()
        {
            if (!hovered) return;
            if (Cursor.lockState == CursorLockMode.Locked || !hovered.isActiveAndEnabled)
            {
                EndHover(hovered);
                return;
            }
            if (Time.unscaledTime < showAt) return;
            tooltip ??= new ItemTooltip((RectTransform)transform);
            tooltip.Show((RectTransform)hovered.transform, hoveredItem);
        }
    }
}
