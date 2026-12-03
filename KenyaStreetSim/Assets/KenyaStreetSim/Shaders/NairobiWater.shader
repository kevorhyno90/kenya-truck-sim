Shader "KenyaStreetSim/NairobiWater"
{
    Properties
    {
        _DeepColor    ("Deep Water Color", Color) = (0.07, 0.21, 0.23, 1)
        _ShallowColor ("Shallow / Bank Color", Color) = (0.14, 0.30, 0.27, 1)
        _SkyColor     ("Sky Reflection Tint", Color) = (0.58, 0.74, 0.88, 1)
        _WaveScale    ("Ripple Scale", Float) = 0.28
        _WaveSpeed    ("Flow Speed", Float) = 0.55
        _WaveStrength ("Ripple Normal Strength", Range(0, 0.5)) = 0.14
        _Smoothness   ("Water Gloss", Range(0.5, 1.0)) = 0.94
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _SkyColor;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveStrength;
                half  _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
            };

            float waveHeight(float2 p, float t)
            {
                float w1 = sin(p.x * 1.15 + t * 1.4 + sin(p.y * 0.75 - t * 0.9));
                float w2 = cos(p.y * 1.45 - t * 1.1 + cos(p.x * 0.90 + t * 0.7));
                float w3 = sin((p.x + p.y) * 2.35 + t * 2.1) * 0.45;
                return (w1 + w2 + w3) * 0.33;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz * _WaveScale;
                float t = _Time.y * _WaveSpeed;
                float eps = 0.08;
                float h0 = waveHeight(p, t);
                float hx = waveHeight(p + float2(eps, 0.0), t);
                float hz = waveHeight(p + float2(0.0, eps), t);

                float3 N = normalize(float3((h0 - hx) * _WaveStrength / eps, 1.0, (h0 - hz) * _WaveStrength / eps));
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                half fresnel = pow(1.0h - saturate(dot(N, V)), 3.2h);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate((half)(h0 * 0.45 + 0.45)));
                half ndl = saturate(dot(N, mainLight.direction));
                half3 litBody = waterBody * (SampleSH(N) * 0.75h + mainLight.color * ndl * mainLight.shadowAttenuation);

                // Sky Fresnel reflection + crisp sun sparkle
                half3 skyRefl = _SkyColor.rgb * (0.45h + 0.55h * saturate(mainLight.direction.y * 1.8h));
                half3 col = lerp(litBody, skyRefl, saturate(fresnel * 0.78h + 0.14h));

                float3 H = normalize(mainLight.direction + V);
                half spec = pow(saturate(dot(N, H)), 140.0h) * _Smoothness * mainLight.shadowAttenuation;
                col += mainLight.color * spec * 1.15h;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
