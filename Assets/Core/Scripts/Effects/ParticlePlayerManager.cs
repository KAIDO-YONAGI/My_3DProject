using System.Collections.Generic;
using Core.Scripts.Common;
using Core.Scripts.SO.Effects;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace Core.Scripts.Effects
{
    /// <summary>常驻粒子播放服务，按效果类型管理独立对象池和场景清理。</summary>
    public class ParticlePlayerManager : YSingleton<ParticlePlayerManager>
    {
        [SerializeField] private ParticleConfigSO config;
        [SerializeField] private ParticleEventSO particleEvent;
        private readonly Dictionary<ParticleType, EffectPool> pools = new();

        /// <summary>限定单种粒子的预热数量和同时播放数量。</summary>
        private class EffectPool
        {
            private readonly ParticleConfigSO.Entry entry;
            private readonly Transform root;
            private readonly ObjectPool<ParticlePlayer> pool;

            /// <summary>创建单类型对象池并预先分配常用实例。</summary>
            /// <param name="settings">该粒子的资源和容量配置。</param>
            /// <param name="parent">仅收纳该类型实例的父节点。</param>
            public EffectPool(ParticleConfigSO.Entry settings, Transform parent)
            {
                entry = settings;
                root = parent;
                pool = new ObjectPool<ParticlePlayer>(Create, maxSize: entry.capacity);
                // 先全部取出再统一归还，避免预热循环反复取得同一实例。
                for (int i = 0; i < Mathf.Min(entry.prewarm, entry.capacity); i++)
                    pool.Get();
                foreach (ParticlePlayer player in root.GetComponentsInChildren<ParticlePlayer>(true))
                    pool.Release(player);
            }

            /// <summary>空闲实例不足时创建并绑定播放器。</summary>
            /// <returns>可立即定位播放的空闲实例。</returns>
            private ParticlePlayer Create()
            {
                ParticleSystem effect = Instantiate(entry.prefab, root);
                ParticlePlayer player = effect.gameObject.AddComponent<ParticlePlayer>();
                player.Initialize(effect, pool);
                return player;
            }

            /// <summary>在并发容量内取得播放器并触发一次效果。</summary>
            /// <param name="point">粒子的世界发射位置。</param>
            public void Play(Vector3 point)
            {
                // ObjectPool 的容量限制针对空闲对象，并发数需要在借出前单独判断。
                if (pool.CountActive < entry.capacity) pool.Get().Play(point);
            }
        }

        /// <summary>校验单次播放配置，为每个效果建立独立节点和对象池。</summary>
        protected override void OnSingletonInitialized()
        {
            Debug.Assert(config && particleEvent, "粒子池需要配置和播放事件。", this);
            foreach (ParticleConfigSO.Entry entry in config.entries)
            {
                Debug.Assert(entry.prefab && !entry.prefab.main.loop && entry.capacity > 0, "粒子池需要单次播放的预制体。", this);
                var root = new GameObject(entry.type.ToString()).transform;
                root.SetParent(transform, false);
                pools.Add(entry.type, new EffectPool(entry, root));
            }
        }

        /// <summary>订阅播放请求和场景卸载通知。</summary>
        private void OnEnable()
        {
            particleEvent.Requested += Play;
            SceneManager.sceneUnloaded += Clear;
        }

        /// <summary>解除播放和场景监听，避免重复启用时重复响应。</summary>
        private void OnDisable()
        {
            particleEvent.Requested -= Play;
            SceneManager.sceneUnloaded -= Clear;
        }

        /// <summary>场景卸载时终止当前播放，保留常驻池中的空闲实例。</summary>
        /// <param name="scene">触发清理的卸载场景。</param>
        private void Clear(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (ParticlePlayer player in GetComponentsInChildren<ParticlePlayer>(true))
                player.Stop();
        }

        /// <summary>根据请求类型选择对应的粒子池播放。</summary>
        /// <param name="type">配置表中登记的效果类型。</param>
        /// <param name="point">效果的世界空间位置。</param>
        public void Play(ParticleType type, Vector3 point) => pools[type].Play(point);
    }
}
