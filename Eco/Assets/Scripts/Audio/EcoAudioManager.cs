using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eco.Audio
{
    /// <summary>
    /// Centralized persistent audio manager for ECHO.
    /// Auto-bootstraps via RuntimeInitializeOnLoadMethod so audio works from any scene
    /// (MainMenu, Tutorial, Gameplay) using pooled 2D/3D AudioSources, category mixing,
    /// active follow-loops, and smooth music/ambience crossfading.
    /// </summary>
    public class EcoAudioManager : MonoBehaviour
    {
        public static EcoAudioManager Instance { get; private set; }

        [Header("Sound Bank")]
        [SerializeField] private EcoSoundBank soundBank;
        [SerializeField] private EcoVoiceBank voiceBank;

        [Header("Balanced Category Volumes")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.92f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.88f;
        [SerializeField, Range(0f, 1f)] private float uiVolume = 0.72f;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.34f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.32f;
        [SerializeField, Range(0f, 1f)] private float voiceVolume = 0.96f;

        private const int Pool2DSize = 10;
        private const int Pool3DSize = 20;

        private readonly List<AudioSource> pool2D = new List<AudioSource>(Pool2DSize);
        private readonly List<AudioSource> pool3D = new List<AudioSource>(Pool3DSize);
        private readonly Dictionary<EcoSoundId, float> lastPlayTime = new Dictionary<EcoSoundId, float>();

        private class ActiveLoop
        {
            public object owner;
            public EcoSoundId id;
            public AudioSource source;
            public Transform followTarget;
            public EcoSoundEntry entry;
            public float volumeScale;
        }

        private readonly List<ActiveLoop> activeLoops = new List<ActiveLoop>();

        // Music & Ambience channels
        private AudioSource musicA;
        private AudioSource musicB;
        private bool musicAIsCurrent = true;
        private EcoMusicState currentMusicState = EcoMusicState.None;
        private float musicFadeDuration = 1.4f;
        private float musicFadeTimer;
        private float musicTargetVolume;

        private AudioSource ambienceSource;
        private float ambienceTargetVolume;
        private float ambienceFadeSpeed = 1.2f;

        private AudioSource voiceSource;
        private float voiceDuckFactor = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;

            EcoAudioManager existing = FindAnyObjectByType<EcoAudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            GameObject go = new GameObject("EcoAudioManager");
            go.AddComponent<EcoAudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (soundBank == null)
            {
                soundBank = Resources.Load<EcoSoundBank>("EcoSoundBank");
            }
            if (voiceBank == null)
            {
                voiceBank = Resources.Load<EcoVoiceBank>("EcoVoiceBank");
            }

            InitializePools();
            InitializeMusicAndAmbience();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            ApplySceneAudioDefaults(SceneManager.GetActiveScene().name);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateVoiceDucking(dt);
            UpdateMusicCrossfade(dt);
            UpdateAmbienceFade(dt);
            UpdateActiveLoops();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopAllLoops();
            ApplySceneAudioDefaults(scene.name);
        }

        private void ApplySceneAudioDefaults(string sceneName)
        {
            string lower = (sceneName ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("menu"))
            {
                SetAmbienceEnabled(false, 0.8f);
                SetMusic(EcoMusicState.MenuExploration, 1.2f);
            }
            else
            {
                SetAmbienceEnabled(true, 1.2f);
                SetMusic(EcoMusicState.MenuExploration, 1.5f);
            }
        }

        private void InitializePools()
        {
            for (int i = 0; i < Pool2DSize; i++)
            {
                AudioSource src = CreateChildSource($"Pool2D_{i}", spatial3D: false);
                pool2D.Add(src);
            }

            for (int i = 0; i < Pool3DSize; i++)
            {
                AudioSource src = CreateChildSource($"Pool3D_{i}", spatial3D: true);
                pool3D.Add(src);
            }
        }

        private void InitializeMusicAndAmbience()
        {
            musicA = CreateChildSource("MusicA", spatial3D: false);
            musicA.loop = true;
            musicA.volume = 0f;

            musicB = CreateChildSource("MusicB", spatial3D: false);
            musicB.loop = true;
            musicB.volume = 0f;

            ambienceSource = CreateChildSource("AmbienceLoop", spatial3D: false);
            ambienceSource.loop = true;
            ambienceSource.volume = 0f;

            voiceSource = CreateChildSource("VoiceChannel", spatial3D: false);
            voiceSource.loop = false;
            voiceSource.volume = masterVolume * voiceVolume;
        }

        private AudioSource CreateChildSource(string objName, bool spatial3D)
        {
            GameObject child = new GameObject(objName);
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.dopplerLevel = 0f;
            src.spatialBlend = spatial3D ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2.5f;
            src.maxDistance = 28f;
            return src;
        }

        // =========================================================================
        // Public Playback API
        // =========================================================================

        public void Play2D(EcoSoundId id, float volumeScale = 1f, float pitchOverride = -1f, float minInterval = 0.035f)
        {
            if (soundBank == null || !soundBank.TryGet(id, out EcoSoundEntry entry)) return;
            if (!CanPlayNow(id, minInterval)) return;

            AudioSource src = GetAvailableSource(pool2D);
            ConfigureOneShotSource(src, entry, volumeScale, pitchOverride, spatial3D: false, Vector3.zero);
            src.Play();
        }

        public void Play3D(EcoSoundId id, Vector3 worldPos, float volumeScale = 1f, float pitchOverride = -1f, float minInterval = 0.04f)
        {
            if (soundBank == null || !soundBank.TryGet(id, out EcoSoundEntry entry)) return;
            if (!CanPlayNow(id, minInterval)) return;

            AudioSource src = GetAvailableSource(pool3D);
            ConfigureOneShotSource(src, entry, volumeScale, pitchOverride, spatial3D: true, worldPos);
            src.Play();
        }

        public void StartLoop(object owner, EcoSoundId id, Transform followTarget = null, float volumeScale = 1f, bool force2D = false)
        {
            if (owner == null || soundBank == null || !soundBank.TryGet(id, out EcoSoundEntry entry)) return;

            for (int i = 0; i < activeLoops.Count; i++)
            {
                if (ReferenceEquals(activeLoops[i].owner, owner) && activeLoops[i].id == id)
                {
                    activeLoops[i].volumeScale = volumeScale;
                    activeLoops[i].followTarget = followTarget;
                    if (!activeLoops[i].source.isPlaying) activeLoops[i].source.Play();
                    return;
                }
            }

            bool is3D = !force2D && entry.spatial3D && followTarget != null;
            AudioSource src = CreateChildSource($"Loop_{id}", spatial3D: is3D);
            src.clip = entry.clip;
            src.loop = true;
            src.minDistance = entry.minDistance;
            src.maxDistance = entry.maxDistance;
            src.pitch = 1f;
            src.volume = ComputeEffectiveVolume(entry, volumeScale);
            if (followTarget != null) src.transform.position = followTarget.position;
            src.Play();

            activeLoops.Add(new ActiveLoop
            {
                owner = owner,
                id = id,
                source = src,
                followTarget = followTarget,
                entry = entry,
                volumeScale = volumeScale
            });
        }

        public void UpdateLoop(object owner, EcoSoundId id, float volumeScale, float pitch = 1f)
        {
            if (owner == null) return;
            for (int i = 0; i < activeLoops.Count; i++)
            {
                ActiveLoop loop = activeLoops[i];
                if (ReferenceEquals(loop.owner, owner) && loop.id == id)
                {
                    loop.volumeScale = volumeScale;
                    if (loop.source != null)
                    {
                        loop.source.volume = ComputeEffectiveVolume(loop.entry, volumeScale);
                        loop.source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
                    }
                    return;
                }
            }
        }

        public void StopLoop(object owner, EcoSoundId id)
        {
            if (owner == null) return;
            for (int i = activeLoops.Count - 1; i >= 0; i--)
            {
                ActiveLoop loop = activeLoops[i];
                if (ReferenceEquals(loop.owner, owner) && loop.id == id)
                {
                    if (loop.source != null)
                    {
                        loop.source.Stop();
                        Destroy(loop.source.gameObject);
                    }
                    activeLoops.RemoveAt(i);
                }
            }
        }

        public void StopAllLoops()
        {
            for (int i = activeLoops.Count - 1; i >= 0; i--)
            {
                if (activeLoops[i].source != null)
                {
                    activeLoops[i].source.Stop();
                    Destroy(activeLoops[i].source.gameObject);
                }
            }
            activeLoops.Clear();
        }

        public void SetAmbienceEnabled(bool enabled, float fadeSeconds = 1.2f)
        {
            ambienceFadeSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);

            if (!enabled)
            {
                ambienceTargetVolume = 0f;
                return;
            }

            if (soundBank != null && soundBank.TryGet(EcoSoundId.AmbienceComplexLoop, out EcoSoundEntry entry))
            {
                if (ambienceSource.clip != entry.clip)
                {
                    ambienceSource.clip = entry.clip;
                }
                if (!ambienceSource.isPlaying) ambienceSource.Play();
                ambienceTargetVolume = ComputeEffectiveVolume(entry, 1f);
            }
        }

        public void SetMusic(EcoMusicState state, float fadeSeconds = 1.4f)
        {
            if (state == currentMusicState && (state == EcoMusicState.None || GetActiveMusicSource().isPlaying))
            {
                return;
            }

            currentMusicState = state;
            musicFadeDuration = Mathf.Max(0.05f, fadeSeconds);
            musicFadeTimer = 0f;

            AudioSource incoming = musicAIsCurrent ? musicB : musicA;
            musicAIsCurrent = !musicAIsCurrent;

            EcoSoundId musicId = state switch
            {
                EcoMusicState.MenuExploration => EcoSoundId.MusicMenuExploration,
                EcoMusicState.CombatBoss => EcoSoundId.MusicCombatBoss,
                EcoMusicState.EndgameCredits => EcoSoundId.MusicEndgameCredits,
                _ => EcoSoundId.None
            };

            if (musicId == EcoSoundId.None || soundBank == null || !soundBank.TryGet(musicId, out EcoSoundEntry entry))
            {
                incoming.Stop();
                incoming.clip = null;
                musicTargetVolume = 0f;
                return;
            }

            incoming.clip = entry.clip;
            incoming.volume = 0f;
            incoming.Play();
            musicTargetVolume = ComputeEffectiveVolume(entry, 1f);
        }

        /// <summary>
        /// Plays the dubbed voice clip matching (isNexus, lineText) and returns the clip duration in seconds (0 if not found).
        /// Automatically ducks music softly while the voice is playing.
        /// </summary>
        public float PlayVoice(bool isNexus, string lineText)
        {
            if (voiceSource == null) return 0f;
            if (voiceBank == null) voiceBank = Resources.Load<EcoVoiceBank>("EcoVoiceBank");
            if (voiceBank == null || !voiceBank.TryGetClip(isNexus, lineText, out AudioClip clip)) return 0f;

            voiceSource.Stop();
            voiceSource.clip = clip;
            voiceSource.volume = Mathf.Clamp01(masterVolume * voiceVolume);
            voiceSource.pitch = 1f;
            voiceSource.Play();
            return clip.length;
        }

        public void StopVoice()
        {
            if (voiceSource != null && voiceSource.isPlaying)
            {
                voiceSource.Stop();
            }
        }

        public void SilenceAllForBlackout(float fadeSeconds = 0.6f)
        {
            StopVoice();
            SetMusic(EcoMusicState.None, fadeSeconds);
            SetAmbienceEnabled(false, fadeSeconds);
            StopAllLoops();
        }

        // =========================================================================
        // Internal Helpers
        // =========================================================================

        private AudioSource GetActiveMusicSource() => musicAIsCurrent ? musicA : musicB;
        private AudioSource GetOutgoingMusicSource() => musicAIsCurrent ? musicB : musicA;

        private void UpdateVoiceDucking(float dt)
        {
            bool speaking = voiceSource != null && voiceSource.isPlaying;
            float targetDuck = speaking ? 0.35f : 1f;
            float speed = speaking ? 6.0f : 2.2f;
            voiceDuckFactor = Mathf.MoveTowards(voiceDuckFactor, targetDuck, dt * speed);

            if (musicFadeTimer >= musicFadeDuration)
            {
                AudioSource active = GetActiveMusicSource();
                if (active != null && active.clip != null && active.isPlaying)
                {
                    active.volume = musicTargetVolume * voiceDuckFactor;
                }
            }
        }

        private void UpdateMusicCrossfade(float dt)
        {
            if (musicFadeTimer < musicFadeDuration)
            {
                musicFadeTimer = Mathf.Min(musicFadeDuration, musicFadeTimer + dt);
                float u = musicFadeDuration > 0.001f ? (musicFadeTimer / musicFadeDuration) : 1f;

                AudioSource active = GetActiveMusicSource();
                AudioSource outgoing = GetOutgoingMusicSource();

                if (active != null && active.clip != null)
                {
                    active.volume = Mathf.Lerp(active.volume, musicTargetVolume * voiceDuckFactor, u);
                }
                if (outgoing != null && outgoing.isPlaying)
                {
                    outgoing.volume = Mathf.MoveTowards(outgoing.volume, 0f, dt / musicFadeDuration);
                    if (outgoing.volume <= 0.001f)
                    {
                        outgoing.Stop();
                    }
                }
            }
        }

        private void UpdateAmbienceFade(float dt)
        {
            if (ambienceSource == null) return;
            ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, ambienceTargetVolume, dt * ambienceFadeSpeed * Mathf.Max(0.25f, ambienceVolume));
            if (ambienceTargetVolume <= 0.001f && ambienceSource.volume <= 0.001f && ambienceSource.isPlaying)
            {
                ambienceSource.Stop();
            }
        }

        private void UpdateActiveLoops()
        {
            for (int i = activeLoops.Count - 1; i >= 0; i--)
            {
                ActiveLoop loop = activeLoops[i];
                bool ownerDead = loop.owner == null || (loop.owner is Object uObj && uObj == null);
                if (ownerDead || loop.source == null)
                {
                    if (loop.source != null)
                    {
                        loop.source.Stop();
                        Destroy(loop.source.gameObject);
                    }
                    activeLoops.RemoveAt(i);
                    continue;
                }

                if (loop.followTarget != null)
                {
                    loop.source.transform.position = loop.followTarget.position;
                }
            }
        }

        private bool CanPlayNow(EcoSoundId id, float minInterval)
        {
            if (minInterval <= 0f) return true;
            float now = Time.unscaledTime;
            if (lastPlayTime.TryGetValue(id, out float last) && now - last < minInterval)
            {
                return false;
            }
            lastPlayTime[id] = now;
            return true;
        }

        private AudioSource GetAvailableSource(List<AudioSource> pool)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].isPlaying) return pool[i];
            }
            return pool[0];
        }

        private void ConfigureOneShotSource(
            AudioSource src,
            EcoSoundEntry entry,
            float volumeScale,
            float pitchOverride,
            bool spatial3D,
            Vector3 worldPos)
        {
            src.clip = entry.clip;
            src.loop = false;
            src.spatialBlend = spatial3D ? 1f : 0f;
            src.minDistance = entry.minDistance;
            src.maxDistance = entry.maxDistance;
            if (spatial3D) src.transform.position = worldPos;
            src.volume = ComputeEffectiveVolume(entry, volumeScale);
            src.pitch = pitchOverride > 0f
                ? Mathf.Clamp(pitchOverride, 0.5f, 2f)
                : Random.Range(entry.pitchMin, entry.pitchMax);
        }

        private float ComputeEffectiveVolume(EcoSoundEntry entry, float scale)
        {
            float catVol = entry.category switch
            {
                EcoAudioCategory.SFX => sfxVolume,
                EcoAudioCategory.UI => uiVolume,
                EcoAudioCategory.Ambience => ambienceVolume,
                EcoAudioCategory.Music => musicVolume,
                _ => 1f
            };
            return Mathf.Clamp01(masterVolume * catVol * entry.volume * scale);
        }
    }
}
