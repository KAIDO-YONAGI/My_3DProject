using Core.Scripts.Networking.Sync;
using Core.Scripts.SO.Item;
using Core.Scripts.SO.Platform;
using Core.Scripts.VoxelPlatform.Destruction;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Core.Scripts.Gameplay.Interactions
{
    /// <summary>驱动单个油桶的飞行和横滚。投掷者判定首次接触，观察者按网络时间重现运动。</summary>
    public class BarrelFlight : MonoBehaviour
    {
        private static RaycastHit[] contacts = new RaycastHit[16];
        private ProjectileLaunchPack launch;
        private CapsuleCollider shape;
        private Transform owner;
        private AttackSync network;
        private DestructionEventSO destruction;
        private float radius;
        private float elapsed;
        private bool finished;
        private DestructionSync remote;

        /// <summary>登记负责此油桶的同步组件，便于超时后移除远端索引。</summary>
        /// <param name="source">投掷者网络身份对应的同步组件。</param>
        public void TrackRemote(DestructionSync source) => remote = source;

        /// <summary>从发射快照创建本地或远端飞行实例。</summary>
        /// <param name="item">提供模型和触发器的投掷配置。</param>
        /// <param name="pack">固定本次轨迹和发射时间的消息。</param>
        /// <param name="thrower">本地投掷者根节点，用于排除自身碰撞。</param>
        /// <param name="sync">本地命中发送端，远端重播传空。</param>
        /// <param name="feedback">本地命中时通知音效和粒子的事件。</param>
        /// <param name="range">投出时计入倍率的破坏半径，单位为米。</param>
        /// <returns>飞行控制器，过期的远端实例处于停用状态。</returns>
        public static BarrelFlight Spawn(ThrowableItemSO item, ProjectileLaunchPack pack,
            Transform thrower = null, AttackSync sync = null, DestructionEventSO feedback = null, float range = 0)
        {
            CapsuleCollider capsule = Instantiate(item.projectilePrefab, pack.Origin, Quaternion.identity);
            var flight = capsule.gameObject.AddComponent<BarrelFlight>();
            flight.launch = pack;
            flight.shape = capsule;
            flight.owner = thrower;
            flight.network = sync;
            flight.destruction = feedback;
            flight.radius = range;
            // 观察者的场景进度可能不同，碰撞只能由投掷者判定。
            capsule.enabled = sync != null;
            if (!capsule.enabled) flight.UpdateRemote();
            return flight;
        }

        /// <summary>监听场景卸载，限制飞行实例的存活范围。</summary>
        private void OnEnable() => SceneManager.sceneUnloaded += SceneUnloaded;

        /// <summary>解除场景监听并删除观察端的飞行记录。</summary>
        private void OnDisable()
        {
            SceneManager.sceneUnloaded -= SceneUnloaded;
            if (remote) remote.ForgetFlight(launch.Id);
        }

        /// <summary>场景卸载时结束飞行，防止油桶进入下一局。</summary>
        /// <param name="scene">Unity 通知的卸载场景。</param>
        private void SceneUnloaded(UnityEngine.SceneManagement.Scene scene) => Retire();

        /// <summary>立即停用实例，避免延迟销毁期间再次结算。</summary>
        public void Retire()
        {
            if (finished) return;
            finished = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>按渲染帧刷新无需本地物理判定的远端实例。</summary>
        private void Update()
        {
            if (network == null) UpdateRemote();
        }

        /// <summary>用双方共享的网络时钟补偿发射包传输耗时。</summary>
        private void UpdateRemote()
        {
            elapsed = Mathf.Max(0f, (float)(NetworkTime.time - launch.LaunchTime));
            if (elapsed >= launch.Lifetime) Retire();
            else Move();
        }

        /// <summary>以累计飞行时间计算位置和绕油桶纵轴的转角，消除逐帧累加误差。</summary>
        private void Move()
        {
            transform.SetPositionAndRotation(launch.Position(elapsed),
                Quaternion.AngleAxis(launch.RollSpeed * elapsed, Vector3.up));
        }

        /// <summary>按物理步推进本地油桶，角色失效或飞行超时时静默回收。</summary>
        private void FixedUpdate()
        {
            if (finished || network == null) return;
            if (!owner || !network.IsLocalCharacter())
            {
                Retire();
                return;
            }
            float next = Mathf.Min(elapsed + Time.fixedDeltaTime, launch.Lifetime);
            // 高速飞行可能在一个物理步内越过整个平台，移动前检查整段路径。
            if (Sweep(shape, owner, launch.Position(elapsed), launch.Position(next), out RaycastHit hit))
            {
                Impact(hit.collider, hit.point);
                return;
            }
            elapsed = next;
            if (elapsed >= launch.Lifetime) Retire();
            else Move();
        }

        /// <summary>沿轨迹段扫掠纵轴为 Y 的胶囊，供预览和实际飞行共用。</summary>
        /// <param name="capsule">提供油桶高度和半径的居中胶囊。</param>
        /// <param name="thrower">需要排除的投掷者层级根节点。</param>
        /// <param name="start">本段起点的世界坐标。</param>
        /// <param name="end">本段终点的世界坐标。</param>
        /// <param name="nearest">最近的有效实体接触，未命中时为默认值。</param>
        /// <returns>本段是否接触有效实体。</returns>
        public static bool Sweep(CapsuleCollider capsule, Transform thrower, Vector3 start, Vector3 end,
            out RaycastHit nearest)
        {
            nearest = default;
            Vector3 delta = end - start;
            float distance = delta.magnitude;
            if (distance < 0.00001f) return false;
            Vector3 half = Vector3.up * Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
            int count;
            while (true)
            {
                count = Physics.CapsuleCastNonAlloc(start - half, start + half, capsule.radius,
                    delta / distance, contacts, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                if (count < contacts.Length) break;
                // 查询结果无距离排序，缓冲区满时重新查询才能保证最近命中在其中。
                System.Array.Resize(ref contacts, contacts.Length * 2);
            }
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = contacts[i];
                if (hit.distance > best + 0.0001f || hit.collider.transform.IsChildOf(thrower)) continue;
                // 起点重叠时扫掠返回的坐标为零，取目标表面的实际接触点。
                if (hit.distance == 0) hit.point = ContactPoint(capsule, start, hit.collider);
                // 源方块和分块网格可以共面，优先取可反查方块键的接触。
                if (Mathf.Abs(hit.distance - best) <= 0.0001f && !IsPlatformSurface(hit)) continue;
                nearest = hit;
                best = hit.distance;
            }
            return nearest.collider != null;
        }

        /// <summary>检查共面命中是否属于可定位的方块表面。</summary>
        /// <param name="hit">扫掠返回的候选接触。</param>
        /// <returns>平台有效且能解析方块键时为真。</returns>
        private static bool IsPlatformSurface(RaycastHit hit)
        {
            var platform = hit.collider.GetComponentInParent<VoxelPlatform.VoxelPlatformRenderer>();
            return platform && platform.isActiveAndEnabled &&
                platform.Runtime.TryGetContactBlock(hit.collider, hit.point, out _);
        }

        /// <summary>为初始重叠和触发回调补算表面接触点。</summary>
        /// <param name="capsule">参与重叠检测的油桶胶囊。</param>
        /// <param name="center">检测时的油桶世界中心。</param>
        /// <param name="other">接触的实体碰撞体。</param>
        /// <returns>世界空间表面位置，非凸网格无法反查时取包围盒最近点。</returns>
        private static Vector3 ContactPoint(CapsuleCollider capsule, Vector3 center, Collider other)
        {
            // 从分离方向退到物体外再向内投射，兼容从下方进入平台的情况。
            if (Physics.ComputePenetration(capsule, center, Quaternion.identity, other,
                    other.transform.position, other.transform.rotation, out Vector3 normal, out float depth))
            {
                Vector3 origin = center + normal * (depth + capsule.height);
                if (other.Raycast(new Ray(origin, -normal), out RaycastHit hit, depth + capsule.height * 2))
                    return hit.point;
            }
            if (other is MeshCollider mesh && !mesh.convex) return other.ClosestPointOnBounds(center);
            return other.ClosestPoint(center);
        }

        /// <summary>补获物理步之间由其他实体主动移入造成的接触。</summary>
        /// <param name="other">进入油桶触发器的碰撞体。</param>
        private void OnTriggerEnter(Collider other)
        {
            if (network == null || finished || !owner || other.isTrigger || other.transform.IsChildOf(owner)) return;
            Impact(other, ContactPoint(shape, transform.position, other));
        }

        /// <summary>结算一次接触并向网络和本地表现层发布同一命中结果。</summary>
        /// <param name="other">首次命中的实体。</param>
        /// <param name="point">音效和粒子共用的世界接触点。</param>
        private void Impact(Collider other, Vector3 point)
        {
            if (finished) return;
            // 扫掠和触发器可在同一步报告命中，先封闭入口再触发破坏和事件回调。
            Retire();
            AttackResult hit = VoxelPlatformDestruction.RequiredInstance.DestroyFromContact(other, point, radius);
            var request = new AttackRequestPack(launch.AttackType, hit.PlatformLocalPosition,
                hit.PlatformLocalBlockKey, 0, radius, hit.PlatformId)
            {
                ProjectileId = launch.Id,
                WorldHitPoint = point
            };
            network.SubmitNetworkAttack(request);
            destruction.OnEventRaised(request);
        }
    }
}
