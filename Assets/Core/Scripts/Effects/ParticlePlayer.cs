using UnityEngine;
using UnityEngine.Pool;

namespace Core.Scripts.Effects
{
    /// <summary>管理一个池化粒子实例的播放、结束检测和归还。</summary>
    public class ParticlePlayer : MonoBehaviour
    {
        private ParticleSystem particles;
        private IObjectPool<ParticlePlayer> pool;
        private bool playing;

        /// <summary>绑定粒子和所属对象池，创建后保持空闲。</summary>
        /// <param name="effect">实例根节点上的粒子系统。</param>
        /// <param name="owner">接收播放结束实例的同类型对象池。</param>
        public void Initialize(ParticleSystem effect, IObjectPool<ParticlePlayer> owner)
        {
            particles = effect;
            pool = owner;
            gameObject.SetActive(false);
        }

        /// <summary>将实例移至本次命中点并播放整组粒子。</summary>
        /// <param name="position">真实接触点的世界坐标。</param>
        public void Play(Vector3 position)
        {
            transform.position = position;
            gameObject.SetActive(true);
            particles.Play(true);
            playing = true;
        }

        /// <summary>等待所有子粒子消失后归还，保留寿命更长的尾部效果。</summary>
        private void LateUpdate()
        {
            if (playing && !particles.IsAlive(true)) Stop();
        }

        /// <summary>停止并清空粒子，将正在播放的实例归还一次。</summary>
        public void Stop()
        {
            // 场景卸载与自然结束可能在同帧发生，先标记空闲再停用对象。
            if (!playing) return;
            playing = false;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
            pool.Release(this);
        }
    }
}
