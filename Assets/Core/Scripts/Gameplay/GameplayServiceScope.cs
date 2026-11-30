using Core.Scripts.Camera;
using Core.Scripts.Character.Interactions;

namespace Core.Scripts.Gameplay
{
    /// <summary>服务作用域不持有 Unity 生命周期，也不提前终止端口的退出回调。</summary>
    public class GameplayServiceScope
    {
        /// <summary>供组件回调同步调用的攻击服务，玩家状态保存在各自的 AttackContext 中。</summary>
        public AttackService Attack { get; } = new();
        /// <summary>供组件回调同步调用的相机服务，轨道与输入状态保存在各自的 CameraContext 中。</summary>
        public CameraService Camera { get; } = new();
    }

    /// <summary>常驻宿主与隔离运行共用的显式服务工厂。</summary>
    public static class GameplayServiceFactory
    {
        /// <summary>创建攻击与相机服务，输入动作和 Unity 资源由组件回调按需创建。</summary>
        public static GameplayServiceScope CreateScope() => new();
    }
}
