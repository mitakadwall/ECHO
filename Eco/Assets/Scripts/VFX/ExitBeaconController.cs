using UnityEngine;
using Eco.Enemies.Boss;

namespace Eco.VFX
{
    /// <summary>
    /// Drives a floor-exit Light &amp; God Rays wayfinding beacon independently of the
    /// target grate/barrier object so the beacon persists after the exit opens and
    /// subtly updates its visual state (e.g., locked -&gt; unlocked on Pavimento 2).
    /// </summary>
    public class ExitBeaconController : MonoBehaviour
    {
        [Header("Target Exit Reference")]
        [SerializeField] private GameObject targetExitObject;

        [Header("Boss Fight Auto-Extinguish")]
        [SerializeField] private bool disableOnBossFightStart;
        [SerializeField] private float extinguishSpeed = 3.5f;

        [Header("Beacon Visuals")]
        [SerializeField] private Light spotLight;
        [SerializeField] private Renderer[] godRayRenderers;
        [SerializeField] private Renderer ceilingFixtureRenderer;
        [SerializeField] private ParticleSystem dustParticles;

        [Header("Closed / Locked State")]
        [SerializeField] private Color closedRayColor = new Color(1.0f, 0.94f, 0.78f, 0.24f);
        [SerializeField] private Color closedLightColor = new Color(1.0f, 0.93f, 0.76f, 1.0f);
        [SerializeField] private float closedLightIntensity = 42f;
        [SerializeField] private float closedRayIntensity = 1.25f;
        [SerializeField] private float closedFixtureEmission = 3.2f;

        [Header("Open / Unlocked State")]
        [SerializeField] private Color openRayColor = new Color(1.0f, 0.96f, 0.84f, 0.28f);
        [SerializeField] private Color openLightColor = new Color(1.0f, 0.96f, 0.84f, 1.0f);
        [SerializeField] private float openLightIntensity = 52f;
        [SerializeField] private float openRayIntensity = 1.45f;
        [SerializeField] private float openFixtureEmission = 4.2f;

        [Header("Animation")]
        [SerializeField] private float transitionSpeed = 2.5f;
        [SerializeField] private float pulseAmplitude = 0.06f;
        [SerializeField] private float pulseFrequency = 0.85f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock rayBlock;
        private MaterialPropertyBlock fixtureBlock;
        private BossCarcassController bossController;
        private float openBlend;
        private float visibility = 1f;
        private bool isExtinguished;
        private float phaseOffset;

        public bool IsExtinguished => isExtinguished;

        private void Awake()
        {
            rayBlock = new MaterialPropertyBlock();
            fixtureBlock = new MaterialPropertyBlock();
            phaseOffset = (transform.position.x + transform.position.y) * 0.13f;

            if (dustParticles == null)
            {
                dustParticles = GetComponentInChildren<ParticleSystem>(true);
            }
        }

        private void Start()
        {
            if (disableOnBossFightStart)
            {
                bossController = FindAnyObjectByType<BossCarcassController>(FindObjectsInactive.Include);
                if (ShouldExtinguishForBoss())
                {
                    ExtinguishImmediate();
                    return;
                }
            }

            openBlend = IsExitOpen() ? 1f : 0f;
            ApplyVisuals(openBlend, 1f);
        }

        private void Update()
        {
            if (disableOnBossFightStart && !isExtinguished && ShouldExtinguishForBoss())
            {
                isExtinguished = true;
                if (dustParticles != null)
                {
                    dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (isExtinguished)
            {
                visibility = Mathf.MoveTowards(visibility, 0f, Time.deltaTime * extinguishSpeed);
                ApplyVisuals(openBlend, visibility);
                if (visibility <= 0.001f)
                {
                    ExtinguishImmediate();
                }
                return;
            }

            float targetBlend = IsExitOpen() ? 1f : 0f;
            openBlend = Mathf.MoveTowards(openBlend, targetBlend, Time.deltaTime * transitionSpeed);

            float pulse = 1f + Mathf.Sin((Time.time + phaseOffset) * pulseFrequency * Mathf.PI * 2f) * pulseAmplitude;
            ApplyVisuals(openBlend, pulse);
        }

        private bool ShouldExtinguishForBoss()
        {
            if (bossController == null) return false;
            return bossController.IsFightActive || (bossController.Health != null && bossController.Health.IsDead);
        }

        private void ExtinguishImmediate()
        {
            isExtinguished = true;
            visibility = 0f;

            if (spotLight != null)
            {
                spotLight.intensity = 0f;
                spotLight.enabled = false;
            }

            if (godRayRenderers != null)
            {
                for (int i = 0; i < godRayRenderers.Length; i++)
                {
                    if (godRayRenderers[i] != null)
                    {
                        godRayRenderers[i].enabled = false;
                    }
                }
            }

            if (ceilingFixtureRenderer != null)
            {
                ceilingFixtureRenderer.enabled = false;
            }

            if (dustParticles != null)
            {
                dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            enabled = false;
        }

        public void SetDisableOnBossFightStart(bool disable)
        {
            disableOnBossFightStart = disable;
        }

        public bool IsExitOpen()
        {
            return targetExitObject == null || !targetExitObject.activeInHierarchy;
        }

        public void Configure(
            GameObject target,
            Light lightRef,
            Renderer[] rayRefs,
            Renderer fixtureRef,
            Color closedRay,
            Color closedLight,
            float closedLightInt,
            float closedRayInt,
            Color openRay,
            Color openLight,
            float openLightInt,
            float openRayInt)
        {
            targetExitObject = target;
            spotLight = lightRef;
            godRayRenderers = rayRefs;
            ceilingFixtureRenderer = fixtureRef;
            closedRayColor = closedRay;
            closedLightColor = closedLight;
            closedLightIntensity = closedLightInt;
            closedRayIntensity = closedRayInt;
            openRayColor = openRay;
            openLightColor = openLight;
            openLightIntensity = openLightInt;
            openRayIntensity = openRayInt;
        }

        private void ApplyVisuals(float t, float pulse)
        {
            Color rayCol = Color.Lerp(closedRayColor, openRayColor, t);
            Color lightCol = Color.Lerp(closedLightColor, openLightColor, t);
            float lightInt = Mathf.Lerp(closedLightIntensity, openLightIntensity, t) * pulse;
            float rayInt = Mathf.Lerp(closedRayIntensity, openRayIntensity, t) * pulse;
            float fixtureEmit = Mathf.Lerp(closedFixtureEmission, openFixtureEmission, t) * pulse;

            if (spotLight != null)
            {
                spotLight.color = lightCol;
                spotLight.intensity = lightInt;
            }

            if (godRayRenderers != null)
            {
                rayBlock.SetColor(BaseColorId, rayCol);
                rayBlock.SetFloat(IntensityId, rayInt);
                for (int i = 0; i < godRayRenderers.Length; i++)
                {
                    if (godRayRenderers[i] != null)
                    {
                        godRayRenderers[i].SetPropertyBlock(rayBlock);
                    }
                }
            }

            if (ceilingFixtureRenderer != null)
            {
                fixtureBlock.SetColor(BaseColorId, lightCol);
                fixtureBlock.SetColor(EmissionColorId, lightCol * fixtureEmit);
                ceilingFixtureRenderer.SetPropertyBlock(fixtureBlock);
            }
        }
    }
}
