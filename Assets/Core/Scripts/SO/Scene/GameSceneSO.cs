using System;
using Core.Scripts.Common;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace Core.Scripts.SO.Scene
{
    /// <summary>保存场景资源、场景类型与初始位置。</summary>
    [CreateAssetMenu(fileName = "GameSceneSO", menuName = "GameSceneSO/SceneSO", order = 0)]
    public class GameSceneSO : ScriptableObject {
        // 场景资产的唯一标识：OnValidate 在为空时生成，并作为序列化字段保存在资产中。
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
