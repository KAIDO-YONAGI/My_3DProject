using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.SO;
using Core.Scripts.VoxelPlatform.Destruction;
using Mirror;
using UnityEngine;

namespace Core.Scripts.Gameplay.Arena
{
    /// <summary>
    /// 触发器驱动的破坏入口：本物体上的触发器负责开火，标记碰撞体负责划出破坏区域，
    /// 触发时同步结算，不依赖每帧轮询。触发器要与静态平台产生物理事件，
    /// 触发器自身或进入它的物体上需要有 Rigidbody。
    /// 玩家进入触发器时同时广播开局事件，订阅方自行决定收到后的行为。
    /// </summary>
    public class ArenaStartTrigger : YSingleton<ArenaStartTrigger>
    {
        [SerializeField] private Rigidbody platform;
        [SerializeField] private GameObject fence;
        [Tooltip("划出破坏区域的标记碰撞体，留空时使用子物体上的碰撞体。")]
        [SerializeField] private Collider[] regions = System.Array.Empty<Collider>();
        [Tooltip("碎块从生成起保持碰撞的时长，单位为秒，到期后关闭碰撞。")]
        [SerializeField] private float collisionDuration = 0.25f;
        [Tooltip("触发一次后忽略后续事件，平台重建碰撞体后不会重复破坏。")]
        [SerializeField] private bool oneShot = true;
        [Tooltip("玩家进入触发器时广播的开局事件，留空时只做破坏结算。")]
        [SerializeField] private VoidEventSO gameStartEventSO;

        private readonly List<Collider> resolved = new();
        private bool fired;

        /// <summary>检查平台刚体和围栏引用是否配置。</summary>
        protected override void OnSingletonInitialized()
        {
            ValidateReferences();
        }

        // 必填引用只校验一次：缺失时按字段名与下标断言，触发回调里直接解引用。
        /// <summary>断言触发流程所需的平台刚体、围栏与破坏区域引用。</summary>
        private void ValidateReferences()
        {
            Debug.Assert(platform != null,
                $"{nameof(platform)} 未指定：触发后无法放开平台刚体。", this);
            Debug.Assert(fence != null,
                $"{nameof(fence)} 未指定：触发后无法开启围栏。", this);

            // regions 留空时退到子物体碰撞体；配置后每一项都必须有效。
            for (int index = 0; index < regions.Length; index++)
            {
                Debug.Assert(regions[index] != null,
                    $"{nameof(regions)}[{index}] 为空：破坏区域收集中断。", this);
            }
        }

        private int countInReadyZone = 0;
        /// <summary>玩家进入时广播开局事件、结算区域破坏并切换平台状态。</summary>
        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            countInReadyZone++;
            if (countInReadyZone < NetworkManager.singleton.numPlayers) return;
            // 广播先于破坏结算，订阅方在平台状态改变前收到通知。
            if (gameStartEventSO != null)
            {
                gameStartEventSO.OnEventRaised();
            }

            SetInitPlatform();
            platform.isKinematic = false;
            fence.SetActive(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            countInReadyZone--;
            if (countInReadyZone < 0) countInReadyZone = 0;
        }

        /// <summary>立即按区域结算一次破坏。</summary>
        private void SetInitPlatform()
        {
            if (oneShot && fired) return;
            fired = true;
            CollectRegions(resolved);
            VoxelPlatformDestruction.RequiredInstance.DestroyInRegions(resolved, collisionDuration);
        }

        // 留空时退到子物体上的碰撞体；仍然找不到就把触发器自己当成区域。
        /// <summary>按显式数组、子碰撞体、自身碰撞体的顺序收集破坏区域。</summary>
        private void CollectRegions(List<Collider> results)
        {
            results.Clear();
            if (regions.Length > 0)
            {
                foreach (Collider region in regions)
                    results.Add(region);
                return;
            }

            Collider self = GetComponent<Collider>();
            foreach (Collider child in GetComponentsInChildren<Collider>(true))
            {
                if (child == self) continue;
                results.Add(child);
            }

            if (results.Count == 0 && self) results.Add(self);
        }
    }
}
