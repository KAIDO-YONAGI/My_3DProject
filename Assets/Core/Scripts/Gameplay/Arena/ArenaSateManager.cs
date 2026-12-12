using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using UnityEngine;

namespace Core.Scripts.Gameplay.Arena
{
    public class ArenaSateManager : MonoBehaviour
    {
        public enum GameStage
        {
            Ready,
            Started,
            End
        }
        private Dictionary<Vector3Int, VoxelPlatformBlock> occupied = new();

        GameStage stage;
    }
}