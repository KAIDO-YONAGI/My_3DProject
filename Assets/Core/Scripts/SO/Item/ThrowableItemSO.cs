using Core.Scripts.Common;
using UnityEngine;

namespace Core.Scripts.SO.Item
{
    /// <summary>投掷道具配置，提供出手偏移、弹道参数、破坏范围和表现资源。</summary>
    [CreateAssetMenu(menuName = "Data/Throwable Item")]
    public class ThrowableItemSO : ItemSO
    {
        [Header("投掷参数")]
        [Tooltip("45° 发射时的同高水平射程。")]
        [Min(0.1f)] public float maxRange = 18f;
        [Min(0.1f)] public float gravity = 18f;
        [Tooltip("以玩家为原点，沿相机右向、世界上向、相机前向偏移。")]
        public Vector3 launchOffset = new(0.35f, 1.4f, 0.6f);
        public float rollSpeed = 540f;
        [Min(0.01f)] public float explosionRadius = 1.5f;
        [Min(0.1f)] public float lifetime = 6f;
        public CapsuleCollider projectilePrefab;
        public Material trajectoryMaterial;
        public AttackType attackType = AttackType.BarrelExplosion;

        /// <summary>将同高最大射程换算为当前镜头方向的初速度。</summary>
        /// <param name="direction">镜头的世界空间前向。</param>
        /// <returns>单位为米每秒的世界速度向量。</returns>
        public Vector3 Velocity(Vector3 direction)
        {
            // 45 度同高射程等于初速平方除以重力加速度，归一化方向仅改变速度分量。
            return direction.normalized * Mathf.Sqrt(maxRange * gravity);
        }
    }
}
