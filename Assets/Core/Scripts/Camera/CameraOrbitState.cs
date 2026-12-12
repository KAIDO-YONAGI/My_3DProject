using UnityEngine;

namespace Core.Scripts.Camera
{
    /// <summary>保存并推进第三人称镜头的轨道角度、世界旋转和相对焦点偏移。</summary>
    public class CameraOrbitState
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Quaternion WorldRotation { get; private set; }
        public Vector3 Offset { get; private set; }

        // 只平滑“焦点到镜头”的相对偏移，不平滑角色世界坐标。
        private Vector3 offsetVelocity;

        public void Initialize(Vector3 position, Quaternion rotation, Vector3 focus)
        {
            Vector3 angles = rotation.eulerAngles;
            Yaw = angles.y;
            Pitch = NormalizePitch(angles.x);
            WorldRotation = rotation;

            // 用场景中的初始镜头位置建立偏移，避免启用脚本时突然跳到预设距离。
            Offset = position - focus;
            offsetVelocity = Vector3.zero;
        }

        public void ApplyLook(Vector2 look, float sensitivity, float minPitch, float maxPitch)
        {
            // 鼠标只修改轨道角度，不直接累加世界位置。
            Yaw = Mathf.Repeat(Yaw + look.x * sensitivity, 360f);
            Pitch = Mathf.Clamp(Pitch - look.y * sensitivity, minPitch, maxPitch);
        }

        /// <summary>
        /// 按期望距离与高度范围计算本帧候选偏移，并推进轨道世界旋转。
        /// 仰视时从 <paramref name="lookUpBase01"/> 选定的起点升到 <paramref name="maxOffsetY"/>，
        /// 平视与俯视时在同一起点上按轨道抬高，下限是 <paramref name="minOffsetY"/>。
        /// 高度范围未给出时保持原轨道。
        /// </summary>
        public Vector3 Advance(
            float distance, float minOffsetY, float maxOffsetY, float lookUpBase01, float smoothSpeed, float deltaTime)
        {
            Quaternion desiredRotation = Quaternion.Euler(Pitch, Yaw, 0f);

            // 先按期望距离算出目标偏移；候选位置随后交给避让器检测。
            Vector3 desiredOffset = -(desiredRotation * Vector3.forward) * distance;

            // 高度范围由玩家碰撞体给出：仰视升到碰撞体顶部，平视与俯视从起点按轨道抬高。
            if (!float.IsNegativeInfinity(minOffsetY) && !float.IsPositiveInfinity(maxOffsetY))
            {
                float baseOffsetY = Mathf.Lerp(minOffsetY, 0f, lookUpBase01);
                desiredOffset.y = Pitch < 0f
                    ? Mathf.Lerp(baseOffsetY, maxOffsetY, Mathf.Clamp01(-Pitch / 90f))
                    : baseOffsetY + desiredOffset.y;
                desiredOffset.y = Mathf.Max(desiredOffset.y, minOffsetY);
            }

            // 只平滑相对偏移，避免角色速度改变镜头与角色之间的距离。
            float rate = Mathf.Max(0.01f, smoothSpeed);
            Vector3 candidate = Vector3.SmoothDamp(
                Offset, desiredOffset, ref offsetVelocity, 1f / rate, Mathf.Infinity, deltaTime);
            WorldRotation = Quaternion.Slerp(
                WorldRotation, desiredRotation, CameraRotationMath.ExponentialFactor(rate, deltaTime));
            return candidate;
        }

        public void CommitOffset(Vector3 candidate, Vector3 resolved)
        {
            Offset = resolved;
            if ((candidate - resolved).sqrMagnitude > 0f)
            {
                offsetVelocity = Vector3.zero;
            }
        }

        // Unity 欧拉角使用 0-360 表示，转换后才能正确应用负俯角限制。
        private static float NormalizePitch(float value)
        {
            return value > 180f ? value - 360f : value;
        }
    }
}
