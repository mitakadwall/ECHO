using UnityEngine;
using Eco.Player;
using Eco.Puzzle;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Invisible trigger placed in front of 'puzzle cores' in Pavimento 02.
    /// Fires once when ECO approaches the color puzzle panel, pausing the world and locking
    /// locomotion (camera stays free to look at the panel) while NEXUS explains the security panel.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Pavimento2PuzzleIntroTrigger : MonoBehaviour
    {
        [SerializeField] private Pavimento2ColorPuzzleController pavimento2Puzzle;
        [SerializeField] private bool lockPlayerDuringDialogue = true;

        private bool hasTriggered;

        public bool HasTriggered => hasTriggered;

        public void Configure(Pavimento2ColorPuzzleController puzzleController)
        {
            pavimento2Puzzle = puzzleController;
        }

        private void Awake()
        {
            BoxCollider col = GetComponent<BoxCollider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Start()
        {
            if (MemoryProtocolManager.Instance != null && MemoryProtocolManager.Instance.Pavimento2PuzzleIntroPlayed)
            {
                hasTriggered = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayerCollider(other)) return;
            TryTriggerDialogue();
        }

        public bool TryTriggerDialogue()
        {
            if (hasTriggered) return false;
            if (pavimento2Puzzle != null && pavimento2Puzzle.IsSolved) return false;

            MemoryProtocolManager manager = EnsureProtocolManager();
            if (manager.Pavimento2PuzzleIntroPlayed || manager.IsDialoguePlaying) return false;

            hasTriggered = true;
            manager.MarkPavimento2PuzzleIntroPlayed();

            bool started = manager.PlayDialogueSequence(
                MemoryProtocolDialogues.GetPavimento2ColorPuzzleIntro(),
                lockPlayerDuringDialogue);

            if (!started)
            {
                hasTriggered = false;
            }

            return started;
        }

        public void RestorePlayedState(bool played)
        {
            hasTriggered = played;
        }

        private static bool IsPlayerCollider(Collider other)
        {
            if (other == null) return false;
            return other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null;
        }

        private static MemoryProtocolManager EnsureProtocolManager()
        {
            if (MemoryProtocolManager.Instance != null) return MemoryProtocolManager.Instance;
            MemoryProtocolManager found = FindAnyObjectByType<MemoryProtocolManager>();
            if (found != null) return found;
            GameObject go = new GameObject("MemoryProtocolManager");
            return go.AddComponent<MemoryProtocolManager>();
        }
    }
}
