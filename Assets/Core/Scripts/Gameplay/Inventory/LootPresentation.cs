using UnityEngine;

namespace Core.Scripts.Gameplay.Inventory
{
    /// <summary>立体字朝向本地相机并在拾取位置轻微浮动。</summary>
    public class LootPresentation : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField, Min(0f)] private float bobHeight = 0.08f;
        [SerializeField, Min(0f)] private float bobSpeed = 1.5f;
        private Vector3 initialPosition;

        private void Awake()
        {
            Debug.Assert(visual != null, "立体字掉落物需要模型引用。", this);
            initialPosition = visual.localPosition;
        }

        private void LateUpdate()
        {
            visual.localPosition = initialPosition + Vector3.up *
                (Mathf.Sin(Time.time * bobSpeed + transform.position.x) * bobHeight);
            // 相机在场景装配与卸载期间允许暂缺。
            UnityEngine.Camera viewCamera = UnityEngine.Camera.main;
            if (viewCamera != null)
                visual.rotation = viewCamera.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
        }
    }
}
