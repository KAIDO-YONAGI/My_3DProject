using Core.Scripts.Common;
using Core.Scripts.SO;
using Core.Scripts.VoxelPlatform.Destruction;
using UnityEngine;

namespace Core.Scripts.Character.Interactions
{
    /// <summary>按端口的原回调顺序执行攻击，不持有跨玩家共享的输入状态。</summary>
    public class AttackService
    {
        /// <summary>为攻击组件建立独立的输入、拒绝状态与网络缓存。</summary>
        public AttackContext CreateContext(Attack owner) => new(this, owner);

        /// <summary>解析玩家根与射线参考的留空语义，并缓存玩家根上的网络身份。</summary>
        public void Initialize(AttackContext context)
        {
            Attack owner = context.Owner;
            if (owner.PlayerRoot == null) owner.PlayerRoot = owner.transform.root;
            if (owner.AimSource == null) owner.AimSource = owner.transform;
            context.network.Bind(owner.PlayerRoot);
        }

        /// <summary>由 GameplayModule 提供玩家根与射线参考，非空参数覆盖组件当前绑定。</summary>
        public void Bind(AttackContext context, Transform playerRoot, Transform aimSource)
        {
            if (playerRoot != null) context.Owner.PlayerRoot = playerRoot;
            if (aimSource != null) context.Owner.AimSource = aimSource;
            context.network.Bind(context.Owner.PlayerRoot);
        }

        /// <summary>启用时订阅攻击状态所需的开始与重试事件。</summary>
        public void OnEnable(AttackContext context)
        {
            context.Owner.GameStartEvent.VoidEvent += context.OnGameStart;
            context.Owner.RetryEvent.VoidEvent += context.OnGameRetry;
        }

        /// <summary>停用时解除事件订阅并释放输入资源，拒绝状态保留在实例上下文中。</summary>
        public void OnDisable(AttackContext context)
        {
            context.Owner.GameStartEvent.VoidEvent -= context.OnGameStart;
            context.Owner.RetryEvent.VoidEvent -= context.OnGameRetry;
            // 输入对象持有 Input System 资源，组件停用时释放，避免重复启用后产生多份输入状态。
            context.input.Dispose();
        }

        /// <summary>销毁时释放本实例持有的输入资源。</summary>
        public void OnDestroy(AttackContext context) => context.input.Dispose();

        /// <summary>检查攻击状态、输入和光标归属，满足条件时同步结算并发布一次攻击。</summary>
        public void Tick(AttackContext context)
        {
            // 启用的远程角色组件共享本机输入设备，读取输入前先检查角色归属。
            if (!context.network.IsLocalCharacter()) return;
            // 拒绝标志置位时整段攻击逻辑直接返回。
            if (context.attackRejected) return;
            if (!context.input.AttackPressed) return;
            // 光标未锁定表示正在操作 UI，此时左键属于界面交互，不触发破坏。
            if (Cursor.lockState != CursorLockMode.Locked) return;

            // 本地构造射线并同步提交破坏，返回结果用于构造远端复算载荷。
            AttackResult result = AttackFromCrosshair(context);
            if (!result.HitPoint.HasValue || !result.BlockCenter.HasValue || result.PlatformId <= 0)
                return;

            // 真实命中点用于表现，命中方块中心用于结算，远端按同一份数据复现。
            AttackRequestPack request = new AttackRequestPack(
                AttackType.Explosion, result.PlatformLocalPosition, result.PlatformLocalBlockCenter,
                1, result.Radius, result.PlatformId);
            context.network.SubmitNetworkAttack(request);
            // 本地表现事件放在攻击回路末尾，供特效和音效订阅。
            context.Owner.DestructionEvent.OnEventRaised(request);
        }

        /// <summary>从准心同步提交本地破坏，返回真实命中点、命中方块中心和破坏数量。</summary>
        public AttackResult AttackFromCrosshair(AttackContext context) =>
            VoxelPlatformDestruction.RequiredInstance.DestroyFromAim(
                context.Owner.AimSource, context.Owner.PlayerRoot);
    }
}
