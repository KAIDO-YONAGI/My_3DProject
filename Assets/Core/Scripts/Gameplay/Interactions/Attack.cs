using Core.Scripts.Character.Input;
using Core.Scripts.Character.Stats;
using Core.Scripts.Common;
using Core.Scripts.Networking.Sync;
using Core.Scripts.SO;
using Core.Scripts.VoxelPlatform.Destruction;
using UnityEngine;

namespace Core.Scripts.Gameplay.Interactions
{
    /// <summary>
    /// 准心交互入口：读取攻击输入，沿相机朝向提交射线破坏并返回命中结果。
    /// 光标锁定时鼠标坐标恒定在屏幕中心，射线方向因此取相机朝向。
    /// 组件持有本实例的输入、拒绝状态与事件订阅，网络身份查询由桥接器承担。
    /// </summary>
    public class Attack : MonoBehaviour
    {
        [Header("绑定")]
        [Tooltip("攻击射线起点与朝向，由 GameplayModule 绑定到本地相机；留空时使用自身 Transform。")]
        [SerializeField] private Transform aimSource;

        [Tooltip("玩家根节点，由 GameplayModule 绑定；留空时取所在层级的根节点。")]
        [SerializeField] private Transform playerRoot;


        [Header("事件")]
        // 开局事件由 ArenaStartTrigger 广播，事件不携带载荷。
        [Tooltip("开局事件：收到后允许本实例攻击，停用期间不接收事件。")]
        [SerializeField] private VoidEventSO gameStartEventSO;

        [SerializeField] private VoidEventSO retryEventSO;

        [SerializeField] private DestructionEventSO destructionEventSO;

        // 输入对象持有 Input System 资源，动作表在首次读取输入时创建。
        private readonly CharacterInputReader input = new();
        /// <summary>本实例的网络身份与本地玩家组件缓存。</summary>
        private readonly AttackSync network = new();
        // 拒绝标志置位期间不读攻击输入，也不发射线；开局事件解除拒绝，重试事件恢复拒绝。
        private bool attackRejected = true;

        /// <summary>检查事件引用并解析射线参考，用于计算射线距离和排除自身。</summary>
        private void Awake()
        {
            ValidateReferences();
            if (playerRoot == null) playerRoot = transform.root;
            if (aimSource == null) aimSource = transform;
            network.Bind(playerRoot);
        }

        /// <summary>由 GameplayModule 在组装完成后绑定玩家根与射线参考。</summary>
        /// <param name="targetPlayerRoot">玩家根节点，非空时覆盖序列化值。</param>
        /// <param name="targetAimSource">攻击射线参考，非空时覆盖序列化值。</param>
        public void Bind(Transform targetPlayerRoot, Transform targetAimSource)
        {
            if (targetPlayerRoot != null) playerRoot = targetPlayerRoot;
            if (targetAimSource != null) aimSource = targetAimSource;
            network.Bind(playerRoot);
        }

        // 必填引用只校验一次：缺失时按字段名断言，订阅点直接解引用。
        /// <summary>断言游戏开始、攻击表现与重试事件引用已配置。</summary>
        private void ValidateReferences()
        {
            Debug.Assert(gameStartEventSO != null,
                $"{nameof(gameStartEventSO)} 未指定：攻击会一直处于拒绝状态。", this);
            Debug.Assert(destructionEventSO != null,
                $"{nameof(destructionEventSO)} 未指定：本地攻击表现事件不会发布。", this);
            Debug.Assert(retryEventSO != null,
                $"{nameof(retryEventSO)} 未指定：重试后不会恢复拒绝状态。", this);
        }

        /// <summary>启用时订阅攻击状态所需的开始与重试事件。</summary>
        private void OnEnable()
        {
            gameStartEventSO.VoidEvent += OnGameStart;
            retryEventSO.VoidEvent += OnGameRetry;
        }

        /// <summary>停用时解除事件订阅并释放输入资源。</summary>
        private void OnDisable()
        {
            gameStartEventSO.VoidEvent -= OnGameStart;
            retryEventSO.VoidEvent -= OnGameRetry;
            // 输入对象持有 Input System 资源，组件停用时释放，避免重复启用后产生多份输入状态。
            input.Dispose();
        }

        /// <summary>检查攻击状态、输入和光标归属，满足条件时同步结算并发布一次攻击。</summary>
        private void Update()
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
            if (result.PlatformId <= 0) return;

            // 真实命中点用于表现，命中方块的位置键用于结算，远端按同一个整数复现。
            AttackRequestPack request = new AttackRequestPack(
                AttackType.Explosion, result.PlatformLocalPosition, result.PlatformLocalBlockKey,
                1, result.Radius, result.PlatformId);
            network.SubmitNetworkAttack(request);
            // 本地表现事件放在攻击回路末尾，供特效和音效订阅。
            destructionEventSO.OnEventRaised(request);
        }

        /// <summary>销毁时释放本实例持有的输入资源。</summary>
        private void OnDestroy() => input.Dispose();

        /// <summary>收到开局事件后允许玩家攻击。</summary>
        private void OnGameStart() => attackRejected = false;
        /// <summary>接收重试事件并暂时拒绝攻击。</summary>
        private void OnGameRetry() => attackRejected = true;

        /// <summary>
        /// 从准心提交射线破坏，并把真实命中点、命中方块位置键和破坏数量返回给调用方。
        /// 返回前同步完成本地破坏；网络发送与表现事件由输入流程发布。
        /// </summary>
        public AttackResult AttackFromCrosshair() =>
            VoxelPlatformDestruction.RequiredInstance.DestroyFromAimWithRangeMultiplier(
                aimSource, playerRoot, StatsManager.RequiredInstance.Stats.AttackRangeMultiplier);
    }
}
