using Core.Scripts.Networking.Sync;
using Core.Scripts.SO;
using Mirror;
using UnityEngine;

namespace Core.Scripts.Character.Interactions
{
    /// <summary>一个攻击上下文访问现有网络组件的桥接器，不具备网络身份。</summary>
    public class AttackNetworkBridge
    {
        // 网络角色根上的身份组件：读取本机输入前据此排除远程角色。
        private NetworkIdentity characterIdentity;
        // 以 Mirror 本地玩家身份为键缓存网络组件，玩家切换时再重新查找。
        private NetworkIdentity cachedLocalPlayer;
        private NetworkDestructionManager networkDestructionManager;

        /// <summary>缓存玩家根上的网络身份，用于攻击输入的角色归属判断。</summary>
        public void Bind(Transform playerRoot)
        {
            characterIdentity = playerRoot.GetComponent<NetworkIdentity>();
        }

        // 本地角色指本机控制的那一个：单机模式全部算本地，联机只认本机拥有的网络根。
        public bool IsLocalCharacter() => !NetworkClient.isConnected
            || (characterIdentity != null && characterIdentity.isLocalPlayer);

        /// <summary>按本地玩家身份刷新网络组件缓存，并在联机 Ready 后提交攻击命令。</summary>
        public void SubmitNetworkAttack(AttackRequestPack request)
        {
            NetworkIdentity localPlayer = NetworkClient.localPlayer;
            if (!NetworkClient.isConnected || localPlayer == null)
            {
                cachedLocalPlayer = null;
                networkDestructionManager = null;
            }
            else
            {
                // 玩家身份变化时才查找组件；保持与音频请求路径相同的缓存策略。
                if (cachedLocalPlayer != localPlayer)
                {
                    cachedLocalPlayer = localPlayer;
                    networkDestructionManager = localPlayer.GetComponentInChildren<NetworkDestructionManager>(true);
                }

                if (networkDestructionManager != null && networkDestructionManager.isLocalPlayer && NetworkClient.ready)
                    networkDestructionManager.CommandAttack(request);
            }
        }
    }
}
