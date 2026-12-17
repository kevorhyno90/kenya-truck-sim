Shader "KenyaStreetSim/KenyaRealTerrain"
{
    Properties
    {
        _BiomeMap    ("Kenya National Biome Map", 2D) = "gray" {}
        _GrassTex    ("Highland Grass (CC0 2K)", 2D) = "green" {}
        _SavannaTex  ("Rift Savanna (CC0 2K)", 2D) = "gray" {}
        _MurramTex   ("Kenya Red Murram (CC0 2K)", 2D) = "red" {}
        _RockTex     ("Escarpment Cliff Rock (CC0 2K)", 2D) = "gray" {}
        _DetailScale ("Near World Tile Size (m)", Float) = 13.0
        _RockScale   ("Cliff Rock Tile Size (m)", Float) = 16.0
        _BiomeTint   ("Macro Biome Tint Strength", Range(0, 1)) = 0.72
        _GrassTint   ("Highland Grass Tint", Color) = (0.64, 0.76, 0.50, 1)
        _SavannaTint ("Savanna Grass Tint", Color) = (0.86, 0.78, 0.56, 1)
        _MurramTint  ("Red Murram Tint", Color) = (0.72, 0.48, 0.36, 1)
        _RockTint    ("Volcanic Cliff Tint", Color) = (0.48, 0.44, 0.40, 1)
        _Smoothness  ("Surface Smoothness", Range(0, 0.5)) = 0.09
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BiomeMap);   SAMPLER(sampler_BiomeMap);
            TEXTURE2D(_GrassTex);   SAMPLER(sampler_GrassTex);
            TEXTURE2D(_SavannaTex); SAMPLER(sampler_SavannaTex);
            TEXTURE2D(_MurramTex);  SAMPLER(sampler_MurramTex);
            TEXTURE2D(_RockTex);    SAMPLER(sampler_RockTex);

            CBUFFER_START(UnityPerMaterial)
                float _DetailScale;
                float _RockScale;
                half  _BiomeTint;
                half4 _GrassTint;
                half4 _SavannaTint;
                half4 _MurramTint;
                half4 _RockTint;
                half  _Smoothness;
            CBUFFER_END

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
                float2 biomeUV    : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.biomeUV = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 xz = IN.positionWS.xz;
                float3 N = normalize(IN.normalWS);

                // Macro real-Kenya biome tint (Kericho emerald tea, Kisii lush hills, Rift golden savanna, Tsavo red earth, Mombasa sand)
                half3 biomeCol = SAMPLE_TEXTURE2D(_BiomeMap, sampler_BiomeMap, IN.biomeUV).rgb;

                // Dual-scale world-space photographed CC0 sampling (crisp up close, seamless & tile-free across distant Rift Valley!)
                float camDist = length(_WorldSpaceCameraPos.xz - xz);
                half farBlend = saturate((half)((camDist - 55.0) / 280.0)) * 0.62h;

                float sNear = max(2.0, _DetailScale);
                float sFar  = sNear * 5.3;
                half3 grass   = lerp(SAMPLE_TEXTURE2D(_GrassTex,   sampler_GrassTex,   xz / sNear).rgb,
                                     SAMPLE_TEXTURE2D(_GrassTex,   sampler_GrassTex,   xz / sFar ).rgb, farBlend) * _GrassTint.rgb;
                half3 savanna = lerp(SAMPLE_TEXTURE2D(_SavannaTex, sampler_SavannaTex, xz / (sNear * 1.15)).rgb,
                                     SAMPLE_TEXTURE2D(_SavannaTex, sampler_SavannaTex, xz / (sFar  * 1.15)).rgb, farBlend) * _SavannaTint.rgb;
                half3 murram  = lerp(SAMPLE_TEXTURE2D(_MurramTex,  sampler_MurramTex,  xz / (sNear * 1.05)).rgb,
                                     SAMPLE_TEXTURE2D(_MurramTex,  sampler_MurramTex,  xz / (sFar  * 1.05)).rgb, farBlend) * _MurramTint.rgb;

                // Tri-planar-lite rock UV using XZ + height Y so steep cliffs never stretch vertically!
                float rScale = max(2.0, _RockScale);
                float2 rockUV = (abs(N.x) > abs(N.z)) ? float2(IN.positionWS.z, IN.positionWS.y) / rScale
                                                      : float2(IN.positionWS.x, IN.positionWS.y) / rScale;
                half3 rock = lerp(SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, rockUV).rgb,
                                  SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, rockUV * 0.27).rgb, farBlend) * _RockTint.rgb;

                // Classify biome dryness & redness directly from KenyaBiomeMap + organic multi-scale noise!
                float macroA = vnoise(xz * 0.0042 + float2(11.3, 27.9));
                float macroB = vnoise(xz * 0.0190 + float2(53.1, 7.4));
                float micro  = vnoise(xz * 0.1100 + float2(3.7, 41.2));
                half patchNoise = (half)(macroA * 0.62 + macroB * 0.38);

                half dryness = saturate((biomeCol.r - biomeCol.g * 0.88h) * 3.8h + (patchNoise - 0.5h) * 0.38h);
                half redness = saturate((biomeCol.r - max(biomeCol.g, biomeCol.b)) * 4.5h);

                half3 ground = lerp(grass, savanna, smoothstep(0.18h, 0.78h, dryness));
                ground = lerp(ground, murram, saturate(redness * 1.15h + smoothstep(0.76h, 0.96h, patchNoise) * 0.18h));

                // Infuse regional KenyaBiomeMap hue softly without blowing out photographed detail
                half3 biomeMod = lerp(half3(1.0h, 1.0h, 1.0h), biomeCol * 1.75h, _BiomeTint);
                ground *= clamp(biomeMod, half3(0.45h, 0.45h, 0.42h), half3(1.38h, 1.32h, 1.18h));
                ground *= (half)(0.86 + 0.18 * macroB + 0.10 * micro);

                // Slope-driven real Kenyan topography: red laterite earth on embankments -> rugged volcanic cliff rock on steep hills!
                half earthSlope = smoothstep(0.955h, 0.845h, (half)N.y + (patchNoise - 0.5h) * 0.04h);
                half rockSlope  = smoothstep(0.865h, 0.710h, (half)N.y + (patchNoise - 0.5h) * 0.05h);
                half3 albedo = lerp(ground, murram * 0.88h, earthSlope * 0.72h);
                albedo = lerp(albedo, rock * (half)(0.82 + 0.28 * macroB), rockSlope * 0.92h);

                // URP Main Light + Shadow Receiving + Sky Hemisphere Ambient
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(N, mainLight.direction));
                half3 direct = mainLight.color * (ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                half3 ambient = SampleSH(N) * 0.94h;

                half3 finalCol = albedo * (ambient + direct);
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _MainLightPosition.xyz));
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
