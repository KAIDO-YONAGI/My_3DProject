using Core.Scripts.Common;
using Core.Scripts.SO.Scene;
using UnityEngine;

namespace Core.Scripts.UI
{
    /// <summary>
    /// 可挂接的菜单场景画布屏蔽组件。
    /// 订阅场景加载完成事件：Menu 类场景中屏蔽目标 CanvasGroup
    /// （alpha=0 + 不可交互 + 不拦截射线），非 Menu 场景恢复显示。
    /// 与 <see cref="ICanvasManager"/> 解耦：需要屏蔽的画布对象自行挂接本组件并接好引用即可。
    /// </summary>
    public class MenuSceneCanvasHider : MonoBehaviour
    {
        [Tooltip("要屏蔽的 CanvasGroup 组件（通常挂在本物体上）；留空时本组件不改变任何画布。")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private SceneLoadedEventSO sceneLoadedEvent;

        private void OnEnable()
        {
            sceneLoadedEvent.SceneLoadedEvent += OnSceneLoaded;
        }

        private void OnDisable()
        {
            sceneLoadedEvent.SceneLoadedEvent -= OnSceneLoaded;
        }

        private void OnSceneLoaded(GameSceneSO currentScene)
        {
            if (canvasGroup == null || currentScene == null) return;

            bool visible = currentScene.sceneType != SceneType.Menu;
            canvasGroup.alpha = visible ? 1 : 0;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }
    }
}
