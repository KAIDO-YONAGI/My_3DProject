using System.Collections.Generic;
using UnityEngine;

namespace Core.Scripts.SO.Item
{
    /// <summary>道具效果的序列化类型，顺序对应详情面板中的属性名称。</summary>
    public enum ItemAttributeType
    {
        Health, MaxHealth, Speed, Damage, Duration, RangeAdd, RangeMultiply
    }

    /// <summary>记录一次属性运算，列表中的位置决定其执行顺序。</summary>
    [System.Serializable]
    public struct ItemAttribute
    {
        public ItemAttributeType type;
        public float value;

        /// <summary>仅正数生效，乘数为一时范围保持不变。</summary>
        public bool Effective => value > 0 && (type != ItemAttributeType.RangeMultiply || value != 1);
    }

    /// <summary>
    /// 道具定义资产：名称、图标、堆叠上限与使用效果。
    /// 运行期资产只读，快捷栏槽位保存对资产本身的引用。
    /// </summary>
    [CreateAssetMenu(fileName = "New Item", menuName = "Data/ItemSO")]
    public class ItemSO : ScriptableObject
    {
        [Header("基本信息")]
        [Tooltip("道具名称；掉落物生成时用作对象名。")]
        public string itemName;

        [Tooltip("道具说明文本。")]
        [TextArea]
        public string itemDescription;

        [Tooltip("界面图标；掉落物图标渲染器也使用本图。")]
        public Sprite icon;

        [Tooltip("单槽堆叠上限；为 1 表示不可堆叠。")]
        public int stackableSize = 1;

        [Header("使用效果")]
        [Tooltip("按顺序结算。持续时间作用于生命上限、移动速度和攻击伤害。")]
        public List<ItemAttribute> attributes = new();
    }
}
