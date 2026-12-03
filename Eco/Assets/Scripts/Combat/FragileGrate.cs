using UnityEngine;
using Eco.Audio;
using Eco.MemoryFragments;

namespace Eco.Combat
{
    /// <summary>
    /// Fragile metal grate that blocks a passage until shattered by an Impact strike.
    /// Regular melee attacks do not break it.
    /// When gated by NEXUS's Memory Recovery Protocol (startsUnlocked = false),
    /// Impact strikes will not shatter the grate until SetPassageUnlocked(true) is called.
    /// </summary>
    public class FragileGrate : MonoBehaviour, IImpactTarget
    {
        [SerializeField] private float breakThreshold = 10f;
        [SerializeField] private bool destroyOnBreak = false;
        [SerializeField] private bool startsUnlocked = true;

        private bool isBroken;
        private bool passageUnlocked;

        public bool IsBroken => isBroken;
        public bool IsPassageUnlocked => passageUnlocked;

        private void Awake()
        {
            passageUnlocked = startsUnlocked;
        }

        public void ConfigureStartsUnlocked(bool unlocked)
        {
            startsUnlocked = unlocked;
            passageUnlocked = unlocked;
        }

        public void SetPassageUnlocked(bool unlocked)
        {
            passageUnlocked = unlocked;
        }

        public void ReceiveImpact(float impactDamage, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (isBroken || impactDamage < breakThreshold) return;

            if (!passageUnlocked)
            {
                EcoAudioManager.Instance?.Play3D(EcoSoundId.FragileGrateLocked, hitPoint);
                Debug.Log($"[FragileGrate] '{name}' bloqueada pelo Protocolo de Memória da NEXUS — Impacto recusado.");
                if (MemoryProtocolManager.Instance != null)
                {
                    MemoryProtocolManager.Instance.ShowLockedGrateReminder();
                }
                return;
            }

            isBroken = true;
            EcoAudioManager.Instance?.Play3D(EcoSoundId.FragileGrateBreak, hitPoint);
            Debug.Log($"[FragileGrate] '{name}' shattered by Impact!");

            if (destroyOnBreak)
            {
                Destroy(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
