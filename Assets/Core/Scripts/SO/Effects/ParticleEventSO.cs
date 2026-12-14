using System;
using Core.Scripts.Effects;
using UnityEngine;

namespace Core.Scripts.SO.Effects
{
    /// <summary>在本机传递粒子请求，使命中表现与播放器生命周期相互独立。</summary>
    [CreateAssetMenu(menuName = "Events/Particle Event")]
    public class ParticleEventSO : ScriptableObject
    {
        public event Action<ParticleType, Vector3> Requested;

        /// <summary>通知订阅者播放一次指定粒子。</summary>
        /// <param name="type">要播放的粒子类型。</param>
        /// <param name="point">粒子发射点的世界坐标。</param>
        public void Request(ParticleType type, Vector3 point) => Requested?.Invoke(type, point);
    }
}
