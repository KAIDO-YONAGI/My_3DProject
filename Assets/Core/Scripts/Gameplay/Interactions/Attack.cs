using Core.Scripts.Character.Input;
using Core.Scripts.Character.Stats;
using Core.Scripts.Common;
using Core.Scripts.Gameplay.Inventory;
using Mirror;
using Core.Scripts.Networking.Sync;
using Core.Scripts.SO.Common;
using Core.Scripts.SO.Item;
using Core.Scripts.SO.Platform;
using Core.Scripts.VoxelPlatform.Destruction;
using UnityEngine;

namespace Core.Scripts.Gameplay.Interactions
{
    /// <summary>
    /// 本地快捷栏与准心交互入口，负责选择道具、预览投掷和提交普通攻击。
    /// 光标锁定时鼠标坐标恒定在屏幕中心，射线方向因此取相机朝向。
    /// 组件持有本实例的输入、拒绝状态与事件订阅，网络身份查询由桥接器承担。
    /// </summary>
    public class Attack : MonoBehaviour
    {
        [Header("绑定")]
        [Tooltip("攻击射线起点与朝向，由 GameplayModule 绑定到本地相机；留空时使用自身 Transform。")]
        [SerializeField] private Transform aimSource;

        [Tooltip("玩家根节点，由 GameplayModule 绑定；留空时取所在层级的根节点。")]
        [SerializeField] private Transform playerRoot;


        [Header("事件")]
        // 开局事件由 ArenaStartTrigger 广播，事件不携带载荷。
        [Tooltip("开局事件：收到后允许本实例攻击，停用期间不接收事件。")]
        [SerializeField] private VoidEventSO gameStartEventSO;

        [SerializeField] private VoidEventSO retryEventSO;

        [SerializeField] private DestructionEventSO destructionEventSO;

        // 输入对象持有 Input System 资源，动作表在首次读取输入时创建。
        private readonly CharacterInputReader input = new();
        /// <summary>本实例的网络身份与本地玩家组件缓存。</summary>
        private readonly AttackSync network = new();
        // 拒绝标志置位期间不读攻击输入，也不发射线；开局事件解除拒绝，重试事件恢复拒绝。
        private bool attackRejected = true;
        private LineRenderer trajectory;
        private static uint nextProjectileId;
        private bool hadCursorLock;

        /// <summary>检查事件引用并解析射线参考，用于计算射线距离和排除自身。</summary>
        private void Awake()
        {
            ValidateReferences();
            if (playerRoot == null) playerRoot = transform.root;
            if (aimSource == null) aimSource = transform;
            network.Bind(playerRoot);
        }

        /// <summary>由 GameplayModule 在组装完成后绑定玩家根与射线参考。</summary>
        /// <param name="targetPlayerRoot">玩家根节点，非空时覆盖序列化值。</param>
        /// <param name="targetAimSource">攻击射线参考，非空时覆盖序列化值。</param>
        public void Bind(Transform targetPlayerRoot, Transform targetAimSource)
        {
            if (targetPlayerRoot != null) playerRoot = targetPlayerRoot;
            if (targetAimSource != null) aimSource = targetAimSource;
            network.Bind(playerRoot);
        }

        // 必填引用只校验一次：缺失时按字段名断言，订阅点直接解引用。
        /// <summary>断言游戏开始、攻击表现与重试事件引用已配置。</summary>
        private void ValidateReferences()
        {
            Debug.Assert(gameStartEventSO != null,
                $"{nameof(gameStartEventSO)} 未指定：攻击会一直处于拒绝状态。", this);
            Debug.Assert(destructionEventSO != null,
                $"{nameof(destructionEventSO)} 未指定：本地攻击表现事件不会发布。", this);
            Debug.Assert(retryEventSO != null,
                $"{nameof(retryEventSO)} 未指定：重试后不会恢复拒绝状态。", this);
        }

        /// <summary>启用时订阅攻击状态所需的开始与重试事件。</summary>
        private void OnEnable()
        {
            hadCursorLock = Cursor.lockState == CursorLockMode.Locked;
            gameStartEventSO.VoidEvent += OnGameStart;
            retryEventSO.VoidEvent += OnGameRetry;
        }

        /// <summary>停用时解除事件订阅并释放输入资源。</summary>
        private void OnDisable()
        {
            ClearAim();
            gameStartEventSO.VoidEvent -= OnGameStart;
            retryEventSO.VoidEvent -= OnGameRetry;
            // 输入对象持有 Input System 资源，组件停用时释放，避免重复启用后产生多份输入状态。
            input.Dispose();
        }

        /// <summary>检查攻击状态、输入和光标归属，满足条件时同步结算并发布一次攻击。</summary>
        private void Update()
        {
            // 启用的远程角色组件共享本机输入设备，读取输入前先检查角色归属。
            if (!network.IsLocalCharacter()) return;
            bool wasLocked = hadCursorLock;
            hadCursorLock = Cursor.lockState == CursorLockMode.Locked;
            // 独立的准心测试场景可不装配快捷栏。
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory && StatsManager.RequiredInstance.Stats.CurrentHealth <= 0)
            {
                ClearAim();
                return;
            }
            if (inventory && input.PressedSlot >= 0)
            {
                inventory.UseSlot(input.PressedSlot);
                return;
            }
            // 拒绝标志置位时整段攻击逻辑直接返回。
            if (attackRejected) return;
            if (!input.AttackPressed) return;
            // 光标未锁定表示正在操作 UI，此时左键属于界面交互，不触发破坏。
            if (!hadCursorLock || input.FreeCursorHeld || input.ReleaseCursorPressed) return;
            // 重新锁定光标的左键属于界面交互，避免同帧投出油桶。
            if (inventory && !wasLocked) return;
            if (inventory && inventory.SelectedItem)
            {
                Throw(inventory);
                // 选中的投掷物独占本次左键，普通攻击需要新的按下事件。
                return;
            }

            // 本地构造射线并同步提交破坏，返回结果用于构造远端复算载荷。
            AttackResult result = AttackFromCrosshair();
            if (result.PlatformId <= 0) return;

            // 真实命中点用于表现，命中方块的位置键用于结算，远端按同一个整数复现。
            AttackRequestPack request = new AttackRequestPack(
                AttackType.Explosion, result.PlatformLocalPosition, result.PlatformLocalBlockKey,
                1, result.Radius, result.PlatformId) { WorldHitPoint = result.HitPoint.Value };
            network.SubmitNetworkAttack(request);
            // 本地表现事件放在攻击回路末尾，供特效和音效订阅。
            destructionEventSO.OnEventRaised(request);
        }

        /// <summary>销毁时释放本实例持有的输入资源。</summary>
        private void OnDestroy() => input.Dispose();

        /// <summary>收到开局事件后允许玩家攻击。</summary>
        private void OnGameStart() => attackRejected = false;
        /// <summary>接收重试事件并暂时拒绝攻击。</summary>
        private void OnGameRetry()
        {
            attackRejected = true;
            ClearAim();
        }

        /// <summary>隐藏轨迹并取消本地选择，重试和角色停用时保留道具数量。</summary>
        private void ClearAim()
        {
            if (trajectory) trajectory.enabled = false;
            // 场景卸载时物品栏可能已销毁。
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory && network.IsLocalCharacter()) inventory.CancelSelection();
        }

        /// <summary>按当前镜头朝向生成预览和投出共用的轨迹参数。</summary>
        /// <param name="item">当前选中的投掷配置。</param>
        /// <returns>尚未分配编号和发射时间的轨迹快照。</returns>
        private ProjectileLaunchPack Aim(ThrowableItemSO item)
        {
            // 出手高度沿世界上向计算，避免抬头时高度偏移随镜头向后旋转。
            Vector3 offset = item.launchOffset;
            return new ProjectileLaunchPack
            {
                AttackType = item.attackType,
                Origin = playerRoot.position + aimSource.right * offset.x + Vector3.up * offset.y +
                    aimSource.forward * offset.z,
                Velocity = item.Velocity(aimSource.forward),
                Gravity = item.gravity,
                RollSpeed = item.rollSpeed,
                Lifetime = item.lifetime
            };
        }

        /// <summary>固定本次投掷参数，创建飞行实例并通知观察者。</summary>
        /// <param name="inventory">持有当前选中道具的本地快捷栏。</param>
        private void Throw(InventoryManager inventory)
        {
            ThrowableItemSO item = inventory.SelectedItem;
            ProjectileLaunchPack pack = Aim(item);
            pack.Id = ++nextProjectileId;
            pack.LaunchTime = NetworkTime.time;
            // 飞行期间使用倍率道具只影响下一次投掷，因此在出手时确定半径。
            float radius = item.explosionRadius * StatsManager.RequiredInstance.Stats.AttackRangeMultiplier;
            BarrelFlight.Spawn(item, pack, playerRoot, network, destructionEventSO, radius);
            // 实例创建成功后才扣除道具，命中表现由飞行实例单独发布。
            inventory.ConsumeThrow();
            network.SubmitLaunch(pack);
        }

        /// <summary>按本地镜头刷新世界空间轨迹，并在首个实体接触点截断。</summary>
        private void LateUpdate()
        {
            // 独立的准心测试场景可不装配快捷栏。
            InventoryManager inventory = InventoryManager.Instance;
            if (!inventory || !inventory.SelectedItem || !network.IsLocalCharacter() || attackRejected)
            {
                if (trajectory) trajectory.enabled = false;
                return;
            }
            if (!trajectory)
            {
                trajectory = new GameObject("ThrowTrajectory").AddComponent<LineRenderer>();
                trajectory.transform.SetParent(transform, false);
                trajectory.useWorldSpace = true;
                trajectory.widthMultiplier = 0.035f;
                trajectory.numCapVertices = 4;
                trajectory.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ThrowableItemSO item = inventory.SelectedItem;
            trajectory.sharedMaterial = item.trajectoryMaterial;
            trajectory.enabled = true;
            ProjectileLaunchPack arc = Aim(item);
            // 与物理步使用相同的时间间隔和扫掠体，保证预览能反映油桶的实际宽度。
            int steps = Mathf.CeilToInt(arc.Lifetime / Time.fixedDeltaTime);
            trajectory.positionCount = steps + 1;
            Vector3 previous = arc.Origin;
            trajectory.SetPosition(0, previous);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 point = arc.Position(Mathf.Min(i * Time.fixedDeltaTime, arc.Lifetime));
                if (BarrelFlight.Sweep(item.projectilePrefab, playerRoot, previous, point, out RaycastHit hit))
                {
                    trajectory.SetPosition(i, hit.point);
                    trajectory.positionCount = i + 1;
                    break;
                }
                trajectory.SetPosition(i, point);
                previous = point;
            }
        }

        /// <summary>
        /// 从准心提交射线破坏，并把真实命中点、命中方块位置键和破坏数量返回给调用方。
        /// 返回前同步完成本地破坏；网络发送与表现事件由输入流程发布。
        /// </summary>
        public AttackResult AttackFromCrosshair() =>
            VoxelPlatformDestruction.RequiredInstance.DestroyFromAimWithRangeMultiplier(
                aimSource, playerRoot, StatsManager.RequiredInstance.Stats.AttackRangeMultiplier);
    }
}
