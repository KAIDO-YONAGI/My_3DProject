using Core.Scripts.SO.Platform;
using Mirror;
using UnityEngine;

namespace Core.Scripts.Networking.Sync
{
    /// <summary>一个攻击组件访问现有网络组件的桥接器，不具备网络身份。</summary>
    public class AttackSync
    {
        // 网络角色根上的身份组件：读取本机输入前据此排除远程角色。
        private NetworkIdentity characterIdentity;
        // 以 Mirror 本地玩家身份为键缓存网络组件，玩家切换时再重新查找。
        private NetworkIdentity cachedLocalPlayer;
        private DestructionSync _destructionSync;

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
            if (Ready()) _destructionSync.CommandAttack(request);
        }

        /// <summary>通过本地玩家的网络组件发送投掷起始状态。</summary>
        /// <param name="launch">包含投掷编号和网络发射时间的轨迹快照。</param>
        public void SubmitLaunch(ProjectileLaunchPack launch)
        {
            if (Ready()) _destructionSync.CommandLaunch(launch);
        }

        /// <summary>根据当前玩家身份刷新发射和命中共用的同步组件缓存。</summary>
        /// <returns>客户端就绪且拥有同步组件时为真。</returns>
        private bool Ready()
        {
            NetworkIdentity localPlayer = NetworkClient.localPlayer;
            if (!NetworkClient.isConnected || localPlayer == null)
            {
                cachedLocalPlayer = null;
                _destructionSync = null;
            }
            else
            {
                // 玩家身份变化时才查找组件；保持与音频请求路径相同的缓存策略。
                if (cachedLocalPlayer != localPlayer)
                {
                    cachedLocalPlayer = localPlayer;
                    _destructionSync = localPlayer.GetComponentInChildren<DestructionSync>(true);
                }
            }
            return _destructionSync != null && _destructionSync.isLocalPlayer && NetworkClient.ready;
        }
    }
}
