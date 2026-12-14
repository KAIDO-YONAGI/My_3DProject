using Core.Scripts.SO.Item;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>
    /// 单个物品槽位的显示与点击入口。
    /// 槽位内容由 <see cref="InventoryCanvasView"/> 通过 <see cref="RestoreState"/> 写入，
    /// 左键使用，右键丢弃。
    /// </summary>
    public class InventorySlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("控件")]
        [Tooltip("物品图标。")]
        [SerializeField] private Image itemImage;

        [Tooltip("数量文本。")]
        [SerializeField] private TMP_Text quantityText;

        private ItemSO item;
        private int quantity;
        private int slotIndex = -1;
        private Image border;
        private InventoryCanvasView view;

        private void Awake()
        {
            border = GetComponent<Image>();
            Debug.Assert(border != null, "槽位需要边框图像。", this);
            Debug.Assert(itemImage != null,
                $"{nameof(itemImage)} 未指定：物品图标无法显示。", this);
            Debug.Assert(quantityText != null,
                $"{nameof(quantityText)} 未指定：物品数量无法显示。", this);
        }

        /// <summary>光标释放时将左右键分别交给使用和丢弃入口。</summary>
        /// <param name="eventData">包含点击按键的指针事件。</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (slotIndex < 0 || Cursor.lockState == CursorLockMode.Locked) return;

            InventoryManager manager = InventoryManager.RequiredInstance;
            if (eventData.button == PointerEventData.InputButton.Left)
                manager.UseSlot(slotIndex);
            else if (eventData.button == PointerEventData.InputButton.Right)
                manager.DropSlot(slotIndex);
        }

        /// <summary>配置槽位下标；由快捷栏视图在初始化时调用。</summary>
        /// <param name="index">从零开始的槽位序号，显示键号时加一。</param>
        /// <param name="owner">管理各槽位共用详情面板的视图。</param>
        public void ConfigureSlot(int index, InventoryCanvasView owner)
        {
            slotIndex = index;
            view = owner;
            // 复用数量文本的字体和材质，键号单独显示以便空槽仍可识别。
            TMP_Text key = Instantiate(quantityText, transform);
            key.color = Color.white;
            key.name = "Hotkey";
            key.raycastTarget = false;
            key.fontSize = 46;
            key.alignment = TextAlignmentOptions.Center;
            key.rectTransform.anchorMin = key.rectTransform.anchorMax = Vector2.up;
            key.rectTransform.sizeDelta = new Vector2(44, 50);
            key.rectTransform.anchoredPosition = new Vector2(25, -28);
            key.text = (index + 1).ToString();
            quantityText.fontSize = 48;
            quantityText.rectTransform.anchoredPosition = new Vector2(-36, 30);
            itemImage.preserveAspect = true;
            itemImage.rectTransform.sizeDelta = new Vector2(-48, -58);
        }

        /// <summary>指针进入有物品的槽位时启动悬停计时。</summary>
        /// <param name="eventData">界面事件系统传入的指针信息。</param>
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (item && Cursor.lockState != CursorLockMode.Locked)
                view.BeginHover(this, item);
        }

        /// <summary>指针移出时立即关闭当前槽位的详情。</summary>
        /// <param name="eventData">离开槽位的指针事件。</param>
        public void OnPointerExit(PointerEventData eventData) => view.EndHover(this);

        /// <summary>用管理器中的槽位状态覆盖显示；数量为 0 时清空槽位。</summary>
        /// <param name="slotItem">提供图标和详情的道具配置。</param>
        /// <param name="amount">当前堆叠数量。</param>
        /// <param name="selected">当前槽位是否显示瞄准红框。</param>
        public void RestoreState(ItemSO slotItem, int amount, bool selected)
        {
            if (item != slotItem) view.EndHover(this);
            border.color = selected ? new Color(1f, 0.1f, 0.1f) : Color.white;
            item = amount > 0 ? slotItem : null;
            quantity = item != null ? amount : 0;
            UpdateUI();
        }

        private void UpdateUI()
        {
            if (quantity <= 0)
                item = null;

            bool hasItem = item != null;
            bool hasIcon = hasItem && item.icon != null;
            itemImage.gameObject.SetActive(hasIcon);
            if (hasIcon)
                itemImage.sprite = item.icon;
            quantityText.text = hasItem ? quantity.ToString() : string.Empty;
        }
    }
}
