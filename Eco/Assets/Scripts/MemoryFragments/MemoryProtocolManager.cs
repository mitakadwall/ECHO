using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Eco.Audio;
using Eco.Core;
using Eco.Player;
using Eco.Save;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Central coordinator for NEXUS's "Protocolo de Recuperação e Integridade de Memória".
    /// Tracks recovered memory fragments (updated only when a fragment's narrative completes),
    /// manages floor passage unlock state, persists state via EcoSaveManager, and plays
    /// ECO/NEXUS dialogues through the shared MemoryFragmentOverlayUI.
    /// </summary>
    public class MemoryProtocolManager : MonoBehaviour
    {
        public static MemoryProtocolManager Instance { get; private set; }

        [Header("Reminder Settings")]
        [SerializeField] private float lockedGrateReminderCooldown = 4.0f;
        [SerializeField] private float lockedGrateReminderDuration = 3.2f;

        private readonly HashSet<string> recoveredFragments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<int> unlockedPassageFloors = new HashSet<int>();

        private bool protocolIntroPlayed;
        private bool pavimento2PuzzleIntroPlayed;
        private bool isDialoguePlaying;
        private float lastReminderUnscaledTime = -100f;
        private Coroutine activeDialogueRoutine;
        private Coroutine activeReminderRoutine;

        public bool ProtocolIntroPlayed => protocolIntroPlayed;
        public bool Pavimento2PuzzleIntroPlayed => pavimento2PuzzleIntroPlayed;
        public bool IsDialoguePlaying => isDialoguePlaying;
        public int TotalRecoveredCount => recoveredFragments.Count;

        public event Action<string> OnFragmentRecovered;
        public event Action<int> OnPassageUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            SyncFromSaveManager();
        }

        private void OnDestroy()
        {
            GamePauseManager.ReleasePause(this);
        }

        public void SyncFromSaveManager()
        {
            EcoSaveManager save = EcoSaveManager.Instance;
            if (save == null) return;

            SyncFragmentIfSaved(save, "frag_01_p4");
            SyncFragmentIfSaved(save, "frag_02_p3");
            SyncFragmentIfSaved(save, "frag_03_p3");
            SyncFragmentIfSaved(save, "frag_04_p2");
            SyncFragmentIfSaved(save, "frag_05_p2");
        }

        private void SyncFragmentIfSaved(EcoSaveManager save, string fragmentId)
        {
            if (save.IsFragmentCollected(fragmentId))
            {
                recoveredFragments.Add(fragmentId);
            }
        }

        public bool IsFragmentRecovered(string fragmentId)
        {
            if (string.IsNullOrEmpty(fragmentId)) return false;
            if (recoveredFragments.Contains(fragmentId)) return true;

            if (EcoSaveManager.Instance != null && EcoSaveManager.Instance.IsFragmentCollected(fragmentId))
            {
                recoveredFragments.Add(fragmentId);
                return true;
            }

            return false;
        }

        public int GetRecoveredCount(string[] requiredFragmentIds)
        {
            if (requiredFragmentIds == null || requiredFragmentIds.Length == 0) return 0;

            int count = 0;
            for (int i = 0; i < requiredFragmentIds.Length; i++)
            {
                if (IsFragmentRecovered(requiredFragmentIds[i]))
                {
                    count++;
                }
            }
            return count;
        }

        public bool AreAllRecovered(string[] requiredFragmentIds)
        {
            if (requiredFragmentIds == null || requiredFragmentIds.Length == 0) return true;
            return GetRecoveredCount(requiredFragmentIds) >= requiredFragmentIds.Length;
        }

        public void NotifyFragmentRecovered(string fragmentId)
        {
            if (string.IsNullOrEmpty(fragmentId)) return;

            bool added = recoveredFragments.Add(fragmentId);
            if (EcoSaveManager.Instance != null)
            {
                EcoSaveManager.Instance.MarkFragmentCollected(fragmentId);
            }

            if (added)
            {
                Debug.Log($"[MemoryProtocol] Fragmento recuperado: '{fragmentId}' (Total: {recoveredFragments.Count}/5)");
                OnFragmentRecovered?.Invoke(fragmentId);
            }
        }

        public void MarkProtocolIntroPlayed()
        {
            protocolIntroPlayed = true;
        }

        public void MarkPavimento2PuzzleIntroPlayed()
        {
            pavimento2PuzzleIntroPlayed = true;
        }

        public bool IsPassageUnlocked(int floorNumber)
        {
            return unlockedPassageFloors.Contains(floorNumber);
        }

        public void MarkPassageUnlocked(int floorNumber)
        {
            if (unlockedPassageFloors.Add(floorNumber))
            {
                Debug.Log($"[MemoryProtocol] Passagem do Pavimento 0{floorNumber} liberada pela NEXUS.");
                OnPassageUnlocked?.Invoke(floorNumber);
            }
        }

        public List<int> GetUnlockedPassageFloorsSnapshot()
        {
            return new List<int>(unlockedPassageFloors);
        }

        public void ApplySavedState(bool introPlayed, bool p2PuzzleIntroPlayed, List<int> savedUnlockedFloors, List<string> savedFragmentIds)
        {
            protocolIntroPlayed = introPlayed;
            pavimento2PuzzleIntroPlayed = p2PuzzleIntroPlayed;

            unlockedPassageFloors.Clear();
            if (savedUnlockedFloors != null)
            {
                for (int i = 0; i < savedUnlockedFloors.Count; i++)
                {
                    unlockedPassageFloors.Add(savedUnlockedFloors[i]);
                }
            }

            recoveredFragments.Clear();
            if (savedFragmentIds != null)
            {
                for (int i = 0; i < savedFragmentIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(savedFragmentIds[i]))
                    {
                        recoveredFragments.Add(savedFragmentIds[i]);
                    }
                }
            }
        }

        /// <summary>
        /// Plays a sequence of ECO/NEXUS dialogue lines via MemoryFragmentOverlayUI.
        /// Locks player movement, interaction, and combat while playing so the player
        /// clearly perceives the dialogue's importance and can press Space to advance lines.
        /// </summary>
        public bool PlayDialogueSequence(List<MemoryDialogueLine> lines, bool lockPlayerControl = true, Action onComplete = null)
        {
            if (isDialoguePlaying || lines == null || lines.Count == 0)
            {
                return false;
            }

            if (activeReminderRoutine != null)
            {
                StopCoroutine(activeReminderRoutine);
                activeReminderRoutine = null;
            }

            activeDialogueRoutine = StartCoroutine(PlayDialogueRoutine(lines, lockPlayerControl, onComplete));
            return true;
        }

        /// <summary>
        /// Shows a brief non-blocking NEXUS warning when ECO attempts to break a locked grate with Impact.
        /// </summary>
        public void ShowLockedGrateReminder()
        {
            if (isDialoguePlaying) return;
            if (Time.unscaledTime - lastReminderUnscaledTime < lockedGrateReminderCooldown) return;

            lastReminderUnscaledTime = Time.unscaledTime;
            if (activeReminderRoutine != null)
            {
                StopCoroutine(activeReminderRoutine);
            }
            activeReminderRoutine = StartCoroutine(ReminderRoutine(
                "NEXUS",
                MemoryProtocolDialogues.GetLockedGrateReminderText(),
                lockedGrateReminderDuration));
        }

        private IEnumerator PlayDialogueRoutine(List<MemoryDialogueLine> lines, bool lockPlayerControl, Action onComplete)
        {
            isDialoguePlaying = true;
            MemoryFragmentOverlayUI overlay = EnsureOverlay();

            PlayerController pc = null;
            PlayerInteractor pi = null;
            PlayerCombat combat = null;
            PlayerDash dash = null;
            PlayerWallRun wallRun = null;
            PlayerGrabhook grabhook = null;
            bool prevCombatEnabled = false;
            bool prevDashEnabled = false;
            bool prevWallRunEnabled = false;
            bool prevGrabhookEnabled = false;

            if (lockPlayerControl)
            {
                GamePauseManager.AcquirePause(this);
                pc = FindAnyObjectByType<PlayerController>();
                if (pc != null)
                {
                    pi = pc.GetComponent<PlayerInteractor>();
                    combat = pc.GetComponent<PlayerCombat>();
                    dash = pc.GetComponent<PlayerDash>();
                    wallRun = pc.GetComponent<PlayerWallRun>();
                    grabhook = pc.GetComponent<PlayerGrabhook>();

                    // Lock locomotion only so the player can still look around with the camera
                    pc.SetMovementLocked(true);
                    if (pi != null) pi.IsInteractionBlocked = true;
                    if (combat != null)
                    {
                        prevCombatEnabled = combat.enabled;
                        combat.enabled = false;
                    }
                    if (dash != null)
                    {
                        prevDashEnabled = dash.enabled;
                        dash.enabled = false;
                    }
                    if (wallRun != null)
                    {
                        prevWallRunEnabled = wallRun.enabled;
                        wallRun.enabled = false;
                    }
                    if (grabhook != null)
                    {
                        prevGrabhookEnabled = grabhook.enabled;
                        grabhook.enabled = false;
                    }
                }
            }

            for (int i = 0; i < lines.Count; i++)
            {
                MemoryDialogueLine line = lines[i];
                if (line == null) continue;

                overlay.ShowSubtitle(line.speaker, line.text, line.IsNexus);
                float clipLen = EcoAudioManager.Instance != null ? EcoAudioManager.Instance.PlayVoice(line.IsNexus, line.text) : 0f;
                float waitTime = clipLen > 0.1f ? Mathf.Max(line.durationSeconds, clipLen + 0.15f) : line.durationSeconds;
                yield return WaitSkippableBySpace(waitTime, lockPlayerControl);
                EcoAudioManager.Instance?.StopVoice();
                overlay.HideSubtitle();

                if (line.pauseAfterSeconds > 0f)
                {
                    yield return WaitSkippableBySpace(line.pauseAfterSeconds, lockPlayerControl);
                }
            }

            overlay.HideSubtitle();
            overlay.HideAllImmediate();

            if (lockPlayerControl)
            {
                if (pc != null)
                {
                    if (combat != null) combat.enabled = prevCombatEnabled;
                    if (dash != null) dash.enabled = prevDashEnabled;
                    if (wallRun != null) wallRun.enabled = prevWallRunEnabled;
                    if (grabhook != null) grabhook.enabled = prevGrabhookEnabled;
                    if (pi != null) pi.IsInteractionBlocked = false;
                    pc.SetMovementLocked(false);
                }
                GamePauseManager.ReleasePause(this);
            }

            isDialoguePlaying = false;
            activeDialogueRoutine = null;
            onComplete?.Invoke();
        }

        private IEnumerator ReminderRoutine(string speaker, string text, float duration)
        {
            MemoryFragmentOverlayUI overlay = EnsureOverlay();
            overlay.ShowSubtitle(speaker, text, true);
            float clipLen = EcoAudioManager.Instance != null ? EcoAudioManager.Instance.PlayVoice(true, text) : 0f;
            float waitTime = clipLen > 0.1f ? Mathf.Max(duration, clipLen + 0.2f) : duration;

            float elapsed = 0f;
            while (elapsed < waitTime && !isDialoguePlaying)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!isDialoguePlaying)
            {
                overlay.HideSubtitle();
                overlay.HideAllImmediate();
            }

            activeReminderRoutine = null;
        }

        private static IEnumerator WaitSkippableBySpace(float duration, bool allowSpaceSkip)
        {
            float elapsed = 0f;
            const float minGuard = 0.22f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (allowSpaceSkip && elapsed >= minGuard && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    yield break;
                }
                yield return null;
            }
        }

        private static MemoryFragmentOverlayUI EnsureOverlay()
        {
            if (MemoryFragmentOverlayUI.Instance != null) return MemoryFragmentOverlayUI.Instance;
            MemoryFragmentOverlayUI found = FindAnyObjectByType<MemoryFragmentOverlayUI>();
            if (found != null) return found;
            GameObject go = new GameObject("MemoryFragmentOverlayUI");
            return go.AddComponent<MemoryFragmentOverlayUI>();
        }
    }
}
