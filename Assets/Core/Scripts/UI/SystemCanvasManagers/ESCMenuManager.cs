using Core.Scripts.Common;
using Core.Scripts.Scene;
using Core.Scripts.SO.Scene;
using Core.Scripts.SO.UI;
using UnityEngine;

namespace Core.Scripts.UI.SystemCanvasManagers
{
    /// <summary>响应 ESC 面板事件并在场景加载完成时复位面板显示状态。</summary>
    public class ESCMenuManager : MonoBehaviour, ICanvasManager
    {
        [SerializeField] private CanvasGroup ESCGroup;
        [SerializeField] private ToggleCanvasEventSO toggleESCEvent;
        [SerializeField] private SceneLoadedEventSO sceneLoadedEvent;

        public ToggleCanvasEventSO ToggleCanvasEvent => toggleESCEvent;
        public SceneLoadedEventSO SceneLoadedEvent => sceneLoadedEvent;

        private GameSceneSO _currentScene;

        private void Awake()
        {
            ValidateReferences();
        }

        // 必填引用只校验一次：缺失时按字段名断言，订阅与开关流程直接解引用。
        private void ValidateReferences()
        {
            Debug.Assert(ESCGroup != null,
                $"{nameof(ESCGroup)} 未指定：画布显隐无法生效。", this);
            Debug.Assert(toggleESCEvent != null,
                $"{nameof(toggleESCEvent)} 未指定：收不到开关指令。", this);
            Debug.Assert(sceneLoadedEvent != null,
                $"{nameof(sceneLoadedEvent)} 未指定：切场景时不会自动关闭。", this);
        }

        private void OnEnable()
        {
            toggleESCEvent.toggleCanvasEvent += OnESC;
            sceneLoadedEvent.SceneLoadedEvent += OnSceneLoaded;
        }

        private void OnDisable()
        {
            toggleESCEvent.toggleCanvasEvent -= OnESC;
            sceneLoadedEvent.SceneLoadedEvent -= OnSceneLoaded;
        }

        private void OnSceneLoaded(GameSceneSO sceneLoaded)
        {
            _currentScene = sceneLoaded;
            OnESC(false);
        }

        private void OnESC(bool state)
        {
            // _currentScene 为 null 表示首次场景加载完成事件尚未到达，此时不响应 ESC 开关。
            if (_currentScene == null || _currentScene.sceneType == SceneType.Menu) return;
            if (state)
            {
                TimeManager.RequiredInstance.PauseGame();
            }
            else
            {
                TimeManager.RequiredInstance.ResumeGame();
            }

            ((ICanvasManager)this).SetCanvaState(ESCGroup, CanvasToToggle.ESC, state);
        }
    }
}
