// Стекло визора шлема (URP, прозрачный, один проход). Вся логика в VisorGlass.hlsl: тот же файл подключается
// в Shader Graph нодой Custom Function (docs/VISOR_SHADERGRAPH.md), имена свойств совпадают 1-в-1,
// поэтому материал можно перевести на граф, не трогая SuitVisorController.
// Рисуется на меше-«чаше» перед глазом: ZTest Always (всё снаружи шлема дальше стекла), очередь Transparent+50
// (после воды и частиц). Сцену берёт из _CameraOpaqueTexture: второго рендера сцены нет.
Shader "Hadal/VisorGlass"
{
    Properties
    {
        _WaterDrops("Water Drops", Range(0, 1)) = 0
        _FogIntensity("Fog Intensity", Range(0, 1)) = 0
        _CrackMask("Crack Mask (hits 0..3)", Range(0, 3)) = 0
        _CrackFlash("Crack Flash", Range(0, 1)) = 0
        [NoScaleOffset] _DropsTex("Drops (RG lens, B dome, A seed)", 2D) = "black" {}
        [NoScaleOffset] _CrackTex("Cracks (RGB hits 1-3, A path from impact)", 2D) = "black" {}
        _CrackTransform("Crack Layout (xy flip, zw offset)", Vector) = (1, 1, 0, 0)
        _FogColor("Fog Color (a = glow in dark)", Color) = (0.42, 0.55, 0.57, 1)
        _FrameColor("Frame Brass", Color) = (0.62, 0.45, 0.22, 1)
        _Refraction("Drop Refraction", Range(0, 3)) = 1.6
        _Chromatic("Crack Chromatic Shift (UV)", Range(0, 0.02)) = 0.004
        _FrameInset("Glass Size In Frame", Range(0.9, 1.3)) = 1.06
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "VisorGlass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha        // премультиплированный выход VisorGlass_float
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"

            TEXTURE2D(_DropsTex);
            SAMPLER(sampler_DropsTex);
            TEXTURE2D(_CrackTex);
            SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DropsTex_TexelSize;
                float4 _CrackTex_TexelSize;
                float4 _CrackTransform;
                float4 _FogColor;
                float4 _FrameColor;
                float _WaterDrops;
                float _FogIntensity;
                float _CrackMask;
                float _CrackFlash;
                float _Refraction;
                float _Chromatic;
                float _FrameInset;
            CBUFFER_END

            #include "Assets/_Project/Shaders/VisorGlass.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 color;
                float alpha;
                VisorGlass_float(GetNormalizedScreenSpaceUV(i.positionCS), _Time.y,
                    _WaterDrops, _FogIntensity, _CrackMask, _CrackFlash,
                    UnityBuildTexture2DStructNoScale(_DropsTex), UnityBuildTexture2DStructNoScale(_CrackTex), _CrackTransform,
                    _FogColor, _FrameColor, _Refraction, _Chromatic, _FrameInset,
                    color, alpha);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
