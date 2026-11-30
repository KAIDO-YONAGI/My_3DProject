using System;
using System.Collections.Generic;
using Core.Scripts.Camera;
using Core.Scripts.Character.Presentation;
using Core.Scripts.Common;
using Core.Scripts.Networking.Sync;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Core.Scripts.Networking.CharacterPresentation
{
    /// <summary>
    /// 在 PersistentScene 中配置共用角色资源，按网络玩家身份装配客户端表现。
    /// 每个玩家的视觉实例、角色编号、来源 Prefab 和相机组件统一保存在表现状态中。
    /// </summary>
    public class NetworkCharacterManager : YSingleton<NetworkCharacterManager>
    {
        [Header("角色资源")]
        // 下标对应角色编号，本地拥有者从这里取得模型、动画配置和本地相机。
        [Tooltip("每个编号配置一个完整角色 Prefab。单机、本地联机和远程联机共用它，运行时按身份启停组件。")]
        [SerializeField]
        private GameObject[] characters = Array.Empty<GameObject>();

        [Tooltip("服务端生成玩家时写入 SyncVar 的初始角色编号，对应角色资源条目下标。")] [SerializeField, Min(0)]
        private int defaultCharacterId;

        [Header("玩法模块")] [Tooltip("本地玩家装配的玩法模块 Prefab；远程玩家不装配该模块。")] [SerializeField]
        private GameObject gameplayModulePrefab;

        [Header("场景单机角色")] [Tooltip("常驻场景中的单机角色实例。联机时停用，单机时启用。")] [SerializeField]
        private GameObject standalonePlayer;

        [Header("场景单机相机")] [Tooltip("需要随单机模式启停的场景 Camera，直接引用组件。")] [SerializeField]
        private UnityEngine.Camera[] standaloneCameras = Array.Empty<UnityEngine.Camera>();

        [Tooltip("需要随单机模式启停的场景 ThirdPersonCamera。")] [SerializeField]
        private ThirdPersonCamera[] standaloneCameraControllers = Array.Empty<ThirdPersonCamera>();

        [Tooltip("需要随单机模式启停的场景 AudioListener。")] [SerializeField]
        private AudioListener[] standaloneListeners = Array.Empty<AudioListener>();

        // 当前离线模式使用的角色编号，-1 表示场景实例对应的编号尚未记录。
        private int standaloneCharacterId = -1;

        // 以网络玩家为键，统一查询、替换和清理其表现状态。
        private readonly Dictionary<CharacterIdSync, CharacterPresentationState> presentations = new();

        private CharacterPresentationService presentationService;

        // 缓存最近应用的表现模式；null 使首次 Update 执行场景角色和相机配置。
        private bool? networkPresentationMode;

        /// <summary>
        /// 供 CharacterIdSync.OnStartServer 读取的初始角色编号。
        /// 服务器将编号写入 characterId，由 Mirror 同步给客户端。
        /// 客户端根据编号和本地玩家身份，从对应数组装配角色表现。
        /// </summary>
        public int DefaultCharacterId => defaultCharacterId;

        /// <summary>当前单机模式使用的角色实例，角色替换后始终指向新实例。</summary>
        public GameObject StandalonePlayer => standalonePlayer;

        /// <summary>本地玩家装配的玩法模块 Prefab。</summary>
        public GameObject GameplayModulePrefab => gameplayModulePrefab;

        protected override void OnSingletonInitialized()
        {
            ValidateReferences();
            presentationService = new CharacterPresentationService(this, presentations);
        }

        // 角色资源是必填配置：缺失时按下标断言，表现装配流程直接解引用。
        private void ValidateReferences()
        {
            Debug.Assert(characters != null && characters.Length > 0,
                $"{nameof(characters)} 未配置：角色生成与切换都不可用。", this);

            for (int index = 0; index < characters.Length; index++)
            {
                Debug.Assert(characters[index] != null,
                    $"{nameof(characters)}[{index}] 为空：该角色编号不可用。", this);
            }

            Debug.Assert(gameplayModulePrefab != null,
                $"{nameof(gameplayModulePrefab)} 未指定：本地玩家不会装配玩法模块。", this);
            Debug.Assert(standalonePlayer != null,
                $"{nameof(standalonePlayer)} 未配置：单机角色不会随表现模式启停，单机模式没有可玩角色。", this);
            Debug.Assert(standaloneCameras != null,
                $"{nameof(standaloneCameras)} 未配置：单机相机不会随表现模式启停。", this);
            Debug.Assert(standaloneCameraControllers != null,
                $"{nameof(standaloneCameraControllers)} 未配置：单机相机控制器不会随表现模式启停。", this);
            Debug.Assert(standaloneListeners != null,
                $"{nameof(standaloneListeners)} 未配置：单机 AudioListener 不会随表现模式启停。", this);

            for (int index = 0; index < standaloneCameras.Length; index++)
            {
                Debug.Assert(standaloneCameras[index] != null,
                    $"{nameof(standaloneCameras)}[{index}] 为空：该相机不会随表现模式启停。", this);
            }

            for (int index = 0; index < standaloneCameraControllers.Length; index++)
            {
                Debug.Assert(standaloneCameraControllers[index] != null,
                    $"{nameof(standaloneCameraControllers)}[{index}] 为空：该相机控制器不会随表现模式启停。", this);
            }

            for (int index = 0; index < standaloneListeners.Length; index++)
            {
                Debug.Assert(standaloneListeners[index] != null,
                    $"{nameof(standaloneListeners)}[{index}] 为空：该监听器不会随表现模式启停。", this);
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        // 场景加载带入新的单机角色和相机，按当前表现模式统一设置其启用状态。
        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode)
        {
            bool networkMode = IsNetworkPresentationActive();
            networkPresentationMode = networkMode;
            ApplyPresentationMode(networkMode);
        }

        private void Update()
        {
            // 表现模式变化时刷新场景对象，模式稳定期间沿用已配置的状态。
            bool networkMode = IsNetworkPresentationActive();
            if (networkPresentationMode == networkMode)
            {
                return; //状态没变就不往下走
            }

            networkPresentationMode = networkMode;
            ApplyPresentationMode(networkMode);
        }

        /// <summary>检查角色编号是否配置了完整角色 Prefab，供客户端请求和服务器校验使用。</summary>
        public bool IsValidCharacterId(int requestedCharacterId)
        {
            return requestedCharacterId >= 0
                   && requestedCharacterId < characters.Length;
        }

        /// <summary>校验角色条目，返回远程角色表现的 Prefab。</summary>
        public bool TryGetCharacterPrefab(int requestedCharacterId, out GameObject characterPrefab)
        {
            if (IsValidCharacterId(requestedCharacterId))
            {
                characterPrefab = characters[requestedCharacterId];
                return true;
            }

            characterPrefab = null;
            return false;
        }

        /// <summary>由 CharacterIdSync 调用，交给网络表现服务装配角色实例。</summary>
        public void ApplyCharacter(CharacterIdSync player, int requestedCharacterId)
        {
            presentationService.ApplyCharacter(player, requestedCharacterId);
        }

        /// <summary>由 CharacterIdSync 调用，交给网络表现服务清理角色实例。</summary>
        public void RemoveCharacter(CharacterIdSync player)
        {
            presentationService.RemoveCharacter(player);
        }

        /// <summary>
        /// 角色切换的统一入口：联机时把编号提交给本地网络玩家，由服务器校验后经 SyncVar 下发；
        /// 离线时用目标编号的本地 Prefab 替换场景单机角色实例。
        /// 连接已建立但本地玩家尚未生成时输出警告，请求被忽略。
        /// </summary>
        public void RequestCharacter(int requestedCharacterId)
        {
            // 联机时角色表现由网络玩家承担，编号校验和同步交给服务器链路。
            if (TryGetLocalPlayerCharacter(out CharacterIdSync localCharacter))
            {
                localCharacter.SetLocalCharacter(requestedCharacterId);
                return;
            }

            // 离线时角色表现由场景单机角色承担，切换即替换该实例。
            if (IsStandalonePresentationActive)
            {
                ReplaceStandaloneCharacter(requestedCharacterId);
                return;
            }

#if UNITY_EDITOR
            Debug.LogWarning(
                $"本地玩家尚未生成，角色 {requestedCharacterId} 的切换请求已忽略。",
                this);
#endif
        }

        // 当前是否由场景单机角色承担角色表现，连接重试阶段仍为 true。
        private static bool IsStandalonePresentationActive => !IsNetworkPresentationActive();

        // 取本机玩家的角色同步组件；未连接、玩家尚未生成或运行在专用服务器时返回 false。
        private static bool TryGetLocalPlayerCharacter(out CharacterIdSync localCharacter)
        {
            Mirror.NetworkIdentity localPlayer = Mirror.NetworkClient.localPlayer;
            if (localPlayer != null
                && localPlayer.TryGetComponent(out CharacterIdSync characterSync))
            {
                localCharacter = characterSync;
                return true;
            }

            localCharacter = null;
            return false;
        }

        // 离线切换：用目标编号的本地 Prefab 替换场景单机角色实例。
        // 新实例沿用旧实例的世界位置和朝向，并读取视觉组件保存的单机相机引用。
        private void ReplaceStandaloneCharacter(int requestedCharacterId)
        {
            if (!IsValidCharacterId(requestedCharacterId))
            {
#if UNITY_EDITOR
                Debug.LogWarning(
                    $"无法切换单机角色：编号 {requestedCharacterId} 缺少对应的完整角色 Prefab 配置。",
                    this);
#endif
                return;
            }

            GameObject prefab = characters[requestedCharacterId];
            CharacterVisual configuredVisual = prefab.GetComponent<CharacterVisual>();
            string issue = "Prefab 根节点缺少 CharacterVisual";
            if (configuredVisual == null || !configuredVisual.TryValidate(true, out issue))
            {
#if UNITY_EDITOR
                Debug.LogError($"单机角色 {requestedCharacterId} 的资源 {prefab.name} 配置无效：{issue}。", prefab);
#endif
                return;
            }

            // 编号与当前一致时沿用现有实例，避免重复装配重置相机轨道。
            if (standaloneCharacterId == requestedCharacterId)
            {
                return;
            }

            // 旧实例先停用，新旧实例不会同时持有活动的 AudioListener。
            GameObject previous = standalonePlayer;
            Vector3 position = previous.transform.position;
            Quaternion rotation = previous.transform.rotation;
            previous.SetActive(false);

            GameObject characterInstance = Instantiate(prefab, position, rotation);
            // 实例名沿用场景单机角色的命名，层级中可直接辨认当前角色。
            characterInstance.name = "LocalCharacter";
            standalonePlayer = characterInstance;
            standaloneCharacterId = requestedCharacterId;
            // 离线选定的编号成为本机角色，本地网络玩家启动时上报同一个值。
            defaultCharacterId = requestedCharacterId;

            // 相机组件随实例替换更新，后续启停沿用同一份引用。
            CharacterVisual visual = characterInstance.GetComponent<CharacterVisual>();
            standaloneCameras = visual.Cameras;
            standaloneCameraControllers = visual.CameraControllers;
            standaloneListeners = visual.Listeners;

            // 旧实例已无引用，销毁时一并释放它的输入与光标占用。
            Destroy(previous);

            // 单机表现下新实例保持启用，相机、控制器和监听器与实例同步生效。
            SetStandalonePlayerEnabled(true);
            SetStandaloneCameraEnabled(true);
        }

        private static bool IsNetworkPresentationActive()
        {
            // 客户端连接成功或进程采用批处理模式时使用联机表现，连接尝试期间保留单机表现。
            return Mirror.NetworkClient.isConnected || Application.isBatchMode;
        }

        // 联机模式收起场景单机角色和相机，单机模式启用它们。
        private void ApplyPresentationMode(bool networkMode)
        {
            bool standaloneEnabled = !networkMode;
            SetStandalonePlayerEnabled(standaloneEnabled);
            SetStandaloneCameraEnabled(standaloneEnabled);
        }

        // 包含停用对象一起查找，按表现模式切换整个单机角色的激活状态。
        // 角色现由场景序列化引用提供，停用后仍可直接访问，不再执行全局查找。
        private void SetStandalonePlayerEnabled(bool state)
        {
            if (standalonePlayer.activeSelf != state)
            {
                standalonePlayer.SetActive(state);
            }
        }

        // 通过父级 NetworkIdentity 识别网络表现，相机模式切换作用于场景单机组件。
        // 单机组件现由场景显式引用区分，不再扫描场景或查询父级身份。
        private void SetStandaloneCameraEnabled(bool state)
        {
            foreach (UnityEngine.Camera characterCamera in standaloneCameras)
            {
                characterCamera.enabled = state;
            }

            foreach (ThirdPersonCamera cameraController in standaloneCameraControllers)
            {
                cameraController.enabled = state;
            }

            foreach (AudioListener listener in standaloneListeners)
            {
                listener.enabled = state;
            }
        }
    }
}