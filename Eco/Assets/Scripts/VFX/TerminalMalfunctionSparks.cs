using UnityEngine;
using UnityEngine.Rendering;
using Eco.Audio;

namespace Eco.VFX
{
    /// <summary>
    /// Emits small, stretched, intermittent electrical malfunction sparks from a terminal
    /// (save 1-4 and final) to draw the player's eye without obstructing diegetic screen reading.
    /// </summary>
    public class TerminalMalfunctionSparks : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ParticleSystem sparkParticles;
        [SerializeField] private Light microFlashLight;
        [SerializeField] private Material sparkMaterial;

        [Header("Burst Rhythm (Malfunction)")]
        [SerializeField, Min(0.1f)] private float minBurstInterval = 0.45f;
        [SerializeField, Min(0.1f)] private float maxBurstInterval = 1.45f;
        [SerializeField, Range(0f, 1f)] private float doublePopChance = 0.50f;
        [SerializeField, Min(1)] private int minSparksPerBurst = 8;
        [SerializeField, Min(1)] private int maxSparksPerBurst = 18;
        [SerializeField, Min(0f)] private float baseTrickleRate = 2.5f;

        [Header("Micro-Flash Light")]
        [SerializeField] private bool enableMicroFlash = false;
        [SerializeField] private Color flashColor = new Color(1.0f, 0.72f, 0.28f);
        [SerializeField, Min(0f)] private float flashPeakIntensity = 0f;
        [SerializeField, Min(0.1f)] private float flashRange = 2.0f;
        [SerializeField, Min(0.01f)] private float flashDuration = 0.08f;

        [Header("State")]
        [SerializeField] private bool sparksActive = true;
        [SerializeField, Range(0f, 3f)] private float intensityMultiplier = 1f;

        private float burstTimer;
        private bool pendingDoublePop;
        private float flashTimer;
        private bool flashAllowed = true;

        public ParticleSystem SparkParticles => sparkParticles;
        public Light MicroFlashLight => microFlashLight;

        private void Awake()
        {
            EnsureChildComponents();
            if (sparkParticles != null && !sparkParticles.isPlaying)
            {
                sparkParticles.Play();
            }

            // Stagger initial spark timing so multiple terminals don't fire in lockstep
            burstTimer = Random.Range(0.15f, Mathf.Max(0.3f, maxBurstInterval * 0.5f));
            UpdateTrickleRate();
            SetFlashIntensity(0f);
        }

        private void Update()
        {
            UpdateMicroFlash();

            if (!sparksActive || intensityMultiplier <= 0.001f || sparkParticles == null)
            {
                return;
            }

            burstTimer -= Time.deltaTime;
            if (burstTimer <= 0f)
            {
                EmitMalfunctionBurst();
                ScheduleNextBurst();
            }
        }

        /// <summary>
        /// Aligns the particle emitter and micro-flash light to the front face of the terminal screen.
        /// Compensates for non-unit parent FBX scale so particle sizes stay in real world meters.
        /// </summary>
        public void PositionAtScreen(Vector3 screenFrontCenterWorld, Vector3 screenForwardWorld, Vector2 screenWorldSize)
        {
            EnsureChildComponents();

            Vector3 forward = screenForwardWorld.sqrMagnitude > 0.001f ? screenForwardWorld.normalized : Vector3.forward;

            // Tuck the emitter inside the terminal housing (behind/below the screen bezel)
            // so the spawn origin is hidden inside the object and sparks burst out from the chassis edges
            MeshRenderer mr = GetComponent<MeshRenderer>();
            Vector3 emitterWorldPos = mr != null
                ? mr.bounds.center + Vector3.up * (mr.bounds.size.y * 0.14f) + forward * 0.05f
                : screenFrontCenterWorld - forward * 0.28f + Vector3.down * (screenWorldSize.y * 0.35f);
            Quaternion emitterWorldRot = Quaternion.LookRotation((forward + Vector3.up * 0.45f).normalized, Vector3.up);

            if (sparkParticles != null)
            {
                Transform vfxTr = sparkParticles.transform;
                vfxTr.position = emitterWorldPos;
                vfxTr.rotation = emitterWorldRot;
                ApplyUnitWorldScale(vfxTr);

                var shape = sparkParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.26f;
                shape.radiusThickness = 0.65f;
            }

            if (microFlashLight != null)
            {
                Transform lightTr = microFlashLight.transform;
                lightTr.position = screenFrontCenterWorld + forward * 0.16f;
                lightTr.rotation = Quaternion.identity;
                ApplyUnitWorldScale(lightTr);
                microFlashLight.color = flashColor;
                microFlashLight.range = flashRange;
            }
        }

        /// <summary>
        /// Enables or pauses new spark bursts (existing particles finish naturally).
        /// </summary>
        public void SetSparksEnabled(bool enabled)
        {
            sparksActive = enabled;
            UpdateTrickleRate();
            if (!enabled)
            {
                flashTimer = 0f;
                SetFlashIntensity(0f);
            }
            else if (burstTimer > maxBurstInterval)
            {
                burstTimer = Random.Range(0.15f, 0.55f);
            }
        }

        /// <summary>
        /// Scales spark frequency and count (e.g. calmer after sync, intense during errors, very weak during blackout).
        /// </summary>
        public void SetIntensityMultiplier(float multiplier, bool allowFlash = true)
        {
            intensityMultiplier = Mathf.Clamp(multiplier, 0f, 3f);
            flashAllowed = allowFlash;
            UpdateTrickleRate();

            if (!flashAllowed || intensityMultiplier <= 0.001f)
            {
                flashTimer = 0f;
                SetFlashIntensity(0f);
            }

            // Clamp remaining timer so boosting intensity reacts immediately
            float maxWait = GetScaledInterval(maxBurstInterval);
            if (burstTimer > maxWait)
            {
                burstTimer = Random.Range(0.08f, Mathf.Max(0.15f, maxWait * 0.4f));
            }
        }

        private void UpdateTrickleRate()
        {
            if (sparkParticles == null) return;
            var emission = sparkParticles.emission;
            if (!sparksActive || intensityMultiplier < 0.25f)
            {
                emission.rateOverTime = 0f;
            }
            else
            {
                emission.rateOverTime = baseTrickleRate * intensityMultiplier;
            }
        }

        /// <summary>
        /// Triggers an immediate burst of electrical sparks (useful for glitch spikes).
        /// </summary>
        public void TriggerImmediateBurst(int sparkCount = 6, bool triggerFlash = true)
        {
            EnsureChildComponents();
            if (sparkParticles == null) return;

            if (!sparkParticles.isPlaying) sparkParticles.Play();
            sparkParticles.Emit(Mathf.Max(1, sparkCount));
            EcoAudioManager.Instance?.Play3D(EcoSoundId.TerminalSparksZap, sparkParticles.transform.position, Mathf.Clamp(intensityMultiplier, 0.3f, 1.2f));

            if (triggerFlash && enableMicroFlash && flashAllowed && microFlashLight != null)
            {
                flashTimer = flashDuration;
            }
        }

        /// <summary>
        /// Immediately stops and clears all sparks and turns off the micro-flash light.
        /// </summary>
        public void StopAndClear()
        {
            sparksActive = false;
            flashAllowed = false;
            flashTimer = 0f;
            SetFlashIntensity(0f);

            if (sparkParticles != null)
            {
                sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        /// <summary>
        /// Assigns references created by Editor setup scripts and applies standard spark parameters.
        /// </summary>
        public void AssignSetupReferences(ParticleSystem ps, Light flashLight, Material mat)
        {
            sparkParticles = ps;
            microFlashLight = flashLight;
            sparkMaterial = mat;
            ConfigureParticleSystem(sparkParticles, sparkMaterial);
            ConfigureMicroFlashLight(microFlashLight);
        }

        private void EmitMalfunctionBurst()
        {
            if (sparkParticles == null) return;
            if (!sparkParticles.isPlaying) sparkParticles.Play();

            int scaledMin = Mathf.Max(1, Mathf.RoundToInt(minSparksPerBurst * Mathf.Clamp(intensityMultiplier, 0.2f, 2.2f)));
            int scaledMax = Mathf.Max(scaledMin, Mathf.RoundToInt(maxSparksPerBurst * Mathf.Clamp(intensityMultiplier, 0.25f, 2.5f)));

            // In very weak mode (e.g., blackout), keep bursts down to 1-2 tiny sparks
            if (intensityMultiplier < 0.25f)
            {
                scaledMin = 1;
                scaledMax = 2;
            }

            int count = Random.Range(scaledMin, scaledMax + 1);
            sparkParticles.Emit(count);
            EcoAudioManager.Instance?.Play3D(EcoSoundId.TerminalSparksZap, sparkParticles.transform.position, Mathf.Clamp(intensityMultiplier * 0.7f, 0.2f, 1.0f), -1f, 0.25f);

            if (enableMicroFlash && flashAllowed && microFlashLight != null)
            {
                flashTimer = flashDuration * Random.Range(0.75f, 1.25f);
            }
        }

        private void ScheduleNextBurst()
        {
            if (!pendingDoublePop && intensityMultiplier >= 0.35f && Random.value < doublePopChance)
            {
                pendingDoublePop = true;
                burstTimer = Random.Range(0.08f, 0.22f);
                return;
            }

            pendingDoublePop = false;
            float minWait = GetScaledInterval(minBurstInterval);
            float maxWait = GetScaledInterval(maxBurstInterval);
            burstTimer = Random.Range(minWait, Mathf.Max(minWait + 0.05f, maxWait));
        }

        private float GetScaledInterval(float baseInterval)
        {
            float divisor = Mathf.Max(0.18f, intensityMultiplier);
            return baseInterval / divisor;
        }

        private void UpdateMicroFlash()
        {
            if (microFlashLight == null) return;

            if (flashTimer > 0f && enableMicroFlash && flashAllowed && sparksActive)
            {
                flashTimer -= Time.deltaTime;
                float u = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
                float flicker = Random.Range(0.72f, 1.08f);
                float intensity = flashPeakIntensity * Mathf.Clamp(intensityMultiplier, 0.25f, 1.8f) * u * flicker;
                SetFlashIntensity(intensity);
            }
            else if (microFlashLight.enabled)
            {
                SetFlashIntensity(0f);
            }
        }

        private void SetFlashIntensity(float intensity)
        {
            if (microFlashLight == null) return;
            bool on = intensity > 0.01f;
            microFlashLight.intensity = on ? intensity : 0f;
            microFlashLight.enabled = on;
        }

        private void EnsureChildComponents()
        {
            if (sparkParticles == null)
            {
                Transform existing = transform.Find("MalfunctionSparksVFX");
                if (existing != null) sparkParticles = existing.GetComponent<ParticleSystem>();
            }

            if (sparkParticles == null)
            {
                GameObject vfxGo = new GameObject("MalfunctionSparksVFX");
                vfxGo.transform.SetParent(transform, false);
                ApplyUnitWorldScale(vfxGo.transform);
                sparkParticles = vfxGo.AddComponent<ParticleSystem>();
                ConfigureParticleSystem(sparkParticles, sparkMaterial);
            }

            if (microFlashLight == null)
            {
                Transform existingLight = transform.Find("MalfunctionSparkLight");
                if (existingLight != null) microFlashLight = existingLight.GetComponent<Light>();
            }

            if (microFlashLight != null)
            {
                ConfigureMicroFlashLight(microFlashLight);
            }
        }

        private void ConfigureMicroFlashLight(Light lightComp)
        {
            if (lightComp == null) return;
            lightComp.type = LightType.Point;
            lightComp.color = flashColor;
            lightComp.range = flashRange;
            lightComp.intensity = 0f;
            lightComp.shadows = LightShadows.None;
            lightComp.enabled = false;
        }

        private void ApplyUnitWorldScale(Transform child)
        {
            if (child == null) return;
            Vector3 pScale = transform.lossyScale;
            child.localScale = new Vector3(
                1f / (Mathf.Approximately(pScale.x, 0f) ? 1f : pScale.x),
                1f / (Mathf.Approximately(pScale.y, 0f) ? 1f : pScale.y),
                1f / (Mathf.Approximately(pScale.z, 0f) ? 1f : pScale.z));
        }

        /// <summary>
        /// Configures the ParticleSystem to render tiny, stretched electrical sparks (no square quads).
        /// </summary>
        public static void ConfigureParticleSystem(ParticleSystem ps, Material mat)
        {
            if (ps == null) return;

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = 128;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.90f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.55f, 5.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.044f);
            main.gravityModifier = 0.92f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.98f, 0.88f, 1.0f),
                new Color(1.0f, 0.74f, 0.24f, 1.0f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.5f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.26f;
            shape.radiusThickness = 0.65f;
            shape.randomDirectionAmount = 0.20f;
            shape.sphericalDirectionAmount = 0f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = false;

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 1.00f, 0.94f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.74f, 0.20f), 0.30f),
                    new GradientColorKey(new Color(1.00f, 0.38f, 0.06f), 0.72f),
                    new GradientColorKey(new Color(0.75f, 0.16f, 0.02f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(1.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.65f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0.0f, 1.0f),
                new Keyframe(0.65f, 0.72f),
                new Keyframe(1.0f, 0.18f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 7.0f;
            noise.scrollSpeed = 2.0f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.bounce = 0.45f;
            collision.dampen = 0.32f;
            collision.lifetimeLoss = 0.04f;
            collision.radiusScale = 0.15f;
            collision.quality = ParticleSystemCollisionQuality.Low;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = 0.075f;
                rend.lengthScale = 2.8f;
                rend.cameraVelocityScale = 0f;
                rend.minParticleSize = 0.004f;
                rend.maxParticleSize = 0.085f;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (mat != null)
                {
                    rend.sharedMaterial = mat;
                }
            }
        }
    }
}
