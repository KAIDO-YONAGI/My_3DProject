using Core.Scripts.Character.Input;
using Core.Scripts.Common;
using Core.Scripts.SO;
using Core.Scripts.VoxelPlatform.Destruction;
using UnityEngine;

namespace Core.Scripts.Character.Interactions
{
    /// <summary>持有单个攻击组件的运行状态，按组件回调顺序执行攻击并管理输入与事件订阅。</summary>
    public class AttackService
    {
        /// <summary>提供本实例绑定与事件引用的组件。</summary>
        private readonly Attack owner;
        // 输入对象持有 Input System 资源，动作表在首次读取输入时创建。
        private readonly CharacterInputReader input = new();
        /// <summary>本实例的网络身份与本地玩家组件缓存。</summary>
        private readonly AttackNetworkBridge network = new();
        // 拒绝标志置位期间不读攻击输入，也不发射线；开局事件解除拒绝，重试事件恢复拒绝。
        private bool attackRejected = true;

        /// <summary>关联攻击组件并建立独立状态，输入动作、平台查询和光标操作仍在各自回调时点执行。</summary>
        public AttackService(Attack owner)
        {
            this.owner = owner;
        }

        /// <summary>解析玩家根与射线参考的留空语义，并缓存玩家根上的网络身份。</summary>
        public void Initialize()
        {
            if (owner.PlayerRoot == null) owner.PlayerRoot = owner.transform.root;
            if (owner.AimSource == null) owner.AimSource = owner.transform;
            network.Bind(owner.PlayerRoot);
        }

        /// <summary>由 GameplayModule 提供玩家根与射线参考，非空参数覆盖组件当前绑定。</summary>
        public void Bind(Transform playerRoot, Transform aimSource)
        {
            if (playerRoot != null) owner.PlayerRoot = playerRoot;
            if (aimSource != null) owner.AimSource = aimSource;
            network.Bind(owner.PlayerRoot);
        }

        /// <summary>启用时订阅攻击状态所需的开始与重试事件。</summary>
        public void OnEnable()
        {
            owner.GameStartEvent.VoidEvent += OnGameStart;
            owner.RetryEvent.VoidEvent += OnGameRetry;
        }

        /// <summary>停用时解除事件订阅并释放输入资源，拒绝状态保留在本实例服务中。</summary>
        public void OnDisable()
        {
            owner.GameStartEvent.VoidEvent -= OnGameStart;
            owner.RetryEvent.VoidEvent -= OnGameRetry;
            // 输入对象持有 Input System 资源，组件停用时释放，避免重复启用后产生多份输入状态。
            input.Dispose();
        }

        /// <summary>销毁时释放本实例持有的输入资源。</summary>
        public void OnDestroy() => input.Dispose();

        /// <summary>收到开局事件后允许玩家攻击。</summary>
        private void OnGameStart() => attackRejected = false;
        /// <summary>接收重试事件并暂时拒绝攻击。</summary>
        private void OnGameRetry() => attackRejected = true;

        /// <summary>检查攻击状态、输入和光标归属，满足条件时同步结算并发布一次攻击。</summary>
        public void Tick()
        {
            // 启用的远程角色组件共享本机输入设备，读取输入前先检查角色归属。
            if (!network.IsLocalCharacter()) return;
            // 拒绝标志置位时整段攻击逻辑直接返回。
            if (attackRejected) return;
            if (!input.AttackPressed) return;
            // 光标未锁定表示正在操作 UI，此时左键属于界面交互，不触发破坏。
            if (Cursor.lockState != CursorLockMode.Locked) return;

            // 本地构造射线并同步提交破坏，返回结果用于构造远端复算载荷。
            AttackResult result = AttackFromCrosshair();
            if (!result.HitPoint.HasValue || !result.BlockCenter.HasValue || result.PlatformId <= 0)
                return;

            // 真实命中点用于表现，命中方块中心用于结算，远端按同一份数据复现。
            AttackRequestPack request = new AttackRequestPack(
                AttackType.Explosion, result.PlatformLocalPosition, result.PlatformLocalBlockCenter,
                1, result.Radius, result.PlatformId);
            network.SubmitNetworkAttack(request);
            // 本地表现事件放在攻击回路末尾，供特效和音效订阅。
            owner.DestructionEvent.OnEventRaised(request);
        }

        /// <summary>从准心同步提交本地破坏，返回真实命中点、命中方块中心和破坏数量。</summary>
        public AttackResult AttackFromCrosshair() =>
            VoxelPlatformDestruction.RequiredInstance.DestroyFromAim(
                owner.AimSource, owner.PlayerRoot);
    }
}
