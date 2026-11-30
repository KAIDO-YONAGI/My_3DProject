using Core.Scripts.Gameplay;
using UnityEngine;

namespace Core.Scripts.Camera
{
    /// <summary>
    /// 独立处理第三人称镜头的环绕、缩放、角色朝向和障碍物避让。
    /// 它只读取跟随目标的位置，不读取 CharacterMotor 的速度，因此角色加减速不会改变镜头距离。
    /// 可配置字段按运行期能否生效分组，结论写在 Header 上（运行时可改 / 运行时不可改），Tooltip 只描述字段作用。
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("目标")]
        // target 通常是挂载 PlayerCharacterController 的角色根节点。
        [Tooltip(
            "相机跟随的目标根节点，通常是挂载 PlayerCharacterController 的网络根。焦点会立即切到新目标、镜头位置随之跳变；切换玩家由 NetworkCharacterManager 通过 SetTarget 完成。")]
        [SerializeField]
        private Transform target;

        // 从角色根节点抬高观察焦点，例如对准胸口或头部。
        [Tooltip("观察焦点相对目标原点的偏移，例如抬高到胸口或头部。")] [SerializeField]
        private Vector3 targetOffset;

        [Header("环绕")]
        // distance 是用户期望距离，碰撞避让只临时缩短实际距离，不改写该值。
        [Tooltip("期望的镜头距离；碰撞避让只临时缩短实际距离，不会改写该值。")]
        [SerializeField]
        private float distance = 4f;

        [Tooltip("用户缩放的最近距离下限。近处障碍避让优先，实际距离允许低于它。")] [SerializeField]
        private float minDistance = 1.5f;

        [Tooltip("用户缩放的最远距离上限；未按住 Alt 时每帧夹取期望距离，不需要等待滚轮输入。")] [SerializeField]
        private float maxDistance = 10f;

        [Tooltip("鼠标灵敏度，乘在 Input System 鼠标增量换算出的角度上。")] [SerializeField]
        private float sensitivity = 2f;

        [Tooltip("滚轮每格的缩放速度。")] [SerializeField]
        private float scrollSpeed = 2f;

        [Tooltip("最低俯角，负值表示向下看；每帧夹取当前俯角。")] [SerializeField]
        private float minPitch = -60f;

        [Tooltip("最高仰角；每帧夹取当前俯角。")] [SerializeField]
        private float maxPitch = 80f;

        // smoothSpeed 同时控制位置偏移和旋转的追随速度。
        [Tooltip("镜头位置偏移与旋转的追随速度，越小越柔和。")] [SerializeField, Min(0.01f)]
        private float smoothSpeed = 10f;

        [Tooltip("初始化及重新启用时是否锁定并隐藏光标；锁定后按 Escape 释放、点击画面重新捕获。关闭该开关不会释放已经锁定的光标，需要按 Escape 或松一次 Alt。")] [SerializeField]
        private bool lockCursor = true;

        [Header("角色朝向")]
        // 开启后，存在移动输入时让角色逐渐朝向镜头的水平朝向。
        [Tooltip("开启后，存在移动输入时让角色朝向镜头的水平朝向。")]
        [SerializeField]
        private bool rotateTarget = true;

        // 指数收敛速率（1/秒）：角差越大单帧转得越多，收尾自然减速，不会在最后一帧把剩余角差一次转完。
        [Tooltip("角色朝向的收敛速率（1/秒）：越大跟得越紧、收尾越快。它决定小角差时的转速，大角差由最大角速度兜住。")] [SerializeField, Min(0f)]
        private float targetRotateSmooth = 15f;

        // 最大角速度（度/秒），与 CharacterMovementSettings.rotationSpeed 对齐，只限制指数收敛在大角差时的峰值。
        [Tooltip("纠正角色朝向的最大角速度（度/秒），与 CharacterMovementSettings.rotationSpeed 对齐；它只限制大角差时的峰值转速，过大时大角差会明显甩头。")]
        [SerializeField, Min(0f)]
        private float targetRotateSpeed = 360f;

        [Header("避让")]
        // minHeightY 防止低俯角时镜头落到角色脚下。
        [Tooltip("镜头相对目标原点的期望最低高度，防止低俯角时镜头落到角色脚下；障碍避让优先，受阻时允许低于它。")]
        [SerializeField]
        private float minHeightY = 2f;

        // collisionRadius 大于零时使用 SphereCast，避免细小障碍穿过镜头中心射线。
        [Tooltip("镜头避让的检测半径，大于 0 时使用 SphereCast；设为 0 关闭避让。")] [SerializeField, Min(0f)]
        private float collisionRadius = 0.2f;

        [Tooltip("参与镜头避让的层，未勾选的层不会阻挡镜头。")] [SerializeField]
        private LayerMask collisionLayers = ~0;

        // 上下文随组件实例保存，停用保留状态，销毁时由创建该上下文的服务释放资源。
        private CameraContext context;

        /// <summary>相机当前跟随的目标根节点。</summary>
        public Transform Target => target;
        /// <summary>观察焦点相对目标原点的偏移。</summary>
        public Vector3 TargetOffset => targetOffset;
        /// <summary>用户期望的镜头距离，由缩放输入同步写回。</summary>
        public float Distance
        {
            get => distance;
            set => distance = value;
        }
        /// <summary>用户缩放距离的下限，碰撞避让允许进一步缩短实际距离。</summary>
        public float MinDistance => minDistance;
        /// <summary>用户缩放距离的上限。</summary>
        public float MaxDistance => maxDistance;
        /// <summary>鼠标视角输入的灵敏度。</summary>
        public float Sensitivity => sensitivity;
        /// <summary>滚轮缩放速度。</summary>
        public float ScrollSpeed => scrollSpeed;
        /// <summary>轨道俯角的下限。</summary>
        public float MinPitch => minPitch;
        /// <summary>轨道俯角的上限。</summary>
        public float MaxPitch => maxPitch;
        /// <summary>镜头位置偏移与世界旋转的追随速率。</summary>
        public float SmoothSpeed => smoothSpeed;
        /// <summary>初始化及重新捕获时采用的光标锁定配置。</summary>
        public bool LockCursor => lockCursor;
        /// <summary>存在移动输入时是否把目标转向轨道水平朝向。</summary>
        public bool RotateTarget => rotateTarget;
        /// <summary>目标朝向纠正的指数收敛速率。</summary>
        public float TargetRotateSmooth => targetRotateSmooth;
        /// <summary>目标朝向纠正的最大角速度。</summary>
        public float TargetRotateSpeed => targetRotateSpeed;
        /// <summary>镜头相对目标原点的期望最低高度。</summary>
        public float MinHeightY => minHeightY;
        /// <summary>镜头障碍避让的球形检测半径。</summary>
        public float CollisionRadius => collisionRadius;
        /// <summary>参与镜头障碍避让的物理层。</summary>
        public LayerMask CollisionLayers => collisionLayers;

        // 仅首次访问定位服务，后续回调使用上下文保存的同一服务引用。
        private CameraContext Context => context ??=
            GameplayServiceManager.ResolveScope().Camera.CreateContext(this);

        private void Start()
        {
            CameraContext current = Context;
            current.Service.Start(current);
        }

        private void OnEnable()
        {
            CameraContext current = Context;
            current.Service.OnEnable(current);
        }

        /// <summary>
        /// 网络模型运行时替换跟随目标，但保留摄像头在本地模型 Prefab 内的层级。
        /// </summary>
        public void SetTarget(Transform newTarget)
        {
            if (newTarget == null)
            {
                return;
            }

            target = newTarget;
        }

        private void LateUpdate()
        {
            CameraContext current = Context;
            current.Service.LateUpdate(current);
        }

        private void OnDisable()
        {
            if (context != null)
            {
                context.Service.OnDisable(context);
            }
        }

        private void OnDestroy()
        {
            if (context != null)
            {
                context.Service.OnDestroy(context);
                context = null;
            }
        }
    }
}
