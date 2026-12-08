// Фейковый объёмный свет: аддитивный конус вдоль Spot Light. Дёшево (один проход, без raymarch), под 60+ FPS на GTX 1060 / Steam Deck.
// Яркость: толще в центре силуэта (fresnel), затухает от вершины и к дальнему концу, гаснет вплотную к камере,
// «пыль» медленно ползёт по миру — луч дышит, а не лежит плоской картинкой.
Shader "Hadal/LightShaft"
{
    Properties
    {
        _Color("Color", Color) = (0.5, 0.9, 1, 1)
        _Intensity("Intensity", Float) = 0.3
        _EdgePower("Edge Power (softness)", Float) = 1.8
        _FalloffPower("Length Falloff", Float) = 1.3
        _NearFade("Near Camera Fade (m)", Float) = 1.5
        _DustAmount("Dust Modulation", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _EdgePower;
                float _FalloffPower;
                float _NearFade;
                float _DustAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 toCam = GetCameraPositionWS() - i.positionWS;
                float dist = length(toCam);
                float3 V = toCam / max(dist, 1e-4);

                float fres = pow(saturate(abs(dot(normalize(i.normalWS), V))), _EdgePower);
                float along = smoothstep(0.0, 0.14, i.uv.y) * pow(saturate(1.0 - i.uv.y), _FalloffPower);
                float near = saturate((dist - 0.25) / max(_NearFade, 0.01));

                float t = _Time.y;
                float dust = 0.5 + 0.5 * sin(dot(i.positionWS, float3(2.7, 3.3, 2.1)) + t * 0.7) * sin(dot(i.positionWS, float3(-1.9, 2.2, 3.1)) - t * 0.45);
                dust = lerp(1.0, 0.35 + dust * 1.3, _DustAmount);

                float a = fres * along * near * dust * _Intensity;
                return half4(_Color.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
