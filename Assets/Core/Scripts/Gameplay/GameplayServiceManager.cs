using Core.Scripts.Common;

namespace Core.Scripts.Gameplay
{
    /// <summary>常驻玩法服务的装配宿主，组件仍在原 Unity 回调时点调用服务。</summary>
    public class GameplayServiceManager : YSingleton<GameplayServiceManager>
    {
        private readonly GameplayServiceScope scope = GameplayServiceFactory.CreateScope();

        /// <summary>返回常驻宿主的服务作用域；单场景与隔离组件使用同一工厂创建独立作用域。</summary>
        public static GameplayServiceScope ResolveScope()
        {
            // 直接运行单场景及隔离组件测试不加载常驻层，显式工厂提供相同实现的独立作用域。
            GameplayServiceManager manager = Instance;
            return manager != null ? manager.scope : GameplayServiceFactory.CreateScope();
        }
    }
}
