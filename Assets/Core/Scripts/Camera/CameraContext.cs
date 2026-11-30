using Core.Scripts.Character.Input;

namespace Core.Scripts.Camera
{
    /// <summary>保存单个相机组件的输入、轨道、光标和生命周期状态。</summary>
    public class CameraContext
    {
        /// <summary>创建本上下文并处理其回调的相机服务。</summary>
        public readonly CameraService Service;
        /// <summary>提供当前配置与 Transform 的相机组件。</summary>
        public readonly ThirdPersonCamera Owner;

        // 输入统一走 Input System；Alt 按住期间由 freeCursorHeld 表示相机把鼠标交还给系统。
        /// <summary>本相机独立的输入读取器，动作表在首次读取时创建。</summary>
        public readonly CharacterInputReader input = new();
        /// <summary>本相机的轨道角度、世界旋转与相对焦点偏移。</summary>
        public readonly CameraOrbitState orbit = new();
        /// <summary>本相机的光标锁定状态与全局光标所有权入口。</summary>
        public readonly CameraCursorController cursor = new();
        /// <summary>本相机的障碍避让器及可复用命中缓冲。</summary>
        public readonly CameraCollisionResolver collision = new();
        /// <summary>组件是否执行过 Start，用于控制重新启用时的初始化。</summary>
        public bool started;
        /// <summary>相机轨道与光标是否已初始化，暂停时清除。</summary>
        public bool initialized;

        /// <summary>为指定相机组件建立独立运行状态并保存其服务引用。</summary>
        public CameraContext(CameraService service, ThirdPersonCamera owner)
        {
            Service = service;
            Owner = owner;
        }
    }
}
