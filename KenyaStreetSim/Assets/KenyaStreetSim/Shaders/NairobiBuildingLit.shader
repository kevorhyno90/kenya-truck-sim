Shader "KenyaStreetSim/NairobiBuildingLit"
{
    Properties
    {
        _BaseMap    ("Albedo (RGB) WindowMask (A)", 2D) = "white" {}
        _BaseColor  ("Base Tint", Color) = (1, 1, 1, 1)
        _BumpMap    ("Normal Map", 2D) = "bump" {}
        _BumpScale  ("Normal Strength", Range(0, 2)) = 0.65
        _Smoothness ("Wall Smoothness", Range(0, 1)) = 0.20
        _GlassSmooth("Window Smoothness", Range(0, 1)) = 0.88
        _Metallic   ("Metallic", Range(0, 1)) = 0.08
        _SkyReflect ("Sky Reflection Tint", Color) = (0.46, 0.66, 0.88, 1)
        _NightTint  ("Night Window Glow Color", Color) = (1.0, 0.84, 0.52, 1)
        _NightBoost ("Night Emissive Strength", Range(0, 4)) = 1.65
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 250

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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            float _NairobiNightGlow;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _Smoothness;
                half   _GlassSmooth;
                half   _Metallic;
                half4  _SkyReflect;
                half4  _NightTint;
                half   _NightBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                // Default vertex color to white if mesh has no colors
                OUT.color = (IN.color.r + IN.color.g + IN.color.b) < 0.01h ? half4(1, 1, 1, 1) : IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half winMask = tex.a;

                // Apply subtle per-building architectural tint ONLY to walls/cladding (preserve window glass tone!)
                half3 wallTint = lerp(IN.color.rgb, half3(1, 1, 1), winMask * 0.65h);
                half3 albedo = tex.rgb * _BaseColor.rgb * wallTint;

                // Perturb world normal slightly from architectural facade normal map (triplanar-free fast tangent basis)
                float3 N = normalize(IN.normalWS);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 upRef = abs(N.y) < 0.92 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 T = normalize(cross(upRef, N));
                float3 B = cross(N, T);
                N = normalize(T * nTS.x + B * nTS.y + N * nTS.z);

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndl = saturate(dot(N, mainLight.direction));
                half shadow = mainLight.shadowAttenuation;

                // Warm sunlit direct lighting + rich highland sky/ground hemisphere bounce (shadow sides alive!)
                half3 direct = mainLight.color * (ndl * shadow);
                half upF = N.y * 0.5h + 0.5h;
                half3 skyAmb = unity_AmbientSky.rgb;
                half3 eqAmb  = unity_AmbientEquator.rgb;
                half3 gndAmb = unity_AmbientGround.rgb;
                half3 ambient = lerp(gndAmb, eqAmb, saturate(upF * 2.0h)) * 0.55h + lerp(eqAmb, skyAmb, saturate(upF * 2.0h - 1.0h)) * 0.55h;

                // Crisp Fresnel sky + sun specular reflection on Nairobi glass curtainwalls & windows!
                half smoothVal = lerp(_Smoothness, _GlassSmooth, winMask);
                half fresnel = pow(1.0h - saturate(dot(N, V)), 3.2h);
                float3 H = normalize(mainLight.direction + V);
                half specPow = lerp(18.0h, 96.0h, smoothVal);
                half spec = pow(saturate(dot(N, H)), specPow) * lerp(0.08h, 0.95h, winMask) * shadow;
                half dayF = saturate(1.0h - (half)_NairobiNightGlow);
                half3 skyRefl = _SkyReflect.rgb * (fresnel * winMask * (0.28h + 0.52h * dayF));

                half3 lit = albedo * (ambient + direct) + skyRefl + mainLight.color * spec;

                // Subtle urban night glow on random lit office/apartment windows at dusk & night!
                half night = saturate((half)_NairobiNightGlow);
                if (night > 0.02h && winMask > 0.45h)
                {
                    float2 winCell = floor(IN.uv * float2(6.0, 4.0) + floor(IN.positionWS.xz * 0.04));
                    float rnd = hash21(winCell);
                    half litChance = smoothstep(0.42, 0.58, rnd);
                    half warmShift = lerp(0.85h, 1.15h, (half)hash21(winCell + 19.7));
                    lit += _NightTint.rgb * (winMask * litChance * night * _NightBoost * warmShift);
                }

                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0h);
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
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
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
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
