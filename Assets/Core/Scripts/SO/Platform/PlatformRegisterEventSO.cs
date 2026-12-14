using System;
using UnityEngine;
using UnityScene = UnityEngine.SceneManagement.Scene;
using Core.Scripts.VoxelPlatform;

namespace Core.Scripts.SO.Platform
{
    /// <summary>向场景常驻的破坏管理器发布平台、跨客户端一致的平台 ID 与所属场景。</summary>
    [CreateAssetMenu(fileName = "PlatformRegisterEvent", menuName = "Events/Platform Register")]
    public class PlatformRegisterEventSO : ScriptableObject
    {
        /// <summary>平台根节点请求加入运行时注册表时触发。</summary>
        public event Action<VoxelPlatformRenderer, int, UnityScene> PlatformRegistrationRequested;

        /// <summary>发布包含平台组件、平台 ID 和实际加载场景的注册请求。</summary>
        public void RaisePlatformRegistration(VoxelPlatformRenderer platform, int platformId, UnityScene scene)
        {
            PlatformRegistrationRequested?.Invoke(platform, platformId, scene);
        }
    }
}
