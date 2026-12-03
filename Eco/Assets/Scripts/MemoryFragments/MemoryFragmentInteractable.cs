using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Eco.Audio;
using Eco.Core;
using Eco.Interaction;
using Eco.Player;
using Eco.Save;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Single-use interactive Memory Fragment attached to frag P4, frag P3, frag 2 P3, frag P2, and frag 2 P2.
    /// Locks player control cleanly, triggers fragment-specific visual effects, plays ECO/NEXUS subtitles
    /// (with Space to advance a line), marks the fragment as corrupted/used (persisted in EcoSaveManager),
    /// and restores full control to the player.
    /// </summary>
    public class MemoryFragmentInteractable : MonoBehaviour, IInteractable
    {
        [Header("Fragment Identity")]
        [SerializeField] private MemoryFragmentKind fragmentKind = MemoryFragmentKind.Frag01_PrimeiroRegistro;
        [SerializeField] private MemoryFragmentDefinition definition;

        [Header("Scene Effects (Optional)")]
        [SerializeField] private Light localEffectLight;
        [SerializeField] private Light[] oscillatingFloorLights;

        [Header("Glow Colors")]
        [SerializeField] private Color idleCyanColor = new Color(0.10f, 0.90f, 1.0f);
        [SerializeField] private Color activeBlueColor = new Color(0.08f, 0.68f, 1.0f);
        [SerializeField] private Color corruptedAmberColor = new Color(0.65f, 0.28f, 0.08f);

        [Header("Idle Animation")]
        [SerializeField] private bool enableFloating = true;
        [SerializeField] private float floatAmplitude = 0.14f;
        [SerializeField] private float floatFrequency = 1.6f;
        [SerializeField] private bool enableRotation = true;
        [SerializeField] private float idleRotationSpeed = 28f;
        [SerializeField] private float proximityRotationBonus = 32f;
        [SerializeField] private float settleSpeed = 3.5f;

        [Header("Proximity Light & Glow")]
        [SerializeField] private bool enableProximityLight = true;
        [SerializeField] private float proximityMaxDistance = 8.0f;
        [SerializeField] private float proximityMinDistance = 2.0f;
        [SerializeField] private float idleLightIntensity = 0.65f;
        [SerializeField] private float proximityLightIntensity = 2.6f;
        [SerializeField] private float idleEmissionBase = 1.35f;
        [SerializeField] private float idleEmissionPulseAmplitude = 0.55f;
        [SerializeField] private float proximityEmissionBonus = 1.65f;
        [SerializeField] private float proximitySmoothSpeed = 5.0f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Renderer meshRenderer;
        private MaterialPropertyBlock propBlock;
        private int glowMaterialIndex = -1;
        private bool isActivated;
        private bool isPlaying;

        private Vector3 baseWorldPosition;
        private Quaternion baseWorldRotation;
        private float phaseOffset;
        private float accumulatedSpinAngle;
        private float pulsePhase;
        private float currentProximityFactor;
        private Transform playerTransform;

        public MemoryFragmentKind FragmentKind => fragmentKind;
        public MemoryFragmentDefinition Definition => definition;
        public bool IsActivated => isActivated;
        public bool IsPlaying => isPlaying;

        public string PromptText => "Acessar Fragmento de Memória";

        public void Configure(MemoryFragmentKind kind, Light localLight, Light[] floorLights)
        {
            fragmentKind = kind;
            definition = MemoryFragmentPresets.Create(kind);
            localEffectLight = localLight;
            oscillatingFloorLights = floorLights;
        }

        private void Awake()
        {
            meshRenderer = GetComponent<Renderer>();
            propBlock = new MaterialPropertyBlock();

            baseWorldPosition = transform.position;
            baseWorldRotation = transform.rotation;
            // Deterministic phase offset from world position so fragments float out of sync naturally
            phaseOffset = Mathf.Abs(baseWorldPosition.x * 1.37f + baseWorldPosition.y * 0.73f + baseWorldPosition.z * 1.91f) % (Mathf.PI * 2f);
            pulsePhase = phaseOffset;

            if (definition == null || string.IsNullOrEmpty(definition.fragmentId) || definition.dialogue == null || definition.dialogue.Count == 0)
            {
                definition = MemoryFragmentPresets.Create(fragmentKind);
            }

            DetectGlowMaterialSlot();
        }

        private void Start()
        {
            ResolvePlayerTransform();

            if (EcoSaveManager.Instance != null && EcoSaveManager.Instance.IsFragmentCollected(definition.fragmentId))
            {
                isActivated = true;
                if (localEffectLight != null) localEffectLight.enabled = false;
                ApplyPostEventVisualState();
                return;
            }

            if (localEffectLight != null)
            {
                if (enableProximityLight)
                {
                    localEffectLight.color = idleCyanColor;
                    localEffectLight.intensity = idleLightIntensity;
                    localEffectLight.enabled = true;
                }
                else
                {
                    localEffectLight.enabled = false;
                }
            }
        }

        private void OnDestroy()
        {
            EcoAudioManager.Instance?.StopLoop(this, EcoSoundId.MemoryFragmentHum);
            GamePauseManager.ReleasePause(this);
        }

        private void Update()
        {
            if (!isActivated && !isPlaying)
            {
                UpdateProximityFactor();
                UpdateIdleTransform(currentProximityFactor);

                if (currentProximityFactor > 0.02f)
                {
                    EcoAudioManager.Instance?.StartLoop(this, EcoSoundId.MemoryFragmentHum, transform, Mathf.Lerp(0.2f, 1.0f, currentProximityFactor));
                    EcoAudioManager.Instance?.UpdateLoop(this, EcoSoundId.MemoryFragmentHum, Mathf.Lerp(0.2f, 1.0f, currentProximityFactor), Mathf.Lerp(0.95f, 1.08f, currentProximityFactor));
                }
                else
                {
                    EcoAudioManager.Instance?.StopLoop(this, EcoSoundId.MemoryFragmentHum);
                }

                float pulseSpeed = Mathf.Lerp(2.6f, 4.4f, currentProximityFactor);
                pulsePhase = (pulsePhase + pulseSpeed * Time.deltaTime) % (Mathf.PI * 2f);
                float pulseWave = 0.5f + 0.5f * Mathf.Sin(pulsePhase);
                float emissionIntensity = idleEmissionBase
                    + idleEmissionPulseAmplitude * pulseWave
                    + proximityEmissionBonus * currentProximityFactor;

                if (glowMaterialIndex >= 0)
                {
                    ApplyGlow(idleCyanColor, emissionIntensity);
                }

                if (enableProximityLight && localEffectLight != null)
                {
                    if (!localEffectLight.enabled) localEffectLight.enabled = true;
                    localEffectLight.color = idleCyanColor;
                    float targetIntensity = Mathf.Lerp(idleLightIntensity, proximityLightIntensity, currentProximityFactor);
                    float lightPulse = 0.90f + 0.10f * pulseWave;
                    localEffectLight.intensity = targetIntensity * lightPulse;
                }
            }
            else if (isPlaying)
            {
                EcoAudioManager.Instance?.StopLoop(this, EcoSoundId.MemoryFragmentHum);
                // Keep a steady, heightened levitation while the memory sequence is playing
                UpdateIdleTransform(1f);
            }
            else
            {
                EcoAudioManager.Instance?.StopLoop(this, EcoSoundId.MemoryFragmentHum);
                // Activated/collected: smoothly settle back to base position and keep light off
                if (enableFloating)
                {
                    transform.position = Vector3.Lerp(transform.position, baseWorldPosition, Time.deltaTime * settleSpeed);
                }

                if (localEffectLight != null && localEffectLight.enabled)
                {
                    localEffectLight.enabled = false;
                }

                if (glowMaterialIndex >= 0 && fragmentKind == MemoryFragmentKind.Frag02_RegistroDeAusencia)
                {
                    // Fragmento 02 returns to dim flickering corrupted state
                    float flicker = Random.value < 0.08f ? 0.15f : 0.45f;
                    ApplyGlow(corruptedAmberColor, flicker);
                }
            }
        }

        private void ResolvePlayerTransform()
        {
            if (playerTransform != null) return;

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                return;
            }

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
            }
        }

        private void UpdateProximityFactor()
        {
            if (playerTransform == null)
            {
                ResolvePlayerTransform();
            }

            float targetProximity = 0f;
            if (playerTransform != null)
            {
                float maxDist = Mathf.Max(proximityMaxDistance, proximityMinDistance + 0.01f);
                float dist = Vector3.Distance(baseWorldPosition, playerTransform.position);
                float linear = Mathf.InverseLerp(maxDist, proximityMinDistance, dist);
                targetProximity = Mathf.SmoothStep(0f, 1f, linear);
            }

            currentProximityFactor = Mathf.Lerp(currentProximityFactor, targetProximity, Time.deltaTime * proximitySmoothSpeed);
        }

        private void UpdateIdleTransform(float proximityFactor)
        {
            float t = isPlaying ? Time.unscaledTime : Time.time;
            float dt = isPlaying ? Time.unscaledDeltaTime : Time.deltaTime;

            if (enableFloating)
            {
                float bobOffset = Mathf.Sin(t * floatFrequency + phaseOffset) * floatAmplitude;
                transform.position = baseWorldPosition + Vector3.up * bobOffset;
            }

            if (enableRotation)
            {
                float spinSpeed = idleRotationSpeed + proximityRotationBonus * proximityFactor;
                accumulatedSpinAngle = (accumulatedSpinAngle + spinSpeed * dt) % 360f;
                // Rotate around World Y to preserve each fragment's artistic scene tilt
                transform.rotation = Quaternion.AngleAxis(accumulatedSpinAngle, Vector3.up) * baseWorldRotation;
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            return !isActivated && !isPlaying && interactor != null;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            StartCoroutine(PlayFragmentRoutine(interactor));
        }

        private IEnumerator PlayFragmentRoutine(GameObject interactor)
        {
            isPlaying = true;
            isActivated = true;
            GamePauseManager.AcquirePause(this);

            MemoryFragmentOverlayUI overlay = EnsureOverlay();
            PlayerController pc = interactor.GetComponent<PlayerController>();
            PlayerInteractor pi = interactor.GetComponent<PlayerInteractor>();
            CinemachineCamera playerVcam = FindPlayerVcam(interactor);
            float origFov = playerVcam != null ? playerVcam.Lens.FieldOfView : 70f;

            // Lock movement cleanly while keeping cursor hidden (no external menu)
            if (pc != null) pc.SetControlLocked(true);
            if (pi != null) pi.IsInteractionBlocked = true;
            Cursor.visible = false;

            // Capture Pavimento 2 light intensities if Fragmento 05 oscillates them
            float[] origFloorLightIntensities = null;
            Coroutine flickerRoutine = null;
            if (fragmentKind == MemoryFragmentKind.Frag05_AOrigem && oscillatingFloorLights != null && oscillatingFloorLights.Length > 0)
            {
                origFloorLightIntensities = new float[oscillatingFloorLights.Length];
                for (int i = 0; i < oscillatingFloorLights.Length; i++)
                {
                    origFloorLightIntensities[i] = oscillatingFloorLights[i] != null ? oscillatingFloorLights[i].intensity : 3.8f;
                }
                flickerRoutine = StartCoroutine(OscillateFloorLightsRoutine(origFloorLightIntensities));
            }

            // =========================================================================
            // Fragment-Specific Opening Visuals
            // =========================================================================
            ApplyGlow(activeBlueColor, 3.6f);
            if (localEffectLight != null)
            {
                localEffectLight.enabled = true;
                localEffectLight.color = (fragmentKind == MemoryFragmentKind.Frag04_ONome) ? activeBlueColor : idleCyanColor;
                localEffectLight.intensity = (fragmentKind == MemoryFragmentKind.Frag04_ONome) ? 5.2f : 2.6f;
            }

            switch (fragmentKind)
            {
                case MemoryFragmentKind.Frag01_PrimeiroRegistro:
                    // [HOOK DE ÁUDIO FUTURO: som de esteiras operando + interferência]
                    overlay.SetDistortion(0.45f);
                    overlay.ShowDataPanel(definition.headerTag, definition.corruptedDisplayText, false);
                    yield return StartCoroutine(overlay.PlayAbstractMemoryFlashesRoutine());
                    break;

                case MemoryFragmentKind.Frag02_RegistroDeAusencia:
                    // [HOOK DE ÁUDIO FUTURO: ruído de abertura da cápsula vazia]
                    overlay.SetDistortion(0.32f);
                    overlay.ShowDataPanel(definition.headerTag, definition.corruptedDisplayText, false);
                    yield return WaitSkippableBySpace(2.2f);
                    // Sequence vanishes before being fully read
                    overlay.HideDataPanel();
                    break;

                case MemoryFragmentKind.Frag03_AVoz:
                    // [HOOK DE ÁUDIO FUTURO: ruído de gravação corrompida / respiração distante]
                    overlay.SetDistortion(0.28f);
                    overlay.ShowDataPanel(definition.headerTag, definition.corruptedDisplayText, false);
                    yield return WaitSkippableBySpace(1.8f);
                    // NEXUS abruptly cuts the transmission
                    overlay.ShowDataPanel(
                        "SISTEMA NEXUS // INTERVENÇÃO",
                        "TRANSMISSÃO INTERROMPIDA.\nSINAL DE OBSERVAÇÃO ENCERRADO.",
                        true);
                    yield return WaitSkippableBySpace(1.2f);
                    overlay.HideDataPanel();
                    break;

                case MemoryFragmentKind.Frag04_ONome:
                    // [HOOK DE ÁUDIO FUTURO: ventilação abafada + pulso criogênico]
                    overlay.SetDistortion(0.40f);
                    overlay.ShowDataPanel(definition.headerTag, definition.corruptedDisplayText, false);
                    if (playerVcam != null) yield return LerpCameraFov(playerVcam, origFov, 54f, 0.85f);
                    break;

                case MemoryFragmentKind.Frag05_AOrigem:
                    // [HOOK DE ÁUDIO FUTURO: servidores com ruídos irregulares]
                    overlay.SetDistortion(0.48f);
                    overlay.ShowDataPanel(definition.headerTag, definition.corruptedDisplayText, false);
                    yield return WaitSkippableBySpace(1.4f);
                    break;
            }

            // =========================================================================
            // Play ECO / NEXUS Dialogue Lines (Space advances current line)
            // =========================================================================
            if (definition.dialogue != null)
            {
                foreach (MemoryDialogueLine line in definition.dialogue)
                {
                    overlay.ShowSubtitle(line.speaker, line.text, line.IsNexus);
                    float clipLen = EcoAudioManager.Instance != null ? EcoAudioManager.Instance.PlayVoice(line.IsNexus, line.text) : 0f;
                    float waitTime = clipLen > 0.1f ? Mathf.Max(line.durationSeconds, clipLen + 0.15f) : line.durationSeconds;
                    yield return WaitSkippableBySpace(waitTime);
                    EcoAudioManager.Instance?.StopVoice();
                    overlay.HideSubtitle();
                    if (line.pauseAfterSeconds > 0f)
                    {
                        yield return WaitSkippableBySpace(line.pauseAfterSeconds);
                    }
                }
            }

            // =========================================================================
            // Post-Fragment Cleanup & Return Control
            // =========================================================================
            overlay.HideDataPanel();
            overlay.HideSubtitle();

            if (flickerRoutine != null)
            {
                StopCoroutine(flickerRoutine);
                yield return RestoreFloorLightsRoutine(origFloorLightIntensities, 0.85f);
            }

            if (playerVcam != null && !Mathf.Approximately(playerVcam.Lens.FieldOfView, origFov))
            {
                yield return LerpCameraFov(playerVcam, playerVcam.Lens.FieldOfView, origFov, 0.65f);
            }

            overlay.SetDistortion(0f);
            overlay.HideAllImmediate();

            if (localEffectLight != null) localEffectLight.enabled = false;
            ApplyPostEventVisualState();

            // Count fragment recovery only after the full narrative sequence completes
            if (EcoSaveManager.Instance != null)
            {
                EcoSaveManager.Instance.MarkFragmentCollected(definition.fragmentId);
            }
            if (MemoryProtocolManager.Instance != null)
            {
                MemoryProtocolManager.Instance.NotifyFragmentRecovered(definition.fragmentId);
            }

            if (pi != null) pi.IsInteractionBlocked = false;
            if (pc != null) pc.SetControlLocked(false);

            isPlaying = false;
            GamePauseManager.ReleasePause(this);
        }

        private void ApplyPostEventVisualState()
        {
            if (fragmentKind == MemoryFragmentKind.Frag02_RegistroDeAusencia)
            {
                ApplyGlow(corruptedAmberColor, 0.45f);
            }
            else
            {
                // Fragmento 01, 03, 04, 05 power off / enter inert corrupted state
                ApplyGlow(Color.black, 0f);
            }
        }

        private IEnumerator WaitSkippableBySpace(float duration)
        {
            float elapsed = 0f;
            // Small guard so the E press or previous Space press doesn't double-skip instantaneously
            float minGuard = 0.22f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= minGuard && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    yield break;
                }
                yield return null;
            }
        }

        private IEnumerator OscillateFloorLightsRoutine(float[] baseIntensities)
        {
            while (true)
            {
                for (int i = 0; i < oscillatingFloorLights.Length; i++)
                {
                    Light l = oscillatingFloorLights[i];
                    if (l == null) continue;
                    float factor = Random.value < 0.25f ? Random.Range(0.08f, 0.35f) : Random.Range(0.55f, 1.15f);
                    l.intensity = baseIntensities[i] * factor;
                }
                yield return new WaitForSecondsRealtime(Random.Range(0.08f, 0.22f));
            }
        }

        private IEnumerator RestoreFloorLightsRoutine(float[] targetIntensities, float duration)
        {
            if (oscillatingFloorLights == null || targetIntensities == null) yield break;
            float[] start = new float[oscillatingFloorLights.Length];
            for (int i = 0; i < oscillatingFloorLights.Length; i++)
            {
                start[i] = oscillatingFloorLights[i] != null ? oscillatingFloorLights[i].intensity : 0f;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < oscillatingFloorLights.Length; i++)
                {
                    if (oscillatingFloorLights[i] != null)
                    {
                        oscillatingFloorLights[i].intensity = Mathf.Lerp(start[i], targetIntensities[i], t);
                    }
                }
                yield return null;
            }

            for (int i = 0; i < oscillatingFloorLights.Length; i++)
            {
                if (oscillatingFloorLights[i] != null) oscillatingFloorLights[i].intensity = targetIntensities[i];
            }
        }

        private static IEnumerator LerpCameraFov(CinemachineCamera vcam, float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                vcam.Lens.FieldOfView = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
            vcam.Lens.FieldOfView = to;
        }

        private void DetectGlowMaterialSlot()
        {
            if (meshRenderer == null) return;
            Material[] mats = meshRenderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && (mats[i].name.ToLowerInvariant().Contains("luz") || mats[i].name.ToLowerInvariant().Contains("emit")))
                {
                    glowMaterialIndex = i;
                    return;
                }
            }
        }

        private void ApplyGlow(Color color, float intensity)
        {
            if (meshRenderer == null || glowMaterialIndex < 0) return;
            meshRenderer.GetPropertyBlock(propBlock, glowMaterialIndex);
            propBlock.SetColor(BaseColorId, color);
            propBlock.SetColor(EmissionColorId, intensity > 0f ? color * Mathf.LinearToGammaSpace(intensity) : Color.black);
            meshRenderer.SetPropertyBlock(propBlock, glowMaterialIndex);
        }

        private static MemoryFragmentOverlayUI EnsureOverlay()
        {
            if (MemoryFragmentOverlayUI.Instance != null) return MemoryFragmentOverlayUI.Instance;
            MemoryFragmentOverlayUI found = FindAnyObjectByType<MemoryFragmentOverlayUI>();
            if (found != null) return found;
            GameObject go = new GameObject("MemoryFragmentOverlayUI");
            return go.AddComponent<MemoryFragmentOverlayUI>();
        }

        private static CinemachineCamera FindPlayerVcam(GameObject player)
        {
            return player != null ? player.GetComponentInChildren<CinemachineCamera>(true) : null;
        }
    }
}
