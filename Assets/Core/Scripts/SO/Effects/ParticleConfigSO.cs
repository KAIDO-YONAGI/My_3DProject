using UnityEngine;

namespace Core.Scripts.SO.Effects
{
    /// <summary>粒子播放请求与对象池配置共用的效果标识。</summary>
    public enum ParticleType { BarrelExplosion }

    /// <summary>为各类粒子指定预制体、预热数量和并发上限。</summary>
    [CreateAssetMenu(menuName = "Data/Particle Config")]
    public class ParticleConfigSO : ScriptableObject
    {
        /// <summary>一个粒子类型对应一个独立实例池，预制体采用单次播放模式。</summary>
        [System.Serializable]
        public class Entry
        {
            public ParticleType type;
            public ParticleSystem prefab;
            [Min(0)] public int prewarm = 4;
            [Min(1)] public int capacity = 32;
        }

        public Entry[] entries;
    }
}
