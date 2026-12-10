using Mirror;
using UnityEngine;

namespace Core.Scripts.Networking.CharacterPresentation
{
    /// <summary>敌方高于本地玩家时，以屏幕等大红色三角形标记脚底。</summary>
    /// <remarks>挂在玩家根下的 NetworkGamePlayModule 上，网络身份与角色碰撞体从父层解析。</remarks>
    public class EnemyFootTracker : MonoBehaviour
    {
        [SerializeField] private Transform arrowVisual;
        [SerializeField] private Renderer arrowRenderer;
        [SerializeField, Min(0f)] private float minimumHeightDifference = 0.3f;
        [SerializeField, Min(8f)] private float screenHeight = 34f;
        // 模块与玩家根不同对象：身份与碰撞体由父层提供，只在 Awake 解析一次。
        private NetworkIdentity identity;
        private CharacterController targetController;
        private NetworkIdentity cachedLocalPlayer;
        private CharacterController localController;

        private void Awake()
        {
            identity = GetComponentInParent<NetworkIdentity>(true);
            Debug.Assert(identity != null, "脚底示踪组件需要网络玩家身份。", this);
            targetController = GetComponentInParent<CharacterController>(true);
            Debug.Assert(targetController != null, "脚底示踪组件需要角色碰撞体。", this);
            Debug.Assert(arrowVisual != null && arrowRenderer != null,
                "脚底示踪组件需要箭头模型与渲染器。", this);
            arrowRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            // 客户端连接、玩家生成和相机装配期间，这两项运行时对象允许暂缺。
            NetworkIdentity localPlayer = NetworkClient.localPlayer;
            UnityEngine.Camera viewCamera = UnityEngine.Camera.main;
            if (!NetworkClient.isConnected || localPlayer == null || localPlayer == identity || viewCamera == null)
            {
                arrowRenderer.enabled = false;
                return;
            }

            if (cachedLocalPlayer != localPlayer)
            {
                cachedLocalPlayer = localPlayer;
                localController = localPlayer.GetComponent<CharacterController>();
                Debug.Assert(localController != null, "本地网络玩家需要角色碰撞体。", this);
            }

            Vector3 feet = FeetPosition(targetController);
            Vector3 viewport = viewCamera.WorldToViewportPoint(feet);
            bool visible = ShouldShow(feet.y, FeetPosition(localController).y,
                minimumHeightDifference, viewport);
            arrowRenderer.enabled = visible;
            if (!visible) return;

            float height = WorldHeight(viewCamera, viewport.z, screenHeight);
            arrowVisual.SetPositionAndRotation(feet - viewCamera.transform.up * height * 0.08f,
                viewCamera.transform.rotation);
            arrowVisual.localScale = Vector3.one * height;
        }

        public static Vector3 FeetPosition(CharacterController controller)
        {
            Bounds bounds = controller.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        public static bool ShouldShow(float enemyFeetY, float localFeetY, float minimumDifference,
            Vector3 viewport)
        {
            return enemyFeetY > localFeetY + minimumDifference && viewport.z > 0f
                && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        public static float WorldHeight(UnityEngine.Camera viewCamera, float depth, float pixels)
        {
            float viewHeight = viewCamera.orthographic ? viewCamera.orthographicSize * 2f
                : 2f * depth * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return viewHeight * pixels / Mathf.Max(1, viewCamera.pixelHeight);
        }

        private void OnDisable() => arrowRenderer.enabled = false;
    }
}
