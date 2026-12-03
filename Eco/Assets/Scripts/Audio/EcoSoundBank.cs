using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eco.Audio
{
    [Serializable]
    public class EcoSoundEntry
    {
        public EcoSoundId id;
        public AudioClip clip;
        public EcoAudioCategory category = EcoAudioCategory.SFX;
        [Range(0f, 1.5f)] public float volume = 0.85f;
        [Range(0.5f, 1.5f)] public float pitchMin = 0.96f;
        [Range(0.5f, 1.5f)] public float pitchMax = 1.04f;
        public bool isLoop;
        public bool spatial3D = true;
        public float minDistance = 2.5f;
        public float maxDistance = 26f;
    }

    [CreateAssetMenu(fileName = "EcoSoundBank", menuName = "ECHO/Audio/Sound Bank")]
    public class EcoSoundBank : ScriptableObject
    {
        [SerializeField] private List<EcoSoundEntry> entries = new List<EcoSoundEntry>();

        private Dictionary<EcoSoundId, EcoSoundEntry> lookup;

        public List<EcoSoundEntry> Entries => entries;

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            lookup = new Dictionary<EcoSoundId, EcoSoundEntry>(entries.Count);
            foreach (EcoSoundEntry e in entries)
            {
                if (e != null && e.id != EcoSoundId.None)
                {
                    lookup[e.id] = e;
                }
            }
        }

        public bool TryGet(EcoSoundId id, out EcoSoundEntry entry)
        {
            if (lookup == null) RebuildLookup();
            return lookup.TryGetValue(id, out entry) && entry != null && entry.clip != null;
        }
    }
}
