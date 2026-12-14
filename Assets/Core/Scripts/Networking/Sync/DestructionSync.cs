using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.Gameplay.Interactions;
using Core.Scripts.SO.Item;
using Core.Scripts.SO.Platform;
using Core.Scripts.VoxelPlatform.Destruction;
using Mirror;
using UnityEngine;

namespace Core.Scripts.Networking.Sync
{
    /// <summary>转发所属玩家的发射和命中消息，在观察端按投掷编号管理飞行和结算。</summary>
    public class DestructionSync : NetworkBehaviour
    {
        [SerializeField] private DestructionEventSO destructionEvent;
        [SerializeField] private ThrowableItemSO barrel;
        private readonly Dictionary<uint, BarrelFlight> flights = new();
        private readonly HashSet<uint> resolved = new();
        private readonly Queue<uint> recentHits = new();

        /// <summary>校验观察端重现油桶和发布表现通知所需的引用。</summary>
        private void Awake()
        {
            Debug.Assert(barrel && barrel.projectilePrefab, "远端油桶需要飞行预制体。", this);
            Debug.Assert(destructionEvent != null,
                $"{nameof(destructionEvent)} 未指定：远端表现事件不会发布。", this);
        }

        /// <summary>由服务器按可靠通道顺序转发投掷快照。</summary>
        /// <param name="launch">投掷者在出手时生成的参数。</param>
        [Command]
        public void CommandLaunch(ProjectileLaunchPack launch) => RpcLaunch(launch);

        /// <summary>向观察客户端重播飞行，排除已创建本地实例的拥有者。</summary>
        /// <param name="launch">服务器转发的投掷快照。</param>
        [ClientRpc(includeOwner = false)]
        private void RpcLaunch(ProjectileLaunchPack launch) => ReplayLaunch(launch);

        /// <summary>为本玩家尚未命中且未在飞行的编号创建观察端实例。</summary>
        /// <param name="launch">用于按网络时间定位油桶的发射消息。</param>
        private void ReplayLaunch(ProjectileLaunchPack launch)
        {
            if (launch.AttackType != AttackType.BarrelExplosion || resolved.Contains(launch.Id) ||
                flights.ContainsKey(launch.Id)) return;
            var flight = BarrelFlight.Spawn(barrel, launch);
            // 发射包到达时可能已经超过寿命，只登记仍需更新的实例。
            if (flight.isActiveAndEnabled)
            {
                flights.Add(launch.Id, flight);
                flight.TrackRemote(this);
            }
        }

        /// <summary>实例自行超时或卸载时移除索引，保留接收命中消息的能力。</summary>
        /// <param name="id">当前玩家范围内的投掷编号。</param>
        public void ForgetFlight(uint id) => flights.Remove(id);

        /// <summary>客户端停止观察该玩家时回收飞行实例并清空去重记录。</summary>
        public override void OnStopClient()
        {
            // 停用回调会同步移除字典条目，遍历快照可防止迭代失效。
            foreach (BarrelFlight flight in new List<BarrelFlight>(flights.Values))
                if (flight) flight.Retire();
            flights.Clear();
            resolved.Clear();
            recentHits.Clear();
            base.OnStopClient();
        }

        /// <summary>远端客户端结算攻击，并发布攻击表现事件供特效和音效订阅。</summary>
        /// <param name="request">拥有者确认的命中结果。</param>
        [ClientRpc(includeOwner = false)]
        private void RpcRequestAttack(AttackRequestPack request) => ReplayImpact(request);

        /// <summary>按攻击类型复算方块破坏并发布本机表现。</summary>
        /// <param name="request">包含世界接触点和可选平台方块键的命中消息。</param>
        private void ReplayImpact(AttackRequestPack request)
        {
            if (request.AttackType == AttackType.BarrelExplosion)
            {
                // 每个玩家独立保存最近的投掷编号，限制长局内存占用并拦截重复命中。
                if (!resolved.Add(request.ProjectileId)) return;
                recentHits.Enqueue(request.ProjectileId);
                if (recentHits.Count > 256) resolved.Remove(recentHits.Dequeue());
                if (flights.Remove(request.ProjectileId, out BarrelFlight flight) && flight)
                    flight.Retire();
                if (request.HasPlatform)
                    VoxelPlatformDestruction.RequiredInstance.DestroyAtKey(
                        request.PlatformLocalBlockKey, request.Radius, request.PlatformId);
                // 平台可能已被其他玩家破坏，命中包的世界坐标仍能确定声画位置。
                destructionEvent.OnEventRaised(request);
                return;
            }
            // 破坏按命中方块的位置键复算，表现用的是请求里的真实命中点。
            AttackResult result = VoxelPlatformDestruction.RequiredInstance.DestroyAtKey(
                request.PlatformLocalBlockKey, request.Radius, request.PlatformId);
            if (!result.HitPoint.HasValue) return;
            destructionEvent.OnEventRaised(request);
        }

        /// <summary>把本地攻击请求提交到服务器，再转发给该玩家的观察客户端。</summary>
        /// <param name="request">本地结算得到的命中消息。</param>
        [Command]
        public void CommandAttack(AttackRequestPack request)
        {
            RpcRequestAttack(request);
        }
    }
}
