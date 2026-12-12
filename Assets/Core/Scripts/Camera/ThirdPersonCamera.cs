using Core.Scripts.Character.Input;
using UnityEngine;

namespace Core.Scripts.Camera
{
    /// <summary>
    /// 独立处理第三人称镜头的环绕、缩放、角色朝向和障碍物避让。
    /// 它只读取跟随目标的位置与碰撞体包围盒，不读取 CharacterMotor 的速度，因此角色加减速不会改变镜头距离。
    /// 可配置字段按作用分为目标、环绕、角色朝向与避让四组，Header 只写组名，Tooltip 描述字段作用与生效条件。
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("目标")]
        // target 通常是挂载 PlayerCharacterController 的角色根节点。
        [Tooltip(
            "相机跟随的目标根节点，通常是挂载 PlayerCharacterController 的网络根。焦点会立即切到新目标、镜头位置随之跳变；切换玩家由角色表现装配调用 SetTarget 完成。")]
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

        [Tooltip("俯仰角下限，负值为仰视，-90 表示镜头直指正上方；每帧夹取当前俯仰角。")] [SerializeField]
        private float minPitch = -90f;

        [Tooltip("俯仰角上限，正值为俯视；每帧夹取当前俯仰角。")] [SerializeField]
        private float maxPitch = 80f;

        // 仰视升高起点在脚部平面与观察焦点之间的比例，0 取脚部平面，1 取焦点。
        [Tooltip("仰视升高起点的比例：0 取玩家碰撞体底面，1 取观察焦点；仰视到竖直时镜头升到碰撞体顶部。")]
        [SerializeField, Range(0f, 1f)]
        private float lookUpBase01 = 1f;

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
        // collisionRadius 大于零时使用 SphereCast，避免细小障碍穿过镜头中心射线。
        [Tooltip("镜头避让的检测半径，大于 0 时使用 SphereCast；设为 0 关闭避让。")] [SerializeField, Min(0f)]
        private float collisionRadius = 0.2f;

        [Tooltip("参与镜头避让的层，未勾选的层不会阻挡镜头。")] [SerializeField]
        private LayerMask collisionLayers = ~0;

        /// <summary>本相机独立的输入读取器，动作表在首次读取时创建。</summary>
        private readonly CharacterInputReader input = new();
        /// <summary>本相机的轨道角度、世界旋转与相对焦点偏移。</summary>
        private readonly CameraOrbitState orbit = new();
        /// <summary>本相机的光标锁定状态与全局光标所有权入口。</summary>
        private readonly CameraCursorController cursor = new();
        /// <summary>本相机的障碍避让器及可复用命中缓冲。</summary>
        private readonly CameraCollisionResolver collision = new();
        /// <summary>
        /// 跟随目标根节点上的碰撞体，用作脚部水平面的基准。
        /// 目标没有碰撞体时不做高度限位。
        /// </summary>
        private Collider bodyCollider;
        /// <summary>组件是否执行过 Start，用于控制重新启用时的初始化。</summary>
        private bool started;
        /// <summary>相机轨道与光标是否已初始化，暂停时清除。</summary>
        private bool initialized;

        /// <summary>记录组件的 Start 状态，并按当前目标初始化轨道与光标。</summary>
        private void Start()
        {
            started = true;
            if (target == null)
            {
#if UNITY_EDITOR
                Debug.LogWarning($"{name} 的相机没有指定跟随目标。", this);
#endif
            }

            Initialize();
        }

        /// <summary>组件已执行 Start 时，按当前配置恢复轨道与光标。</summary>
        private void OnEnable()
        {
            if (started)
            {
                Initialize();
            }
        }

        /// <summary>目标有效时，以相机世界姿态建立轨道偏移并应用光标配置。</summary>
        private void Initialize()
        {
            if (target == null)
            {
                return;
            }

            bodyCollider = target.GetComponent<Collider>();
            orbit.Initialize(transform.position, transform.rotation, target.position + targetOffset);
            cursor.Begin(lockCursor);
            initialized = true;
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
            bodyCollider = newTarget.GetComponent<Collider>();
        }

        /// <summary>在角色完成 Update 位移后同步处理输入、目标朝向、避让与镜头姿态。</summary>
        private void LateUpdate()
        {
            if (target == null)
            {
                if (initialized)
                {
                    Suspend();
                }

                return;
            }

            if (!initialized)
            {
                Initialize();
            }

            // 角色完成 Update 位移后再计算镜头，保证焦点使用本帧最终位置。
            cursor.Tick(input, lockCursor, Application.isFocused);
            ReadOrbitInput();

            float deltaTime = Time.deltaTime;
            if (rotateTarget && input.HasMoveInput())
            {
                target.rotation = CameraRotationMath.AlignTarget(
                    target.rotation, orbit.Yaw, targetRotateSmooth, targetRotateSpeed, deltaTime);
            }

            UpdateTransform(deltaTime);
        }

        /// <summary>暂停相机并释放活动资源，保留本相机状态。</summary>
        private void OnDisable() => Suspend();

        /// <summary>交还光标、释放输入，并清除相机初始化状态。</summary>
        private void Suspend()
        {
            cursor.Release();
            input.Dispose();
            initialized = false;
        }

        /// <summary>释放本相机的输入资源。</summary>
        private void OnDestroy()
        {
            // 生成的包装类在终结时会断言动作表仍然启用，必须显式释放输入资源。
            input.Dispose();
        }

        /// <summary>按光标状态读取视角与缩放输入，并同步写回期望距离。</summary>
        private void ReadOrbitInput()
        {
            // Alt 按住期间相机完全不响应鼠标：转动和缩放都让给 UI 或编辑器。
            Vector2 look = cursor.IsLocked && !cursor.FreeCursorHeld && !cursor.SkipLookThisFrame
                ? input.ReadLook()
                : Vector2.zero;
            orbit.ApplyLook(look, sensitivity, minPitch, maxPitch);

            if (!cursor.FreeCursorHeld)
            {
                distance = Mathf.Clamp(distance - input.ReadZoom() * scrollSpeed, minDistance, maxDistance);
            }
        }

        /// <summary>推进相对焦点偏移，解析最终候选路径避让并写入相机世界姿态。</summary>
        private void UpdateTransform(float deltaTime)
        {
            Vector3 focus = target.position + targetOffset;
            float minOffsetY = float.NegativeInfinity;
            float maxOffsetY = float.PositiveInfinity;
            if (bodyCollider != null)
            {
                // 脚部平面取玩家碰撞体底面，仰视升高的上限取碰撞体顶部。
                Bounds body = bodyCollider.bounds;
                minOffsetY = body.min.y - focus.y;
                maxOffsetY = body.max.y - focus.y;
            }

            Vector3 candidate = orbit.Advance(
                distance, minOffsetY, maxOffsetY, lookUpBase01, smoothSpeed, deltaTime);
            Vector3 resolved = collision.Resolve(focus, candidate, target, collisionRadius, collisionLayers);
            orbit.CommitOffset(candidate, resolved);
            transform.SetPositionAndRotation(focus + resolved, orbit.WorldRotation);
        }
    }
}
