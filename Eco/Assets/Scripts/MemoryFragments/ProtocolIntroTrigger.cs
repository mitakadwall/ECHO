using UnityEngine;
using Eco.Cutscene;
using Eco.Player;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Invisible trigger placed just outside Sala 5A (Câmara de Quarentena) in Pavimento 05.
    /// Fires once after the opening wake-up cutscene when ECO steps out into the corridor,
    /// locking movement while NEXUS presents the "Protocolo de Recuperação e Integridade de Memória".
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ProtocolIntroTrigger : MonoBehaviour
    {
        [SerializeField] private bool lockPlayerDuringDialogue = true;

        private bool hasTriggered;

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
            if (MemoryProtocolManager.Instance != null && MemoryProtocolManager.Instance.ProtocolIntroPlayed)
            {
                hasTriggered = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayerCollider(other)) return;
            TryTriggerIntro();
        }

        public bool TryTriggerIntro()
        {
            if (hasTriggered) return false;

            MemoryProtocolManager manager = EnsureProtocolManager();
            if (manager.ProtocolIntroPlayed || manager.IsDialoguePlaying) return false;

            IntroWakeCutsceneController intro = FindAnyObjectByType<IntroWakeCutsceneController>();
            if (intro != null && intro.IsPlaying) return false;

            hasTriggered = true;
            manager.MarkProtocolIntroPlayed();

            bool started = manager.PlayDialogueSequence(
                MemoryProtocolDialogues.GetPavimento5Intro(),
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
