using System;
using Core.Scripts.Common;
using UnityEngine;

namespace Core.Scripts.SO.UI
{
// 创建后登记到 UIManager 的 toggleCanvasEvents 列表才能由 UIManager 主动开关；
// 需要按键切换时，再把画布类型加入 inputBindings。
    /// <summary>为指定画布提供开关请求和焦点层级刷新事件。</summary>
    [CreateAssetMenu(fileName = "ToggleCanvasEventSO", menuName = "Events/ToggleCanvasEventSO", order = 0)]
    public class ToggleCanvasEventSO : ScriptableObject
    {
        public event Action<bool> toggleCanvasEvent;
        /// <summary>
        /// 画布焦点事件：请求订阅方按当前打开顺序刷新 sortingOrder。
        /// 与 toggleCanvasEvent 分离，避免复用开关语义来传达置顶与降级。
        /// </summary>
        public event Action focusEvent;
        public CanvasToToggle canvasToToggle;
        public void RaiseToggleCanvasEvent(bool state)
        {
            toggleCanvasEvent?.Invoke(state);
        }
        public void RaiseFocusEvent()
        {
            focusEvent?.Invoke();
        }
    }
}
