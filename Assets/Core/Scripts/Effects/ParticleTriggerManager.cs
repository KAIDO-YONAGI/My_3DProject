using Core.Scripts.Common;
using Core.Scripts.SO.Effects;
using Core.Scripts.SO.Platform;
using UnityEngine;

namespace Core.Scripts.Effects
{
    /// <summary>将本地和远端命中通知转换为本机粒子请求。</summary>
    public class ParticleTriggerManager : MonoBehaviour
    {
        [SerializeField] private DestructionEventSO destructionEvent;
        [SerializeField] private ParticleEventSO particleEvent;

        /// <summary>校验命中通知和播放请求的事件引用。</summary>
        private void Awake() => Debug.Assert(destructionEvent && particleEvent, "粒子需要攻击表现事件和播放事件。", this);

        /// <summary>启用时接收攻击表现通知。</summary>
        private void OnEnable() => destructionEvent.DestructionEvent += OnDestruction;

        /// <summary>停用时解除攻击表现监听。</summary>
        private void OnDisable() => destructionEvent.DestructionEvent -= OnDestruction;

        /// <summary>筛选油桶命中并请求爆炸粒子。</summary>
        /// <param name="hit">由投掷端确认的命中信息。</param>
        private void OnDestruction(AttackRequestPack hit)
        {
            // 真实接触点独立于方块中心，远端平台消失时仍能准确定位粒子。
            if (hit.AttackType == AttackType.BarrelExplosion)
                particleEvent.Request(ParticleType.BarrelExplosion, hit.WorldHitPoint);
        }
    }
}
