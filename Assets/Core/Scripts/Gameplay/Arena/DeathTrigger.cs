using Core.Scripts.Character.Stats;
using Core.Scripts.SO.Player;
using UnityEngine;

namespace Core.Scripts.Gameplay.Arena
{
    public class DeathTrigger : MonoBehaviour
    {
        [SerializeField] private PlayerDamagedEventSO playerDamagedEvent;


        private void OnTriggerExit(Collider obj)
        {
            if(obj.CompareTag("Player"))
                playerDamagedEvent.OnPlayerDamaged(StatsManager.Instance.Stats.MaxHealth);
        }
    }
}
