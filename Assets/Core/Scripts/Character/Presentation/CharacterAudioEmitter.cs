using Core.Scripts.Audio;
using Core.Scripts.Character.Animation;
using Core.Scripts.Character.Movement.States;
using Core.Scripts.SO.Effects;
using Core.Scripts.SO.Player;
using UnityEngine;
using AudioType = Core.Scripts.Audio.AudioType;

namespace Core.Scripts.Character.Presentation
{
    /// <summary>
    /// 本地玩家的运动与受击音效：读取 PlayerCharacterController 的相邻两帧运动快照，
    /// 进入上升时请求起跳音效，在地面奔跑期间按间隔请求跑步音效，受击时请求受伤音效。
    /// 请求经 FeedbackEventSO 交给 AudioPlayerManager，由对象池播放并在联机时转发给其他观察者。
    /// 组件挂在本地玩法模块上，远端玩家不装配该模块。
    /// </summary>
    public class CharacterAudioEmitter : MonoBehaviour
    {
        [SerializeField] private FeedbackEventSO audioRequestEvent;
        [SerializeField] private PlayerDamagedEventSO playerDamagedEvent;

        [Tooltip("跑步时相邻两次脚步声的间隔，单位为秒，随游戏时间缩放。")] [Min(0.05f)] [SerializeField]
        private float runStepInterval = 0.4f;

        [Tooltip("疾跑时相邻两次脚步声的间隔，单位为秒，随游戏时间缩放。")] [Min(0.05f)] [SerializeField]
        private float sprintStepInterval = 0.3f;

        // 运动控制器由父层提供：单机为角色根节点，联机为网络玩家根节点。
        private PlayerCharacterController motionController;

        private CharacterMovementStateId previousState;
        private bool hasPreviousState;
        private float runStepTimer;

        private void Awake()
        {
            motionController = GetComponentInParent<PlayerCharacterController>();
            Debug.Assert(motionController != null,
                $"{nameof(motionController)} 未找到：起跳、跑步与受击音效不会播放。", this);
            Debug.Assert(audioRequestEvent != null,
                $"{nameof(audioRequestEvent)} 未指定：角色音效请求无法发布。", this);
            Debug.Assert(playerDamagedEvent != null,
                $"{nameof(playerDamagedEvent)} 未指定：受击音效不会播放。", this);
            Debug.Assert(runStepInterval > 0f && sprintStepInterval > 0f,
                "脚步声间隔必须大于零。", this);
        }

        private void OnEnable()
        {
            playerDamagedEvent.PlayerDamaged += OnPlayerDamaged;
        }

        private void OnDisable()
        {
            playerDamagedEvent.PlayerDamaged -= OnPlayerDamaged;
        }

        private void Update()
        {
            CharacterMotion motion = motionController.CurrentMotion;
            CharacterMovementStateId state = motion.State;

            // 第一帧只记录状态，不补发进入场景前的音效。
            if (!hasPreviousState)
            {
                previousState = state;
                hasPreviousState = true;
            }

            if (IsJumpStart(previousState, state))
            {
                RequestAudio(AudioType.Jump);
            }

            UpdateRunSteps(state);
            previousState = state;
        }

        /// <summary>相邻两帧是否构成一次主动起跳：从地面状态进入上升。</summary>
        private static bool IsJumpStart(CharacterMovementStateId previousState,
            CharacterMovementStateId currentState)
        {
            return currentState == CharacterMovementStateId.Rising
                   && (previousState == CharacterMovementStateId.Idle
                       || previousState == CharacterMovementStateId.Run
                       || previousState == CharacterMovementStateId.Sprint);
        }

        /// <summary>地面奔跑期间按状态对应的间隔请求下一次脚步声。</summary>
        private void UpdateRunSteps(CharacterMovementStateId state)
        {
            if (state != CharacterMovementStateId.Run && state != CharacterMovementStateId.Sprint)
            {
                runStepTimer = 0f;
                return;
            }

            runStepTimer += Time.deltaTime;
            float interval = state == CharacterMovementStateId.Sprint ? sprintStepInterval : runStepInterval;
            if (runStepTimer < interval)
            {
                return;
            }

            runStepTimer -= interval;
            RequestAudio(AudioType.Run);
        }

        /// <summary>受击广播来自本地玩家的伤害结算，按当前角色位置请求受伤音效。</summary>
        private void OnPlayerDamaged(int damage)
        {
            RequestAudio(AudioType.Hurt);
        }

        /// <summary>发布一次带角色世界坐标的音效请求。</summary>
        private void RequestAudio(AudioType audioType)
        {
            audioRequestEvent.RequestAudio(new AudioRequest(audioType, transform.position));
        }
    }
}
