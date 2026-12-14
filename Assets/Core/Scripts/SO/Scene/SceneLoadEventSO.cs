using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.Scripts.SO.Scene
{
    /// <summary>发布场景组加载请求及目标位置和过渡选项。</summary>
    [CreateAssetMenu(fileName = "SceneLoadEventSO", menuName = "Events/SceneLoadEventSO", order = 0)]
    public class SceneLoadEventSO : ScriptableObject
    {
        public event Action<List<GameSceneSO>, Vector3, bool> LoadRequestEvent;
        /// <summary>
        /// 场景加载
        /// </summary>
        /// <param name="scenes">要加载的场景组</param>
        /// <param name="position">传送到新场景的位置</param>
        /// <param name="isToFade">要不要动画过渡</param>
        public void RaiseLoadRequestEvent(List<GameSceneSO> scenes, Vector3 position, bool isToFade)
        {
            LoadRequestEvent?.Invoke(scenes, position, isToFade);
        }
    }
}
