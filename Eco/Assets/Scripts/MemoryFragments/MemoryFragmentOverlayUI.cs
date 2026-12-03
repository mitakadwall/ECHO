using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Shared screen-space overlay & subtle URP post-processing controller used exclusively
    /// while a Memory Fragment event is active. Remains completely disabled during normal gameplay.
    /// </summary>
    public class MemoryFragmentOverlayUI : MonoBehaviour
    {
        public static MemoryFragmentOverlayUI Instance { get; private set; }

        private static readonly Color CyanBright = new Color(0.298f, 0.788f, 0.910f, 1f);
        private static readonly Color AmberGold = new Color(0.851f, 0.643f, 0.255f, 1f);
        private static readonly Color ErrorRed = new Color(0.950f, 0.260f, 0.240f, 1f);
        private static readonly Color TextIce = new Color(0.886f, 0.945f, 0.973f, 1f);
        private static readonly Color TextMuted = new Color(0.450f, 0.600f, 0.680f, 1f);

        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int GlitchAmountId = Shader.PropertyToID("_GlitchAmount");
        private static readonly int GhostOffsetId = Shader.PropertyToID("_GhostOffset");
        private static readonly int HaloIntensityId = Shader.PropertyToID("_HaloIntensity");
        private static readonly int HaloColorId = Shader.PropertyToID("_HaloColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int UnscaledTimeId = Shader.PropertyToID("_UnscaledTime");

        private static Font sharedMonoFont;

        private Canvas overlayCanvas;
        private Image flashImage;
        private Image silhouetteGlowImage;
        private RectTransform silhouetteRect;
        private Material silhouetteMaterial;
        private Texture2D fallbackSilhouetteTex;
        private Sprite fallbackSilhouetteSprite;

        private CanvasGroup dataPanelGroup;
        private Text dataHeaderText;
        private Text dataBodyText;

        private CanvasGroup subtitleGroup;
        private Text subtitleText;
        private Text advanceHintText;

        private Volume distortionVolume;
        private ChromaticAberration chromaticAberration;
        private LensDistortion lensDistortion;
        private Vignette vignette;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureFont();
            BuildOverlayCanvas();
            BuildDistortionVolume();
            HideAllImmediate();
        }

        private void OnDestroy()
        {
            if (distortionVolume != null && distortionVolume.profile != null)
            {
                Destroy(distortionVolume.profile);
            }
            if (silhouetteMaterial != null)
            {
                Destroy(silhouetteMaterial);
            }
            if (fallbackSilhouetteSprite != null)
            {
                Destroy(fallbackSilhouetteSprite);
            }
            if (fallbackSilhouetteTex != null)
            {
                Destroy(fallbackSilhouetteTex);
            }
        }

        public void HideAllImmediate()
        {
            if (overlayCanvas != null) overlayCanvas.enabled = false;
            if (flashImage != null) flashImage.color = new Color(1f, 1f, 1f, 0f);
            ResetSilhouetteImmediate();
            if (dataPanelGroup != null) dataPanelGroup.alpha = 0f;
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
            SetDistortion(0f);
        }

        public void SetDistortion(float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            if (distortionVolume != null)
            {
                distortionVolume.enabled = intensity > 0.005f;
                distortionVolume.weight = intensity;
            }
            if (chromaticAberration != null) chromaticAberration.intensity.value = Mathf.Lerp(0f, 0.65f, intensity);
            if (lensDistortion != null) lensDistortion.intensity.value = Mathf.Lerp(0f, -0.26f, intensity);
            if (vignette != null) vignette.intensity.value = Mathf.Lerp(0f, 0.42f, intensity);
        }

        public void ShowDataPanel(string header, string body, bool alertRed = false)
        {
            if (overlayCanvas != null) overlayCanvas.enabled = true;
            if (dataHeaderText != null)
            {
                dataHeaderText.color = alertRed ? ErrorRed : CyanBright;
                dataHeaderText.text = $"<b>{header}</b>";
            }
            if (dataBodyText != null)
            {
                dataBodyText.color = alertRed ? AmberGold : TextIce;
                dataBodyText.text = body;
            }
            if (dataPanelGroup != null) dataPanelGroup.alpha = 1f;
        }

        public void HideDataPanel()
        {
            if (dataPanelGroup != null) dataPanelGroup.alpha = 0f;
        }

        public void ShowSubtitle(string speaker, string text, bool isNexus)
        {
            if (overlayCanvas != null) overlayCanvas.enabled = true;
            string hex = isNexus ? "#D9A441" : "#4CC9E8";
            if (subtitleText != null)
            {
                subtitleText.text = $"<color={hex}><b>{speaker}:</b></color> \"{text}\"";
            }
            if (subtitleGroup != null) subtitleGroup.alpha = 1f;
        }

        public void HideSubtitle()
        {
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
        }

        /// <summary>
        /// Fragmento 01 (frag P4): Progressive backlit memory flashes revealing an undefined
        /// human silhouette (subliminal -> approaching -> backlit afterimage) without any 3D model.
        /// </summary>
        public IEnumerator PlayAbstractMemoryFlashesRoutine()
        {
            if (overlayCanvas != null) overlayCanvas.enabled = true;

            // Flash 1: Brief blinding white room flash + subliminal heavily-blurred silhouette
            yield return PlayFlashWithSilhouette(
                flashPeakColor: new Color(0.92f, 0.97f, 1.0f, 0.70f),
                holdTime: 0.13f,
                flashFadeTime: 0.22f,
                silPeakAlpha: 0.28f,
                silStartSoftness: 0.095f,
                silEndSoftness: 0.130f,
                silGlitch: 0.55f,
                silScale: 0.90f,
                silBaseOffset: new Vector2(-14f, -8f),
                haloColor: new Color(0.75f, 0.92f, 1.0f, 1f),
                haloIntensity: 0.25f,
                silExtraLingerTime: 0.06f);
            yield return new WaitForSecondsRealtime(0.26f);

            // Flash 2: Cold cyan corridor glare + clearer silhouette with glitch jitter
            yield return PlayFlashWithSilhouette(
                flashPeakColor: new Color(0.28f, 0.85f, 0.98f, 0.48f),
                holdTime: 0.14f,
                flashFadeTime: 0.22f,
                silPeakAlpha: 0.56f,
                silStartSoftness: 0.060f,
                silEndSoftness: 0.095f,
                silGlitch: 0.72f,
                silScale: 0.98f,
                silBaseOffset: new Vector2(10f, -2f),
                haloColor: new Color(0.42f, 0.90f, 1.0f, 1f),
                haloIntensity: 0.42f,
                silExtraLingerTime: 0.10f);
            yield return new WaitForSecondsRealtime(0.22f);

            // Flash 3: Intense white flare + backlit dark human silhouette lingering as an afterimage
            yield return PlayFlashWithSilhouette(
                flashPeakColor: new Color(1.0f, 1.0f, 1.0f, 0.82f),
                holdTime: 0.15f,
                flashFadeTime: 0.30f,
                silPeakAlpha: 0.84f,
                silStartSoftness: 0.038f,
                silEndSoftness: 0.105f,
                silGlitch: 0.44f,
                silScale: 1.06f,
                silBaseOffset: new Vector2(0f, 6f),
                haloColor: new Color(0.68f, 0.94f, 1.0f, 1f),
                haloIntensity: 0.48f,
                silExtraLingerTime: 0.36f);

            ResetSilhouetteImmediate();
        }

        private IEnumerator PlayFlashWithSilhouette(
            Color flashPeakColor,
            float holdTime,
            float flashFadeTime,
            float silPeakAlpha,
            float silStartSoftness,
            float silEndSoftness,
            float silGlitch,
            float silScale,
            Vector2 silBaseOffset,
            Color haloColor,
            float haloIntensity,
            float silExtraLingerTime)
        {
            if (flashImage == null) yield break;

            // Phase 1: Peak hold with live unscaled-time glitch jitter
            float holdElapsed = 0f;
            while (holdElapsed < holdTime)
            {
                holdElapsed += Time.unscaledDeltaTime;
                float flicker = 0.94f + 0.06f * Mathf.Sin(Time.unscaledTime * 55f);
                flashImage.color = new Color(flashPeakColor.r, flashPeakColor.g, flashPeakColor.b, flashPeakColor.a * flicker);

                Vector2 jitter = new Vector2(
                    (Mathf.PerlinNoise(Time.unscaledTime * 28f, 1.7f) - 0.5f) * 14f * silGlitch,
                    (Mathf.PerlinNoise(3.1f, Time.unscaledTime * 22f) - 0.5f) * 6f * silGlitch);
                SetSilhouetteState(silPeakAlpha, silStartSoftness, silGlitch, silScale, silBaseOffset + jitter, haloColor, haloIntensity);
                yield return null;
            }

            // Phase 2: Fade out flash and dissolve silhouette (lingering as a retinal afterimage)
            float silFadeDuration = Mathf.Max(flashFadeTime + silExtraLingerTime, 0.01f);
            float totalFade = Mathf.Max(flashFadeTime, silFadeDuration);
            float fadeElapsed = 0f;
            while (fadeElapsed < totalFade)
            {
                fadeElapsed += Time.unscaledDeltaTime;

                float flashT = flashFadeTime > 0.001f ? 1f - Mathf.Clamp01(fadeElapsed / flashFadeTime) : 0f;
                flashImage.color = new Color(flashPeakColor.r, flashPeakColor.g, flashPeakColor.b, flashPeakColor.a * flashT);

                float silProgress = Mathf.Clamp01(fadeElapsed / silFadeDuration);
                float silAlpha = silPeakAlpha * Mathf.Pow(1f - silProgress, 1.35f);
                float currentSoftness = Mathf.Lerp(silStartSoftness, silEndSoftness, silProgress);
                float currentGlitch = Mathf.Lerp(silGlitch, silGlitch * 1.25f, silProgress);
                float currentScale = Mathf.Lerp(silScale, silScale + 0.025f, silProgress);

                Vector2 jitter = new Vector2(
                    (Mathf.PerlinNoise(Time.unscaledTime * 24f, 5.3f) - 0.5f) * 10f * currentGlitch,
                    (Mathf.PerlinNoise(8.2f, Time.unscaledTime * 19f) - 0.5f) * 4f * currentGlitch);

                SetSilhouetteState(silAlpha, currentSoftness, currentGlitch, currentScale, silBaseOffset + jitter, haloColor, haloIntensity * (1f - silProgress * 0.6f));
                yield return null;
            }

            flashImage.color = new Color(flashPeakColor.r, flashPeakColor.g, flashPeakColor.b, 0f);
            ResetSilhouetteImmediate();
        }

        private void SetSilhouetteState(
            float alpha,
            float softness,
            float glitch,
            float scale,
            Vector2 anchoredOffset,
            Color haloColor,
            float haloIntensity)
        {
            if (silhouetteGlowImage == null) return;

            if (silhouetteRect != null)
            {
                silhouetteRect.localScale = Vector3.one * scale;
                silhouetteRect.anchoredPosition = anchoredOffset;
            }

            if (silhouetteMaterial != null)
            {
                silhouetteMaterial.SetFloat(AlphaId, Mathf.Clamp01(alpha));
                silhouetteMaterial.SetFloat(SoftnessId, softness);
                silhouetteMaterial.SetFloat(GlitchAmountId, Mathf.Clamp01(glitch));
                silhouetteMaterial.SetFloat(GhostOffsetId, Mathf.Lerp(0.010f, 0.024f, Mathf.Clamp01(glitch)));
                silhouetteMaterial.SetFloat(HaloIntensityId, haloIntensity);
                silhouetteMaterial.SetColor(HaloColorId, haloColor);
                silhouetteMaterial.SetColor(CoreColorId, new Color(0.015f, 0.030f, 0.048f, 1f));
                silhouetteMaterial.SetFloat(UnscaledTimeId, Time.unscaledTime);
                silhouetteGlowImage.color = alpha > 0.001f ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            else
            {
                silhouetteGlowImage.color = new Color(0.02f, 0.035f, 0.055f, Mathf.Clamp01(alpha));
            }
        }

        private void ResetSilhouetteImmediate()
        {
            if (silhouetteRect != null)
            {
                silhouetteRect.localScale = Vector3.one;
                silhouetteRect.anchoredPosition = Vector2.zero;
            }
            if (silhouetteMaterial != null)
            {
                silhouetteMaterial.SetFloat(AlphaId, 0f);
            }
            if (silhouetteGlowImage != null)
            {
                silhouetteGlowImage.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void BuildDistortionVolume()
        {
            GameObject volGo = new GameObject("MemoryFragmentPostProcessVolume");
            volGo.transform.SetParent(transform, false);

            distortionVolume = volGo.AddComponent<Volume>();
            distortionVolume.isGlobal = true;
            distortionVolume.priority = 85f;
            distortionVolume.weight = 0f;
            distortionVolume.enabled = false;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            chromaticAberration = profile.Add<ChromaticAberration>(true);
            chromaticAberration.intensity.overrideState = true;

            lensDistortion = profile.Add<LensDistortion>(true);
            lensDistortion.intensity.overrideState = true;

            vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.55f;

            distortionVolume.profile = profile;
        }

        private void BuildOverlayCanvas()
        {
            GameObject canvasGo = new GameObject("MemoryFragmentOverlayCanvas");
            canvasGo.transform.SetParent(transform, false);

            overlayCanvas = canvasGo.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 90;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform rootRt = canvasGo.GetComponent<RectTransform>();

            // Fullscreen abstract flash layer
            GameObject flashGo = CreateUI("AbstractFlashLayer", rootRt);
            StretchFull(flashGo.GetComponent<RectTransform>());
            flashImage = flashGo.AddComponent<Image>();
            flashImage.color = new Color(1f, 1f, 1f, 0f);
            flashImage.raycastTarget = false;

            // Undefined human silhouette layer for Fragmento 01 (frag P4) backlit flashes
            GameObject silGo = CreateUI("AbstractSilhouette", rootRt);
            silhouetteRect = silGo.GetComponent<RectTransform>();
            silhouetteRect.anchorMin = new Vector2(0.34f, 0.06f);
            silhouetteRect.anchorMax = new Vector2(0.66f, 0.88f);
            silhouetteRect.offsetMin = Vector2.zero;
            silhouetteRect.offsetMax = Vector2.zero;
            silhouetteGlowImage = silGo.AddComponent<Image>();
            silhouetteGlowImage.raycastTarget = false;

            Shader silShader = Resources.Load<Shader>("Shaders/MemorySilhouetteUI");
            if (silShader == null) silShader = Shader.Find("Eco/MemorySilhouetteUI");
            if (silShader != null)
            {
                silhouetteMaterial = new Material(silShader);
                silhouetteGlowImage.material = silhouetteMaterial;
                silhouetteGlowImage.color = new Color(1f, 1f, 1f, 0f);
            }
            else
            {
                fallbackSilhouetteSprite = CreateFallbackSilhouetteSprite();
                silhouetteGlowImage.sprite = fallbackSilhouetteSprite;
                silhouetteGlowImage.preserveAspect = true;
                silhouetteGlowImage.color = new Color(0.02f, 0.035f, 0.055f, 0f);
            }

            // Corrupted data / audio readout panel (upper-center, sleek industrial)
            GameObject dataGo = CreateUI("CorruptedDataPanel", rootRt);
            RectTransform dataRt = dataGo.GetComponent<RectTransform>();
            dataRt.anchorMin = new Vector2(0.20f, 0.72f);
            dataRt.anchorMax = new Vector2(0.80f, 0.90f);
            dataRt.offsetMin = Vector2.zero;
            dataRt.offsetMax = Vector2.zero;
            dataPanelGroup = dataGo.AddComponent<CanvasGroup>();
            dataPanelGroup.alpha = 0f;
            Image dataBg = dataGo.AddComponent<Image>();
            dataBg.color = new Color(0.032f, 0.062f, 0.088f, 0.86f);
            dataBg.raycastTarget = false;

            GameObject dhGo = CreateUI("DataHeader", dataRt);
            RectTransform dhRt = dhGo.GetComponent<RectTransform>();
            dhRt.anchorMin = new Vector2(0.03f, 0.68f);
            dhRt.anchorMax = new Vector2(0.97f, 0.94f);
            dhRt.offsetMin = Vector2.zero;
            dhRt.offsetMax = Vector2.zero;
            dataHeaderText = dhGo.AddComponent<Text>();
            ConfigureText(dataHeaderText, string.Empty, 22, CyanBright, FontStyle.Bold, TextAnchor.MiddleLeft);

            GameObject dbGo = CreateUI("DataBody", dataRt);
            RectTransform dbRt = dbGo.GetComponent<RectTransform>();
            dbRt.anchorMin = new Vector2(0.03f, 0.08f);
            dbRt.anchorMax = new Vector2(0.97f, 0.66f);
            dbRt.offsetMin = Vector2.zero;
            dbRt.offsetMax = Vector2.zero;
            dataBodyText = dbGo.AddComponent<Text>();
            ConfigureText(dataBodyText, string.Empty, 21, TextIce, FontStyle.Normal, TextAnchor.UpperLeft);
            dataBodyText.lineSpacing = 1.25f;

            // Bottom ECO / NEXUS subtitle bar
            GameObject subGo = CreateUI("MemorySubtitlePanel", rootRt);
            RectTransform subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.10f, 0.04f);
            subRt.anchorMax = new Vector2(0.90f, 0.135f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;
            subtitleGroup = subGo.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            Image subBg = subGo.AddComponent<Image>();
            subBg.color = new Color(0.015f, 0.028f, 0.040f, 0.88f);
            subBg.raycastTarget = false;

            GameObject subTxtGo = CreateUI("SubtitleText", subRt);
            RectTransform stRt = subTxtGo.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.03f, 0.18f);
            stRt.anchorMax = new Vector2(0.97f, 0.92f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            subtitleText = subTxtGo.AddComponent<Text>();
            ConfigureText(subtitleText, string.Empty, 28, TextIce, FontStyle.Normal, TextAnchor.MiddleCenter);

            GameObject hintGo = CreateUI("AdvanceHint", subRt);
            RectTransform hRt = hintGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.70f, 0.02f);
            hRt.anchorMax = new Vector2(0.98f, 0.24f);
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;
            advanceHintText = hintGo.AddComponent<Text>();
            ConfigureText(advanceHintText, "[ESPAÇO] AVANÇAR", 15, TextMuted, FontStyle.Normal, TextAnchor.LowerRight);
        }

        private static void EnsureFont()
        {
            if (sharedMonoFont != null) return;
            string[] preferred = { "Consolas", "Cascadia Mono", "Courier New", "Lucida Console" };
            try { sharedMonoFont = Font.CreateDynamicFontFromOSFont(preferred, 28); }
            catch { sharedMonoFont = null; }
            if (sharedMonoFont == null) sharedMonoFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static void ConfigureText(Text txt, string content, int fontSize, Color color, FontStyle style, TextAnchor align)
        {
            txt.font = sharedMonoFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
        }

        private static GameObject CreateUI(string name, RectTransform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private Sprite CreateFallbackSilhouetteSprite()
        {
            const int width = 128;
            const int height = 192;
            fallbackSilhouetteTex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                float bottomFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.36f, v));
                float topFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.99f, 0.90f, v));

                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float sideFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, 0.12f, u))
                                   * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.99f, 0.88f, u));

                    float d = SampleFallbackHumanSdf(u, v);
                    float mask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.03f, 0.055f, d));
                    float a = Mathf.Clamp01(mask * bottomFade * topFade * sideFade);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, a);
                }
            }

            fallbackSilhouetteTex.SetPixels(pixels);
            fallbackSilhouetteTex.Apply(false, true);
            return Sprite.Create(fallbackSilhouetteTex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float SampleFallbackHumanSdf(float u, float v)
        {
            Vector2 p = new Vector2((u - 0.5f) * 0.70f, v);

            Vector2 headRel = p - new Vector2(0.003f, 0.795f);
            Vector2 headRot = new Vector2(0.9990f * headRel.x - 0.0436f * headRel.y, 0.0436f * headRel.x + 0.9990f * headRel.y);
            Vector2 q = new Vector2(headRot.x / 0.062f, headRot.y / 0.080f);
            float dHead = (q.magnitude - 1f) * 0.062f;

            float dNeck = SdTaperedCapsule(p, new Vector2(0.001f, 0.725f), new Vector2(0f, 0.640f), 0.025f, 0.032f);
            float dShoulders = SdTaperedCapsule(p, new Vector2(-0.124f, 0.614f), new Vector2(0.124f, 0.618f), 0.042f, 0.042f);
            float dUpperTorso = SdTaperedCapsule(p, new Vector2(0f, 0.605f), new Vector2(0f, 0.375f), 0.112f, 0.082f);
            float dLowerTorso = SdTaperedCapsule(p, new Vector2(0f, 0.380f), new Vector2(0f, 0.170f), 0.082f, 0.098f);

            float dLeftArm = SmoothMin(
                SdTaperedCapsule(p, new Vector2(-0.132f, 0.600f), new Vector2(-0.162f, 0.350f), 0.036f, 0.031f),
                SdTaperedCapsule(p, new Vector2(-0.162f, 0.350f), new Vector2(-0.168f, 0.155f), 0.031f, 0.025f),
                0.020f);
            float dRightArm = SmoothMin(
                SdTaperedCapsule(p, new Vector2(0.132f, 0.604f), new Vector2(0.158f, 0.355f), 0.036f, 0.031f),
                SdTaperedCapsule(p, new Vector2(0.158f, 0.355f), new Vector2(0.152f, 0.165f), 0.031f, 0.025f),
                0.020f);

            float d = SmoothMin(dHead, dNeck, 0.022f);
            d = SmoothMin(d, dShoulders, 0.042f);
            d = SmoothMin(d, dUpperTorso, 0.038f);
            d = SmoothMin(d, dLowerTorso, 0.035f);
            d = SmoothMin(d, dLeftArm, 0.030f);
            d = SmoothMin(d, dRightArm, 0.030f);
            return d;
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / Mathf.Max(k, 0.0001f));
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static float SdTaperedCapsule(Vector2 p, Vector2 a, Vector2 b, float ra, float rb)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(Vector2.Dot(ba, ba), 0.00001f));
            return (pa - ba * h).magnitude - Mathf.Lerp(ra, rb, h);
        }
    }
}
