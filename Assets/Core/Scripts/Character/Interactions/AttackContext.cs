using Core.Scripts.Character.Input;

namespace Core.Scripts.Character.Interactions
{
    /// <summary>一个攻击端口的输入、拒绝状态与网络访问状态。</summary>
    public class AttackContext
    {
        /// <summary>处理本实例回调的攻击服务，宿主退出后仍用于释放资源。</summary>
        public readonly AttackService Service;
        /// <summary>提供本实例绑定与事件引用的组件。</summary>
        public readonly Attack Owner;
        // 输入对象持有 Input System 资源，动作表在首次读取输入时创建。
        public readonly CharacterInputReader input = new();
        /// <summary>本实例的网络身份与本地玩家组件缓存。</summary>
        public readonly AttackNetworkBridge network = new();
        // 拒绝标志置位期间不读攻击输入，也不发射线；开局事件解除拒绝，重试事件恢复拒绝。
        public bool attackRejected = true;

        /// <summary>关联组件与服务，输入动作、平台查询和光标操作仍在各自回调时点执行。</summary>
        public AttackContext(AttackService service, Attack owner)
        {
            Service = service;
            Owner = owner;
        }

        /// <summary>收到开局事件后允许玩家攻击。</summary>
        public void OnGameStart() => attackRejected = false;
        /// <summary>接收重试事件并暂时拒绝攻击。</summary>
        public void OnGameRetry() => attackRejected = true;
    }
}
