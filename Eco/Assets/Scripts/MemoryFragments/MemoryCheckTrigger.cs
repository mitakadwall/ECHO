using System.Collections.Generic;
using UnityEngine;
using Eco.Combat;
using Eco.Player;
using Eco.Puzzle;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Reusable invisible trigger placed near each floor's descent passage (Pavimentos 04, 03, and 02).
    /// Verifies whether ECO has recovered the floor's mandatory memory fragments:
    /// - If incomplete: NEXUS speaks the corresponding 0-found or 1-found dialogue (never repeating
    ///   for the same collected count) and keeps the passage locked.
    /// - If complete: NEXUS confirms verification and unlocks the linked FragileGrate (P4/P3) or
    ///   notifies Pavimento2ColorPuzzleController (P2) to release 'bloqueado' once both conditions are met.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class MemoryCheckTrigger : MonoBehaviour
    {
        [Header("Floor Verification Config")]
        [SerializeField] private int floorNumber = 4;
        [SerializeField] private string[] requiredFragmentIds = { "frag_01_p4" };
        [SerializeField] private bool lockPlayerDuringDialogue = true;

        [Header("Passage Links")]
        [Tooltip("Grade destrutível por Impacto (Pavimentos 04 e 03). Deixe vazio no Pavimento 02.")]
        [SerializeField] private FragileGrate targetGrate;
        [Tooltip("Controlador do puzzle de cores do Pavimento 02 (usado apenas no Pavimento 02).")]
        [SerializeField] private Pavimento2ColorPuzzleController pavimento2Puzzle;

        [Header("Runtime State (Debug)")]
        [SerializeField] private bool dialogueAlreadyPlayed;
        [SerializeField] private bool allFragmentsCollected;
        [SerializeField] private bool passageUnlocked;

        private int lastCheckedCollectedCount = -1;

        public int FloorNumber => floorNumber;
        public string[] RequiredFragmentIds => requiredFragmentIds;
        public bool DialogueAlreadyPlayed => dialogueAlreadyPlayed;
        public bool AllFragmentsCollected => allFragmentsCollected;
        public bool PassageUnlocked => passageUnlocked;

        public void Configure(
            int floor,
            string[] fragmentIds,
            FragileGrate grate,
            Pavimento2ColorPuzzleController p2Puzzle = null)
        {
            floorNumber = floor;
            requiredFragmentIds = fragmentIds;
            targetGrate = grate;
            pavimento2Puzzle = p2Puzzle;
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
            if (MemoryProtocolManager.Instance != null && MemoryProtocolManager.Instance.IsPassageUnlocked(floorNumber))
            {
                RestoreUnlockedState();
            }
            else if (targetGrate != null)
            {
                targetGrate.SetPassageUnlocked(false);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayerCollider(other)) return;
            EvaluateCheck();
        }

        /// <summary>
        /// Runs the NEXUS memory verification check for this floor.
        /// Returns true if a dialogue sequence was started.
        /// </summary>
        public bool EvaluateCheck()
        {
            if (passageUnlocked) return false;

            MemoryProtocolManager manager = EnsureProtocolManager();
            if (manager.IsDialoguePlaying) return false;

            int requiredCount = requiredFragmentIds != null ? requiredFragmentIds.Length : 0;
            int collectedCount = manager.GetRecoveredCount(requiredFragmentIds);

            if (collectedCount >= requiredCount)
            {
                allFragmentsCollected = true;
                dialogueAlreadyPlayed = true;
                lastCheckedCollectedCount = collectedCount;

                List<MemoryDialogueLine> lines = MemoryProtocolDialogues.GetFloorCheckDialogue(
                    floorNumber, collectedCount, requiredCount);

                if (lines.Count == 0)
                {
                    UnlockPassage(manager);
                    return false;
                }

                return manager.PlayDialogueSequence(lines, lockPlayerDuringDialogue, () =>
                {
                    UnlockPassage(manager);
                });
            }

            // Still missing fragments: do not repeat the same incomplete dialogue on re-entry
            // unless the player recovered a new fragment since the last check.
            if (dialogueAlreadyPlayed && collectedCount == lastCheckedCollectedCount)
            {
                return false;
            }

            allFragmentsCollected = false;
            dialogueAlreadyPlayed = true;
            lastCheckedCollectedCount = collectedCount;

            List<MemoryDialogueLine> incompleteLines = MemoryProtocolDialogues.GetFloorCheckDialogue(
                floorNumber, collectedCount, requiredCount);

            if (incompleteLines.Count == 0) return false;

            return manager.PlayDialogueSequence(incompleteLines, lockPlayerDuringDialogue);
        }

        public void RestoreUnlockedState()
        {
            allFragmentsCollected = true;
            dialogueAlreadyPlayed = true;
            passageUnlocked = true;
            lastCheckedCollectedCount = requiredFragmentIds != null ? requiredFragmentIds.Length : 0;

            if (targetGrate != null)
            {
                targetGrate.SetPassageUnlocked(true);
            }

            if (pavimento2Puzzle != null)
            {
                pavimento2Puzzle.NotifyMemoryProtocolUnlocked();
            }
        }

        private void UnlockPassage(MemoryProtocolManager manager)
        {
            passageUnlocked = true;
            manager.MarkPassageUnlocked(floorNumber);

            if (targetGrate != null)
            {
                targetGrate.SetPassageUnlocked(true);
            }

            if (pavimento2Puzzle != null)
            {
                pavimento2Puzzle.NotifyMemoryProtocolUnlocked();
            }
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
