using Core.Scripts.Character.Input;
using UnityEngine;

namespace Core.Scripts.Camera
{
    /// <summary>按相机组件的回调时点处理镜头输入、姿态与资源生命周期。</summary>
    public class CameraService
    {
        /// <summary>提供当前配置与 Transform 的相机组件。</summary>
        private readonly ThirdPersonCamera owner;

        // 输入统一走 Input System；Alt 按住期间由 freeCursorHeld 表示相机把鼠标交还给系统。
        /// <summary>本相机独立的输入读取器，动作表在首次读取时创建。</summary>
        private readonly CharacterInputReader input;
        /// <summary>本相机的轨道角度、世界旋转与相对焦点偏移。</summary>
        private readonly CameraOrbitState orbit;
        /// <summary>本相机的光标锁定状态与全局光标所有权入口。</summary>
        private readonly CameraCursorController cursor;
        /// <summary>本相机的障碍避让器及可复用命中缓冲。</summary>
        private readonly CameraCollisionResolver collision;
        /// <summary>组件是否执行过 Start，用于控制重新启用时的初始化。</summary>
        private bool started;
        /// <summary>相机轨道与光标是否已初始化，暂停时清除。</summary>
        private bool initialized;

        /// <summary>为相机组件建立独立运行状态，输入动作表保持按需创建。</summary>
        public CameraService(ThirdPersonCamera owner)
        {
            this.owner = owner;
            input = new CharacterInputReader();
            orbit = new CameraOrbitState();
            cursor = new CameraCursorController();
            collision = new CameraCollisionResolver();
        }

        /// <summary>记录组件的 Start 状态，并按当前目标初始化轨道与光标。</summary>
        public void Start()
        {
            started = true;
            if (owner.Target == null)
            {
#if UNITY_EDITOR
                Debug.LogWarning($"{owner.name} 的相机没有指定跟随目标。", owner);
#endif
            }

            Initialize();
        }

        /// <summary>组件已执行 Start 时，按当前配置恢复轨道与光标。</summary>
        public void OnEnable()
        {
            if (started)
            {
                Initialize();
            }
        }

        /// <summary>目标有效时，以相机世界姿态建立轨道偏移并应用光标配置。</summary>
        private void Initialize()
        {
            if (owner.Target == null)
            {
                return;
            }

            orbit.Initialize(
                owner.transform.position, owner.transform.rotation, owner.Target.position + owner.TargetOffset);
            cursor.Begin(owner.LockCursor);
            initialized = true;
        }

        /// <summary>在组件 LateUpdate 时点同步处理输入、目标朝向、避让与镜头姿态。</summary>
        public void LateUpdate()
        {
            if (owner.Target == null)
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
            cursor.Tick(input, owner.LockCursor, Application.isFocused);
            ReadOrbitInput();

            float deltaTime = Time.deltaTime;
            if (owner.RotateTarget && input.HasMoveInput())
            {
                owner.Target.rotation = CameraRotationMath.AlignTarget(
                    owner.Target.rotation, orbit.Yaw, owner.TargetRotateSmooth, owner.TargetRotateSpeed,
                    deltaTime);
            }

            UpdateTransform(deltaTime);
        }

        /// <summary>暂停相机并释放活动资源，保留本相机状态。</summary>
        public void OnDisable()
        {
            Suspend();
        }

        /// <summary>交还光标、释放输入，并清除相机初始化状态。</summary>
        private void Suspend()
        {
            cursor.Release();
            input.Dispose();
            initialized = false;
        }

        /// <summary>释放本相机的输入资源。</summary>
        public void OnDestroy()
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
            orbit.ApplyLook(look, owner.Sensitivity, owner.MinPitch, owner.MaxPitch);

            if (!cursor.FreeCursorHeld)
            {
                owner.Distance = Mathf.Clamp(
                    owner.Distance - input.ReadZoom() * owner.ScrollSpeed,
                    owner.MinDistance,
                    owner.MaxDistance);
            }
        }

        /// <summary>推进相对焦点偏移，解析最终候选路径避让并写入相机世界姿态。</summary>
        private void UpdateTransform(float deltaTime)
        {
            Vector3 focus = owner.Target.position + owner.TargetOffset;
            Vector3 candidate = orbit.Advance(
                owner.Distance, owner.MinHeightY - owner.TargetOffset.y, owner.SmoothSpeed, deltaTime);
            Vector3 resolved = collision.Resolve(
                focus, candidate, owner.Target, owner.CollisionRadius, owner.CollisionLayers);
            orbit.CommitOffset(candidate, resolved);
            owner.transform.SetPositionAndRotation(focus + resolved, orbit.WorldRotation);
        }
    }
}
