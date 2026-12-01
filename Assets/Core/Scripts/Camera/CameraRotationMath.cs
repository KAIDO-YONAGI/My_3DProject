using UnityEngine;

namespace Core.Scripts.Camera
{
    /// <summary>提供与帧率无关的指数平滑和有界角度步进计算。</summary>
    public static class CameraRotationMath
    {
        public static float ExponentialFactor(float rate, float deltaTime)
        {
            return rate > 0f && deltaTime > 0f ? 1f - Mathf.Exp(-rate * deltaTime) : 0f;
        }

        public static float BoundedExponentialStep(float remaining, float rate, float maxSpeed, float deltaTime)
        {
            if (remaining <= 0f || rate <= 0f || maxSpeed <= 0f || deltaTime <= 0f)
            {
                return 0f;
            }

            // 指数步长按帧长计算，收尾自然减速，且不同帧率下的收敛时间一致。
            // 最大角速度只兜住大角差时的峰值，不参与收尾，收尾由指数项决定。
            // 精确积分 dr/dt = -min(rate * r, maxSpeed)，包含一帧内从限速切换到指数段的情况。
            float threshold = maxSpeed / rate;
            if (remaining <= threshold)
            {
                return Mathf.Min(remaining * ExponentialFactor(rate, deltaTime), maxSpeed * deltaTime);
            }

            float timeToThreshold = (remaining - threshold) / maxSpeed;
            if (deltaTime <= timeToThreshold)
            {
                return maxSpeed * deltaTime;
            }

            float step = remaining - threshold * Mathf.Exp(-rate * (deltaTime - timeToThreshold));
            return Mathf.Clamp(step, 0f, Mathf.Min(remaining, maxSpeed * deltaTime));
        }

        /// <summary>
        /// 存在移动输入时，让角色转向镜头的水平朝向。
        /// 只同步 yaw，角色不继承镜头俯仰；单帧步长在角差大于限速阈值时按最大角速度匀速前进，
        /// 进入阈值后按指数收敛，一帧跨越阈值时分段积分，大角差不甩头，收尾不瞬移。
        /// </summary>
        public static Quaternion AlignTarget(Quaternion current, float yaw, float rate, float maxSpeed, float deltaTime)
        {
            Quaternion desired = Quaternion.Euler(0f, yaw, 0f);
            float step = BoundedExponentialStep(Quaternion.Angle(current, desired), rate, maxSpeed, deltaTime);
            return Quaternion.RotateTowards(current, desired, step);
        }
    }
}
