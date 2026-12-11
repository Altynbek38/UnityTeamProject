Shader "BushPilot/URP/SkywayStylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow Turquoise", Color) = (0.07, 0.64, 0.76, 0.82)
        _DeepColor ("Deep Glacial Blue", Color) = (0.04, 0.22, 0.45, 0.96)
        _SkyReflectColor ("Sky Reflection Tint", Color) = (0.58, 0.78, 0.95, 1.0)
        _FoamColor ("Shoreline Foam Color", Color) = (0.94, 0.98, 1.0, 1.0)
        _NormalMap ("Wave Normal Map", 2D) = "bump" {}
        _WaveScale ("Wave UV Scale", Float) = 0.045
        _WaveSpeed ("Wave Scroll Speed", Float) = 0.045
        _NormalStrength ("Wave Normal Strength", Range(0.05, 1.5)) = 0.55
        _VertexWaveHeight ("Vertex Swell Height", Float) = 0.16
        _DepthFade ("Depth Color Distance (m)", Float) = 7.5
        _FoamDistance ("Shore Foam Width (m)", Float) = 1.45
        _SpecularPower ("Sun Specular Tightness", Float) = 96.0
        _SpecularIntensity ("Sun Specular Brightness", Float) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "SkywayWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _SkyReflectColor;
                float4 _FoamColor;
                float _WaveScale;
                float _WaveSpeed;
                float _NormalStrength;
                float _VertexWaveHeight;
                float _DepthFade;
                float _FoamDistance;
                float _SpecularPower;
                float _SpecularIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                // Subtle multi-directional alpine lake & river swell
                float t = _Time.y * 1.6;
                float swell = sin(posWS.x * 0.085 + t) * 0.6 + cos(posWS.z * 0.072 - t * 0.85) * 0.4;
                posWS.y += swell * _VertexWaveHeight;

                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Dual counter-scrolling normal maps from Bitgem's waves_n.png (in world space, zero stretching!)
                float2 uvA = IN.positionWS.xz * _WaveScale + float2(_Time.y * _WaveSpeed, _Time.y * _WaveSpeed * 0.65);
                float2 uvB = IN.positionWS.xz * (_WaveScale * 1.48) - float2(_Time.y * _WaveSpeed * 0.82, _Time.y * _WaveSpeed * 1.12);

                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvA), _NormalStrength);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvB), _NormalStrength * 0.85);
                half3 normalWS = normalize(half3(nA.x + nB.x, 1.0, nA.y + nB.y));

                // Unity 6 URP Scene Depth -> real water depth & stylized white shoreline foam (safe fallback if depth is invalid!)
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEyeDepth = IN.screenPos.w;
                float rawDiff = sceneEyeDepth - surfaceEyeDepth;

                // If depth buffer is valid (rawDiff > 0.001), compute depth & shoreline foam; else fallback cleanly to deep alpine blue!
                bool validDepth = (rawDiff > 0.001 && rawDiff < 1200.0);
                float depth01 = validDepth ? saturate(rawDiff / max(_DepthFade, 0.1)) : 0.68;

                // Stylized animated shoreline foam band where river/lakes meet banks, islands, and bridge piers
                float rippleNoise = saturate((nA.x - nB.y) * 1.4 + 0.55);
                float foamMask = validDepth ? (1.0 - smoothstep(0.05, _FoamDistance * (0.65 + rippleNoise * 0.65), rawDiff)) : 0.0;
                foamMask = smoothstep(0.32, 0.62, foamMask);

                // Base glacial water color gradient (crystal turquoise shallows -> deep alpine sapphire)
                half4 baseWater = lerp(_ShallowColor, _DeepColor, pow(depth01, 0.72));

                // View vector, Fresnel sky reflection & crisp sun specular sparkle
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 3.2);

                Light mainLight = GetMainLight();
                half3 lightDir = normalize(mainLight.direction);
                half ndotl = saturate(dot(normalWS, lightDir)) * 0.35 + 0.65;
                half3 halfVec = normalize(lightDir + viewDirWS);
                half spec = pow(saturate(dot(normalWS, halfVec)), _SpecularPower) * _SpecularIntensity;

                // Sample Unity's real skybox reflection probe for gorgeous sunset sky reflections on the water!
                half3 reflDir = reflect(-viewDirWS, normalWS);
                half3 skyRefl = GlossyEnvironmentReflection(reflDir, 0.12, 1.0);
                half3 waterRGB = baseWater.rgb * ndotl;
                waterRGB = lerp(waterRGB, lerp(_SkyReflectColor.rgb, skyRefl, 0.65), fresnel * 0.68);
                waterRGB += mainLight.color * spec;

                // Blend crisp white shoreline foam & subtle wave crest sparkle
                waterRGB = lerp(waterRGB, _FoamColor.rgb, foamMask * 0.88);
                half alpha = saturate(max(baseWater.a, max(fresnel * 0.75, foamMask * 0.95)));

                // Distance fog matches the valley horizon seamlessly
                waterRGB = MixFog(waterRGB, IN.fogFactor);
                return half4(waterRGB, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
