Shader "KenyaStreetSim/NairobiWorldTerrain"
{
    Properties
    {
        _ControlMap ("OSM Landuse Splat (R=Cabro G=Grass B=Murram A=Forest)", 2D) = "green" {}
        _CabroTex   ("Urban Cabro / Concrete Albedo", 2D) = "gray" {}
        _GrassTex   ("Highland Park Grass Albedo", 2D) = "green" {}
        _MurramTex  ("Nairobi Red Earth / Murram Albedo", 2D) = "red" {}
        _ForestTex  ("Forest / Riparian Floor Albedo", 2D) = "black" {}
        _WorldMinXZ ("World Min XZ", Vector) = (-8000, -7500, 0, 0)
        _WorldSizeXZ("World Size XZ", Vector) = (21000, 14500, 0, 0)
        _CabroScale ("Cabro World Tile Size (m)", Float) = 5.5
        _GrassScale ("Grass World Tile Size (m)", Float) = 11.0
        _MurramScale("Murram World Tile Size (m)", Float) = 13.0
        _ForestScale("Forest World Tile Size (m)", Float) = 10.0
        _CabroTint  ("Urban Cabro Tint", Color) = (0.76, 0.74, 0.71, 1)
        _GrassTint  ("Highland Grass Tint", Color) = (0.68, 0.78, 0.56, 1)
        _MurramTint ("Murram Soil Tint", Color) = (0.78, 0.62, 0.48, 1)
        _ForestTint ("Forest Floor Tint", Color) = (0.48, 0.58, 0.42, 1)
        _Smoothness ("Surface Smoothness", Range(0, 1)) = 0.14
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

            TEXTURE2D(_ControlMap); SAMPLER(sampler_ControlMap);
            TEXTURE2D(_CabroTex);   SAMPLER(sampler_CabroTex);
            TEXTURE2D(_GrassTex);   SAMPLER(sampler_GrassTex);
            TEXTURE2D(_MurramTex);  SAMPLER(sampler_MurramTex);
            TEXTURE2D(_ForestTex);  SAMPLER(sampler_ForestTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _WorldMinXZ;
                float4 _WorldSizeXZ;
                float  _CabroScale;
                float  _GrassScale;
                float  _MurramScale;
                float  _ForestScale;
                half4  _CabroTint;
                half4  _GrassTint;
                half4  _MurramTint;
                half4  _ForestTint;
                half   _Smoothness;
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
                float  fogFactor  : TEXCOORD2;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 xz = IN.positionWS.xz;
                float2 ctrlUV = saturate((xz - _WorldMinXZ.xy) / max(_WorldSizeXZ.xy, float2(1.0, 1.0)));
                half4 splat = SAMPLE_TEXTURE2D(_ControlMap, sampler_ControlMap, ctrlUV);

                // Normalize weights cleanly
                half sum = splat.r + splat.g + splat.b + splat.a;
                if (sum < 0.001h)
                {
                    splat = half4(0.0h, 0.75h, 0.25h, 0.0h);
                }
                else
                {
                    splat /= sum;
                }

                // Dual-scale world-space tiled PBR sampling (crisp up close, zero repetition from the air!)
                half3 cabroNear  = SAMPLE_TEXTURE2D(_CabroTex,  sampler_CabroTex,  xz / _CabroScale).rgb;
                half3 cabroFar   = SAMPLE_TEXTURE2D(_CabroTex,  sampler_CabroTex,  xz / (_CabroScale * 4.7)).rgb;
                half3 grassNear  = SAMPLE_TEXTURE2D(_GrassTex,  sampler_GrassTex,  xz / _GrassScale).rgb;
                half3 grassFar   = SAMPLE_TEXTURE2D(_GrassTex,  sampler_GrassTex,  xz / (_GrassScale * 5.3)).rgb;
                half3 murramNear = SAMPLE_TEXTURE2D(_MurramTex, sampler_MurramTex, xz / _MurramScale).rgb;
                half3 murramFar  = SAMPLE_TEXTURE2D(_MurramTex, sampler_MurramTex, xz / (_MurramScale * 4.9)).rgb;
                half3 forestNear = SAMPLE_TEXTURE2D(_ForestTex, sampler_ForestTex, xz / _ForestScale).rgb;
                half3 forestFar  = SAMPLE_TEXTURE2D(_ForestTex, sampler_ForestTex, xz / (_ForestScale * 5.1)).rgb;

                float camDist = length(_WorldSpaceCameraPos.xz - xz);
                half farBlend = saturate((camDist - 45.0) / 260.0) * 0.55h;

                half3 cCabro  = lerp(cabroNear,  cabroFar,  farBlend) * _CabroTint.rgb;
                half3 cGrass  = lerp(grassNear,  grassFar,  farBlend) * _GrassTint.rgb;
                half3 cMurram = lerp(murramNear, murramFar, farBlend) * _MurramTint.rgb;
                half3 cForest = lerp(forestNear, forestFar, farBlend) * _ForestTint.rgb;

                half3 albedo = cCabro * splat.r + cGrass * splat.g + cMurram * splat.b + cForest * splat.a;

                // Rich multi-scale Kenyan highland turf & dry savannah variation (breaks up any flat green plastic look!)
                float macro1 = vnoise(xz * 0.018);
                float macro2 = vnoise(xz * 0.0045 + float2(17.3, 9.1));
                float detail1 = vnoise(xz * 0.14 + float2(3.7, 29.4));
                half grassPatch = saturate((half)(macro1 * 0.65 + macro2 * 0.35));
                half3 drySavannah = cGrass * half3(1.18h, 1.04h, 0.72h);
                half3 lushHighland = cGrass * half3(0.76h, 0.94h, 0.68h);
                half3 variedGrass = lerp(lushHighland, drySavannah, smoothstep(0.32h, 0.78h, grassPatch)) * (0.90h + 0.18h * (half)detail1);
                albedo = lerp(albedo, variedGrass, splat.g * 0.85h);

                // Subtle concrete/paving block macro weathering on urban ground
                half urbanMod = (half)(0.86 + 0.20 * macro1 + 0.08 * detail1);
                albedo *= lerp((half)(0.88 + 0.18 * macro2), urbanMod, splat.r);

                // Steep riverbank / hillside slope blends naturally toward Nairobi red earth
                float3 N = normalize(IN.normalWS);
                half slope = saturate((0.94h - (half)N.y) * 5.0h);
                albedo = lerp(albedo, cMurram * 0.82h, slope * (1.0h - splat.r * 0.65h));

                // URP Main Light + Cascade Shadows + Ambient Hemisphere
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(N, mainLight.direction));
                half3 direct = mainLight.color * (ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                half3 ambient = SampleSH(N) * 0.92h;

                // Subtle broad specular sheen on weathered cabro/wet areas
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float3 H = normalize(mainLight.direction + V);
                half ndh = saturate(dot(N, H));
                half spec = pow(ndh, 24.0h) * _Smoothness * (0.25h + splat.r * 0.5h) * mainLight.shadowAttenuation;

                half3 finalCol = albedo * (ambient + direct) + mainLight.color * spec * 0.25h;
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
