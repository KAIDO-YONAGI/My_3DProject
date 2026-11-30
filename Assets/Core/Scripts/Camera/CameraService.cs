using System.Collections.Generic;
using UnityEngine;

namespace Core.Scripts.Camera
{
    /// <summary>按相机组件的回调时点处理镜头输入、姿态与资源生命周期。</summary>
    public class CameraService
    {
        // 登记本服务创建且尚未销毁的组件上下文，组件停用期间继续保留。
        private readonly HashSet<CameraContext> contexts = new();

        /// <summary>为相机组件创建并登记独立上下文，输入动作表保持按需创建。</summary>
        public CameraContext CreateContext(ThirdPersonCamera owner)
        {
            CameraContext context = new(this, owner);
            contexts.Add(context);
            return context;
        }

        /// <summary>记录组件的 Start 状态，并按当前目标初始化轨道与光标。</summary>
        public void Start(CameraContext context)
        {
            context.started = true;
            ThirdPersonCamera owner = context.Owner;
            if (owner.Target == null)
            {
#if UNITY_EDITOR
                Debug.LogWarning($"{owner.name} 的相机没有指定跟随目标。", owner);
#endif
            }

            Initialize(context);
        }

        /// <summary>组件已执行 Start 时，按当前配置恢复轨道与光标。</summary>
        public void OnEnable(CameraContext context)
        {
            if (context.started)
            {
                Initialize(context);
            }
        }

        /// <summary>目标有效时，以相机世界姿态建立轨道偏移并应用光标配置。</summary>
        private static void Initialize(CameraContext context)
        {
            ThirdPersonCamera owner = context.Owner;
            if (owner.Target == null)
            {
                return;
            }

            context.orbit.Initialize(
                owner.transform.position, owner.transform.rotation, owner.Target.position + owner.TargetOffset);
            context.cursor.Begin(owner.LockCursor);
            context.initialized = true;
        }

        /// <summary>在组件 LateUpdate 时点同步处理输入、目标朝向、避让与镜头姿态。</summary>
        public void LateUpdate(CameraContext context)
        {
            ThirdPersonCamera owner = context.Owner;
            if (owner.Target == null)
            {
                if (context.initialized)
                {
                    Suspend(context);
                }

                return;
            }

            if (!context.initialized)
            {
                Initialize(context);
            }

            // 角色完成 Update 位移后再计算镜头，保证焦点使用本帧最终位置。
            context.cursor.Tick(context.input, owner.LockCursor, Application.isFocused);
            ReadOrbitInput(context);

            float deltaTime = Time.deltaTime;
            if (owner.RotateTarget && context.input.HasMoveInput())
            {
                owner.Target.rotation = CameraRotationMath.AlignTarget(
                    owner.Target.rotation, context.orbit.Yaw, owner.TargetRotateSmooth, owner.TargetRotateSpeed,
                    deltaTime);
            }

            UpdateTransform(context, deltaTime);
        }

        /// <summary>暂停相机并释放活动资源，保留组件上下文。</summary>
        public void OnDisable(CameraContext context)
        {
            Suspend(context);
        }

        /// <summary>交还光标、释放输入，并清除相机初始化状态。</summary>
        private static void Suspend(CameraContext context)
        {
            context.cursor.Release();
            context.input.Dispose();
            context.initialized = false;
        }

        /// <summary>释放组件输入并移除本服务中的上下文登记。</summary>
        public void OnDestroy(CameraContext context)
        {
            // 生成的包装类在终结时会断言动作表仍然启用，必须显式释放输入资源。
            context.input.Dispose();
            contexts.Remove(context);
        }

        /// <summary>按光标状态读取视角与缩放输入，并同步写回期望距离。</summary>
        private static void ReadOrbitInput(CameraContext context)
        {
            ThirdPersonCamera owner = context.Owner;
            // Alt 按住期间相机完全不响应鼠标：转动和缩放都让给 UI 或编辑器。
            Vector2 look = context.cursor.IsLocked && !context.cursor.FreeCursorHeld && !context.cursor.SkipLookThisFrame
                ? context.input.ReadLook()
                : Vector2.zero;
            context.orbit.ApplyLook(look, owner.Sensitivity, owner.MinPitch, owner.MaxPitch);

            if (!context.cursor.FreeCursorHeld)
            {
                owner.Distance = Mathf.Clamp(
                    owner.Distance - context.input.ReadZoom() * owner.ScrollSpeed,
                    owner.MinDistance,
                    owner.MaxDistance);
            }
        }

        /// <summary>推进相对焦点偏移，解析最终候选路径避让并写入相机世界姿态。</summary>
        private static void UpdateTransform(CameraContext context, float deltaTime)
        {
            ThirdPersonCamera owner = context.Owner;
            Vector3 focus = owner.Target.position + owner.TargetOffset;
            Vector3 candidate = context.orbit.Advance(
                owner.Distance, owner.MinHeightY - owner.TargetOffset.y, owner.SmoothSpeed, deltaTime);
            Vector3 resolved = context.collision.Resolve(
                focus, candidate, owner.Target, owner.CollisionRadius, owner.CollisionLayers);
            context.orbit.CommitOffset(candidate, resolved);
            owner.transform.SetPositionAndRotation(focus + resolved, context.orbit.WorldRotation);
        }
    }
}
