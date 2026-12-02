Shader "Eco/VolumetricGodRay"
{
    Properties
    {
        [HDR] _BaseColor ("Base Color", Color) = (1.0, 0.94, 0.78, 0.28)
        _Intensity ("Intensity", Range(0.0, 5.0)) = 1.2
        _FresnelPower ("Fresnel Edge Softness", Range(0.2, 6.0)) = 1.8
        _DepthFade ("Soft Depth Fade Distance", Range(0.05, 5.0)) = 1.25
        _TopFade ("Top Edge Fade", Range(0.01, 0.5)) = 0.08
        _BottomFade ("Bottom Edge Fade", Range(0.01, 0.6)) = 0.28
        _BottomIntensity ("Bottom Minimum Intensity", Range(0.0, 1.0)) = 0.25
        _RayCount ("Shaft Streak Count", Range(1.0, 24.0)) = 8.0
        _RayContrast ("Shaft Streak Contrast", Range(0.0, 1.0)) = 0.28
        _ScrollSpeed ("Drift Speed", Range(-2.0, 2.0)) = 0.12
        _CameraFadeDistance ("Near Camera Fade", Range(0.1, 6.0)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricGodRay"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half  _Intensity;
                half  _FresnelPower;
                half  _DepthFade;
                half  _TopFade;
                half  _BottomFade;
                half  _BottomIntensity;
                half  _RayCount;
                half  _RayContrast;
                half  _ScrollSpeed;
                half  _CameraFadeDistance;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                output.eyeDepth = -posInputs.positionVS.z;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normalWS = normalize(input.normalWS);

                // Smooth volumetric edge falloff at grazing angles
                float ndotv = abs(dot(normalWS, viewDirWS));
                float fresnel = pow(saturate(ndotv), _FresnelPower);

                // Vertical gradient: bright near ceiling fixture (uv.y = 1), soft at floor (uv.y = 0)
                float v = saturate(input.uv.y);
                float topFade = smoothstep(1.0, 1.0 - max(_TopFade, 0.001), v);
                float bottomFade = smoothstep(0.0, max(_BottomFade, 0.001), v);
                float verticalFalloff = lerp(_BottomIntensity, 1.0, v * v);

                // Seamless harmonic light-shaft streaks around the cone
                float angle = input.uv.x * 6.2831853;
                float t = _Time.y * _ScrollSpeed;
                float streakA = sin(angle * _RayCount + t * 1.1 + v * 1.5);
                float streakB = sin(angle * (_RayCount * 1.5) - t * 0.7 - v * 2.2);
                float streaks = 0.5 + 0.5 * (streakA * 0.65 + streakB * 0.35);
                float streakFactor = lerp(1.0 - _RayContrast, 1.0 + _RayContrast * 0.5, streaks);

                // Soft depth intersection with floor grates, walls, and catwalk
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthDiff = sceneEyeDepth - input.eyeDepth;
                float depthFade = saturate(depthDiff / max(_DepthFade, 0.001));

                // Gentle fade when player camera walks directly into the beam
                float nearFade = saturate(input.eyeDepth / max(_CameraFadeDistance, 0.05));

                float alpha = _BaseColor.a * fresnel * topFade * bottomFade * verticalFalloff * streakFactor * depthFade * nearFade;
                half3 color = _BaseColor.rgb * _Intensity;
                color = MixFog(color, input.fogFactor);

                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
