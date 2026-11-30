using Core.Scripts.Gameplay;
using Core.Scripts.SO;
using Core.Scripts.VoxelPlatform.Destruction;
using UnityEngine;

namespace Core.Scripts.Character.Interactions
{
    /// <summary>
    /// 准心交互入口：读取攻击输入，沿相机朝向提交射线破坏并返回命中结果。
    /// 光标锁定时鼠标坐标恒定在屏幕中心，射线方向因此取相机朝向。
    /// 组件提供绑定与 Unity 回调，具体执行由攻击服务承担。
    /// </summary>
    [DisallowMultipleComponent]
    public class Attack : MonoBehaviour
    {
        [Header("绑定")]
        [Tooltip("攻击射线起点与朝向，由 GameplayModule 绑定到本地相机；留空时使用自身 Transform。")]
        [SerializeField] private Transform aimSource;

        [Tooltip("玩家根节点，由 GameplayModule 绑定；留空时取所在层级的根节点。")]
        [SerializeField] private Transform playerRoot;


        [Header("事件")]
        // 开局事件由 VoxelPlatformDestructionTrigger 广播，事件不携带载荷。
        [Tooltip("开局事件：收到后允许本实例攻击，停用期间不接收事件。")]
        [SerializeField] private VoidEventSO gameStartEventSO;

        [SerializeField] private VoidEventSO retryEventSO;

        [SerializeField] private DestructionEventSO destructionEventSO;

        private AttackContext context;

        /// <summary>攻击射线的位置与朝向参考，由服务在结算时读取。</summary>
        public Transform AimSource { get => aimSource; set => aimSource = value; }
        /// <summary>攻击所属的玩家根，用于身份判断、距离补偿与排除自身。</summary>
        public Transform PlayerRoot { get => playerRoot; set => playerRoot = value; }
        /// <summary>有效命中后供本地特效和音效订阅的表现事件。</summary>
        public DestructionEventSO DestructionEvent => destructionEventSO;
        /// <summary>允许本实例攻击的开局事件。</summary>
        public VoidEventSO GameStartEvent => gameStartEventSO;
        /// <summary>恢复本实例攻击拒绝状态的重试事件。</summary>
        public VoidEventSO RetryEvent => retryEventSO;

        private AttackContext Context => context ??=
            GameplayServiceManager.ResolveScope().Attack.CreateContext(this);

        /// <summary>检查事件引用并解析射线参考，用于计算射线距离和排除自身。</summary>
        private void Awake()
        {
            ValidateReferences();
            Context.Service.Initialize(Context);
        }

        /// <summary>由 GameplayModule 在组装完成后绑定玩家根与射线参考。</summary>
        /// <param name="targetPlayerRoot">玩家根节点，非空时覆盖序列化值。</param>
        /// <param name="targetAimSource">攻击射线参考，非空时覆盖序列化值。</param>
        public void Bind(Transform targetPlayerRoot, Transform targetAimSource)
        {
            Context.Service.Bind(Context, targetPlayerRoot, targetAimSource);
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
        private void OnEnable() => Context.Service.OnEnable(Context);
        /// <summary>停用时解除事件订阅并释放输入资源。</summary>
        private void OnDisable() => Context.Service.OnDisable(Context);
        /// <summary>检查攻击状态、输入和光标归属，满足条件时执行一次准心破坏。</summary>
        private void Update() => Context.Service.Tick(Context);

        private void OnDestroy()
        {
            // 从未执行过回调的隔离对象没有上下文，销毁时不创建服务或输入。
            if (context == null) return;
            context.Service.OnDestroy(context);
            context = null;
        }

        /// <summary>
        /// 从准心提交射线破坏，并把真实命中点、命中方块中心和破坏数量返回给调用方。
        /// 返回前同步完成本地破坏；网络发送与表现事件由输入流程发布。
        /// </summary>
        public AttackResult AttackFromCrosshair() => Context.Service.AttackFromCrosshair(Context);
    }
}
