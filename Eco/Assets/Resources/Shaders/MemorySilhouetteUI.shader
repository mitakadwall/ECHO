Shader "Eco/MemorySilhouetteUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _CoreColor ("Silhouette Core Color", Color) = (0.015, 0.030, 0.048, 1.0)
        _HaloColor ("Backlit Rim / Ghost Color", Color) = (0.58, 0.90, 1.0, 1.0)
        _Alpha ("Opacity", Range(0.0, 1.0)) = 0.0
        _Softness ("Edge Blur Softness", Range(0.01, 0.16)) = 0.055
        _GlitchAmount ("Glitch & Static Intensity", Range(0.0, 1.0)) = 0.45
        _GhostOffset ("Chromatic Ghost Offset", Range(0.0, 0.06)) = 0.016
        _HaloIntensity ("Backlit Halo Intensity", Range(0.0, 1.0)) = 0.35
        _UnscaledTime ("Unscaled Time", Float) = 0.0

        // Standard Unity UI Stencil support
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "MemorySilhouetteUI"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _CoreColor;
                float4 _HaloColor;
                float  _Alpha;
                float  _Softness;
                float  _GlitchAmount;
                float  _GhostOffset;
                float  _HaloIntensity;
                float  _UnscaledTime;
            CBUFFER_END

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Polynomial smooth minimum for organic body transitions
            float SmoothMin(float a, float b, float k)
            {
                float h = clamp(0.5 + 0.5 * (b - a) / max(k, 0.0001), 0.0, 1.0);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            // Distance to a 2D line segment with linearly varying radius (tapered capsule)
            float SdTaperedCapsule(float2 p, float2 a, float2 b, float ra, float rb)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = clamp(dot(pa, ba) / max(dot(ba, ba), 0.00001), 0.0, 1.0);
                return length(pa - ba * h) - lerp(ra, rb, h);
            }

            // Distance to an axis-aligned ellipse (approx, smooth near boundary)
            float SdEllipse(float2 p, float2 center, float2 radii)
            {
                float2 q = (p - center) / radii;
                float lenQ = length(q);
                return (lenQ - 1.0) * min(radii.x, radii.y);
            }

            // Undefined standing human silhouette SDF in uniform [-0.35..0.35] x [0..1] space
            float SampleHumanSilhouetteSDF(float2 uv, float t)
            {
                float2 p = float2((uv.x - 0.5) * 0.70, uv.y);

                // Subtle organic instability so the figure feels ghostly, never rigid
                float wobble = sin(p.y * 17.0 + t * 2.4) * 0.0032
                             + sin(p.y * 31.0 - t * 3.9) * 0.0016;
                p.x += wobble;

                // Head with very slight eerie tilt (~2.5 deg)
                float2 headRel = p - float2(0.003, 0.795);
                float c = 0.9990;
                float s = 0.0436;
                float2 headRot = float2(c * headRel.x - s * headRel.y, s * headRel.x + c * headRel.y);
                float dHead = SdEllipse(headRot, float2(0.0, 0.0), float2(0.062, 0.080));

                // Neck
                float dNeck = SdTaperedCapsule(p, float2(0.001, 0.725), float2(0.0, 0.640), 0.025, 0.032);

                // Shoulders (natural slope)
                float dShoulders = SdTaperedCapsule(p, float2(-0.124, 0.614), float2(0.124, 0.618), 0.042, 0.042);

                // Upper torso tapering to waist, then softening toward hips
                float dUpperTorso = SdTaperedCapsule(p, float2(0.0, 0.605), float2(0.0, 0.375), 0.112, 0.082);
                float dLowerTorso = SdTaperedCapsule(p, float2(0.0, 0.380), float2(0.0, 0.170), 0.082, 0.098);

                // Arms hanging slightly away from waist (slight asymmetry for realism)
                float dLeftUpperArm  = SdTaperedCapsule(p, float2(-0.132, 0.600), float2(-0.162, 0.350), 0.036, 0.031);
                float dLeftForearm   = SdTaperedCapsule(p, float2(-0.162, 0.350), float2(-0.168, 0.155), 0.031, 0.025);
                float dRightUpperArm = SdTaperedCapsule(p, float2(0.132, 0.604), float2(0.158, 0.355), 0.036, 0.031);
                float dRightForearm  = SdTaperedCapsule(p, float2(0.158, 0.355), float2(0.152, 0.165), 0.031, 0.025);

                float d = SmoothMin(dHead, dNeck, 0.022);
                d = SmoothMin(d, dShoulders, 0.042);
                d = SmoothMin(d, dUpperTorso, 0.038);
                d = SmoothMin(d, dLowerTorso, 0.035);

                float dLeftArm = SmoothMin(dLeftUpperArm, dLeftForearm, 0.020);
                float dRightArm = SmoothMin(dRightUpperArm, dRightForearm, 0.020);
                d = SmoothMin(d, dLeftArm, 0.030);
                d = SmoothMin(d, dRightArm, 0.030);

                return d;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float alphaMaster = saturate(_Alpha * i.color.a);
                if (alphaMaster <= 0.001)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float t = _UnscaledTime;
                float2 uv = i.uv;

                // Horizontal glitch tears (stepped in unscaled time so it animates while paused)
                float timeStep = floor(t * 18.0);
                float bandId = floor(uv.y * 38.0);
                float bandRand = Hash12(float2(bandId, timeStep));
                float fineBandRand = Hash12(float2(floor(uv.y * 110.0), timeStep * 1.7));

                float tearMask = step(1.0 - _GlitchAmount * 0.34, bandRand);
                float tearShift = (Hash12(float2(bandId + 19.3, timeStep)) - 0.5) * 0.13 * _GlitchAmount * tearMask;
                float microShift = (fineBandRand - 0.5) * 0.018 * _GlitchAmount;

                float2 glitchedUV = float2(uv.x + tearShift + microShift, uv.y);

                // Sample main SDF and chromatic ghost offsets
                float dCenter = SampleHumanSilhouetteSDF(glitchedUV, t);
                float ghostDx = _GhostOffset * (0.65 + 0.70 * _GlitchAmount);
                float dLeft  = SampleHumanSilhouetteSDF(glitchedUV + float2(-ghostDx, 0.0), t);
                float dRight = SampleHumanSilhouetteSDF(glitchedUV + float2( ghostDx, 0.0), t);

                float soft = max(_Softness, 0.012);

                // Core silhouette mask (soft out-of-focus edges)
                float coreMask = smoothstep(soft, -soft * 0.55, dCenter);

                // Subtle ghosting trail around the figure
                float ghostLeft  = smoothstep(soft * 1.35, -soft * 0.2, dLeft);
                float ghostRight = smoothstep(soft * 1.35, -soft * 0.2, dRight);
                float ghostRing  = saturate((ghostLeft + ghostRight) * 0.5 - coreMask * 0.85);

                // Backlit rim halo wrapping just outside the silhouette
                float rimHalo = exp(-max(dCenter, 0.0) * (15.0 / (0.6 + soft * 6.0))) * (1.0 - coreMask * 0.92);
                rimHalo *= _HaloIntensity;

                // Dissolve bottom smoothly into the flash and keep soft margins at all edges
                float bottomFade = smoothstep(0.05, 0.36, uv.y);
                float topFade    = smoothstep(0.99, 0.90, uv.y);
                float sideFade   = smoothstep(0.01, 0.12, uv.x) * smoothstep(0.99, 0.88, uv.x);
                float envelope   = bottomFade * topFade * sideFade;

                // Scanlines + subtle film grain static
                float scanline = lerp(1.0, 0.84 + 0.16 * sin(uv.y * 260.0 + t * 32.0), 0.35 + 0.45 * _GlitchAmount);
                float grain = (Hash12(floor(uv * float2(320.0, 480.0)) + frac(t * 23.0) * 100.0) - 0.5) * 0.16 * (0.4 + _GlitchAmount);

                float coreFinal  = saturate(coreMask * envelope * scanline + grain * coreMask * envelope);
                float ghostFinal = saturate((ghostRing * 0.55 + rimHalo) * envelope);

                // Composite backlit halo/ghosting behind dark silhouette core
                float outAlpha = saturate(coreFinal + ghostFinal * 0.65) * alphaMaster;
                float3 outColor = lerp(_HaloColor.rgb, _CoreColor.rgb, saturate(coreFinal / max(coreFinal + ghostFinal * 0.65, 0.001)));

                return half4(outColor, outAlpha);
            }
            ENDHLSL
        }
    }
}
