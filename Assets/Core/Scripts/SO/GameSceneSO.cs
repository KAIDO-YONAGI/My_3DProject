using System;
using Core.Scripts.Common;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace Core.Scripts.SO
{
    /// <summary>保存场景资源、场景类型、初始位置及用于存档匹配的稳定标识。</summary>
    [CreateAssetMenu(fileName = "GameSceneSO", menuName = "GameSceneSO/SceneSO", order = 0)]
    public class GameSceneSO : ScriptableObject {
        // 注意：这不是存档键。ID 由 OnValidate 生成且不落盘，跨会话/打包会变，不要用它索引存档。
        public string ID;

#if UNITY_EDITOR
        [Tooltip("拖入场景文件（.unity），保存时自动同步到 sceneName")]
        public SceneAsset sceneAsset;
#endif

        [Tooltip("运行时实际加载的场景名。编辑器下由 sceneAsset 自动同步，一般无需手动修改")]
        public string sceneName;

        public SceneType sceneType;
        public Vector3 initialPosition;
        

        void OnValidate()
        {
            if (string.IsNullOrEmpty(ID))
                ID = Guid.NewGuid().ToString();

#if UNITY_EDITOR
            if (sceneAsset != null)
            {
                string assetName = sceneAsset.name;
                if (assetName != sceneName)
                    sceneName = assetName;
            }
#endif
        }
    }
}
