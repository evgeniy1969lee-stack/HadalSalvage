// Дешёвая вода для затопленных помещений Сектора 2 (плоскость Room_PowerBay_8x8_Water).
// Один проход, без чтения глубины/opaque-текстуры (нет доп. blit в Render Graph): только alpha blend по цвету + fresnel + блики ряби.
// Тёмный teal в глубине, светлее на скользящих углах, медленная процедурная рябь в мировых координатах (тайлы стыкуются без швов).
Shader "Hadal/AquatisWater"
{
    Properties
    {
        _DeepColor("Deep Color", Color) = (0.02, 0.16, 0.20, 1)
        _ShallowColor("Grazing Color", Color) = (0.10, 0.45, 0.50, 1)
        _Alpha("Base Alpha", Range(0, 1)) = 0.6
        _FresnelPower("Fresnel Power", Float) = 3.0
        _RippleScale("Ripple Scale", Float) = 1.6
        _RippleSpeed("Ripple Speed", Float) = 0.35
        _RippleAmount("Ripple Highlight", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                float _Alpha;
                float _FresnelPower;
                float _RippleScale;
                float _RippleSpeed;
                float _RippleAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float fres = pow(1.0 - saturate(abs(dot(normalize(i.normalWS), V))), _FresnelPower);

                float2 p = i.positionWS.xz * _RippleScale;
                float t = _Time.y * _RippleSpeed;
                float r = sin(p.x * 2.1 + t * 3.0) * sin(p.y * 1.7 - t * 2.3)
                        + sin((p.x + p.y) * 1.3 + t * 1.7);
                float glint = smoothstep(0.9, 1.7, r) * _RippleAmount;

                half3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(fres + glint));
                float a = saturate(_Alpha + fres * 0.3 + glint * 0.5);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
