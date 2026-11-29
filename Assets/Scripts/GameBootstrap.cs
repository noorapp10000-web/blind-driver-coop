using BlindDriver.Game;
using UnityEngine;

namespace BlindDriver
{
    // Scene entry point: spawns the GameManager.
    public class GameBootstrap : MonoBehaviour
    {
        void Awake()
        {
            var go = new GameObject("GameManager");
            go.AddComponent<GameManager>();
        }
    }
}
