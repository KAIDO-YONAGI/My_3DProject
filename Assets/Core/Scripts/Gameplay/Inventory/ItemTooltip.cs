using System.Text;
using Core.Scripts.SO.Item;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>在快捷栏画布内复用一个黑白灰详情面板，按道具配置顺序显示有效属性。</summary>
    public class ItemTooltip
    {
        private readonly RectTransform canvas;
        private readonly RectTransform panel;
        private readonly Text label;
        private readonly Vector3[] corners = new Vector3[4];
        private static readonly string[] Labels =
            { "生命值", "生命上限", "移动速度", "攻击伤害", "持续时间", "范围倍率", "范围倍率" };

        /// <summary>创建不拦截指针事件的面板和可换行文本。</summary>
        /// <param name="canvas">提供面板父节点和可用显示范围的画布矩形。</param>
        public ItemTooltip(RectTransform canvas)
        {
            this.canvas = canvas;
            var background = new GameObject("ItemDetails", typeof(Image)).GetComponent<Image>();
            background.color = new Color(0.055f, 0.055f, 0.055f, 0.96f);
            // 面板可能与槽位相交，禁用射线响应可避免悬停被面板自身中断。
            background.raycastTarget = false;
            var outline = background.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.gray;
            outline.effectDistance = new Vector2(2, -2);
            panel = background.rectTransform;
            panel.SetParent(canvas, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.up;
            label = new GameObject("Details", typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(panel, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = new Vector2(-40, -32);
            label.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 26);
            label.fontSize = 26;
            label.lineSpacing = 1.15f;
            label.raycastTarget = false;
            Hide();
        }

        /// <summary>隐藏详情并保留控件供下次悬停复用。</summary>
        public void Hide() => panel.gameObject.SetActive(false);

        /// <summary>根据文本高度调整面板并将其限制在画布范围内。</summary>
        /// <param name="slot">提供定位基准的槽位矩形。</param>
        /// <param name="item">本次悬停的道具。</param>
        public void Show(RectTransform slot, ItemSO item)
        {
            Vector2 area = canvas.rect.size;
            float width = Mathf.Min(420, area.x - 24);
            if (!panel.gameObject.activeSelf || panel.sizeDelta.x != width)
            {
                panel.gameObject.SetActive(true);
                // 换行取决于可用宽度，先设置宽度再读取文本布局高度。
                panel.sizeDelta = new Vector2(width, 0);
                label.text = Describe(item);
                panel.sizeDelta = new Vector2(panel.sizeDelta.x, Mathf.Ceil(label.preferredHeight) + 36);
            }
            slot.GetWorldCorners(corners);
            Vector2 origin = canvas.InverseTransformPoint(corners[0]);
            Vector2 size = panel.sizeDelta;
            panel.anchoredPosition = new Vector2(
                Mathf.Clamp(origin.x - canvas.rect.xMin, 12, area.x - size.x - 12),
                Mathf.Clamp(origin.y - canvas.rect.yMax - 14, size.y - area.y + 12, -12));
        }

        /// <summary>将道具信息整理为带运算符和单位的详情文本。</summary>
        /// <param name="item">提供名称、说明和属性顺序的道具配置。</param>
        /// <returns>可由界面文本组件渲染的富文本。</returns>
        public static string Describe(ItemSO item)
        {
            var text = new StringBuilder("<b><size=31>").Append(item.itemName).Append("</size></b>");
            if (!string.IsNullOrEmpty(item.itemDescription))
                text.Append("\n<color=#BBBBBB>").Append(item.itemDescription).Append("</color>");
            // 与使用入口共享有效性判定，避免提示不参与结算的数值。
            foreach (ItemAttribute attribute in item.attributes)
            {
                if (!attribute.Effective) continue;
                text.Append('\n').Append(Labels[(int)attribute.type]).Append("    ");
                if (attribute.type == ItemAttributeType.RangeMultiply) text.Append('×');
                else if (attribute.type != ItemAttributeType.Duration) text.Append('+');
                text.Append(attribute.value.ToString("0.##"));
                if (attribute.type == ItemAttributeType.Duration) text.Append(" 秒");
            }
            if (item is ThrowableItemSO throwable)
            {
                text.Append($"\n最大射程    {throwable.maxRange:0.##} 米");
                text.Append($"\n基础爆炸半径    {throwable.explosionRadius:0.##} 米");
            }
            return text.ToString();
        }
    }
}
