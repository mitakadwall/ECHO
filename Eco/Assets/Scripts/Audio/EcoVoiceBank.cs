using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eco.Audio
{
    [Serializable]
    public class EcoVoiceEntry
    {
        public bool isNexus;
        [TextArea(1, 3)]
        public string lineText;
        public AudioClip clip;
    }

    /// <summary>
    /// Lookup bank mapping every spoken NEXUS (77) and ECO (42) subtitle line to its exact AudioClip.
    /// Auto-loaded from Resources/EcoVoiceBank.asset by EcoAudioManager.
    /// </summary>
    [CreateAssetMenu(fileName = "EcoVoiceBank", menuName = "ECHO/Audio/Voice Bank")]
    public class EcoVoiceBank : ScriptableObject
    {
        [SerializeField] private List<EcoVoiceEntry> entries = new List<EcoVoiceEntry>();

        private Dictionary<string, AudioClip> lookup;

        public List<EcoVoiceEntry> Entries => entries;

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            lookup = new Dictionary<string, AudioClip>(entries.Count, StringComparer.Ordinal);
            foreach (EcoVoiceEntry e in entries)
            {
                if (e != null && e.clip != null && !string.IsNullOrWhiteSpace(e.lineText))
                {
                    lookup[MakeKey(e.isNexus, e.lineText)] = e.clip;
                }
            }
        }

        public bool TryGetClip(bool isNexus, string lineText, out AudioClip clip)
        {
            if (lookup == null) RebuildLookup();
            if (string.IsNullOrWhiteSpace(lineText))
            {
                clip = null;
                return false;
            }
            return lookup.TryGetValue(MakeKey(isNexus, lineText), out clip) && clip != null;
        }

        public static string MakeKey(bool isNexus, string text)
        {
            string normalized = (text ?? string.Empty).Trim().Replace("\r", "").Replace("\n", " ");
            while (normalized.Contains("  ")) normalized = normalized.Replace("  ", " ");
            return (isNexus ? "N:" : "E:") + normalized.ToLowerInvariant();
        }
    }
}
