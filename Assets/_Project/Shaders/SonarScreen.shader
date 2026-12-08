// Зелёный CRT-экран наручного сонара (URP Unlit, опаковый, один проход — дёшево для GTX 1060 / Steam Deck).
// Те же свойства, что у Shader Graph по схеме из docs/SONAR_SHADERGRAPH.md: можно подменить материал, не трогая C#.
Shader "Hadal/SonarScreen"
{
    Properties
    {
        _BaseColor("CRT Green", Color) = (0.22, 1.0, 0.42, 1)
        _BgColor("Screen Background", Color) = (0.004, 0.028, 0.014, 1)
        [NoScaleOffset] _TargetsTex("Targets 8x1 (xy pos -1..1, z strength, w height)", 2D) = "black" {}
        _Power("Power", Range(0, 1)) = 1
        _PingProgress("Ping Progress (0..1 ring, >1 off)", Float) = 2
        _Range("Displayed Range (m)", Float) = 6
        _SweepSpeed("Sweep Speed (turns/sec)", Float) = 0.45
        _GridCells("Grid Cells", Float) = 8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "SonarUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TargetsTex);
            SAMPLER(sampler_TargetsTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _BgColor;
                float _Power;
                float _PingProgress;
                float _Range;
                float _SweepSpeed;
                float _GridCells;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;              // -1..1, (0,0) = центр, +y = вперёд
                float r = length(p);
                const float TAU = 6.2831853;

                // --- сетка: кольца каждые 1/3 шкалы, перекрестие и мелкая клетка
                float ringD = abs(frac(r * 3.0 + 0.5) - 0.5) / 3.0;
                float rings = 1.0 - smoothstep(0.0, 0.012, ringD);
                float cross = 1.0 - smoothstep(0.0, 0.008, min(abs(p.x), abs(p.y)));
                float2 cell = abs(frac(p * _GridCells * 0.5 + 0.5) - 0.5);
                float fine = (1.0 - smoothstep(0.0, 0.018, min(cell.x, cell.y))) * 0.35;
                float grid = saturate(rings * 0.9 + cross * 0.55 + fine);

                // --- бегущий радиальный луч: яркий край и затухающий хвост позади
                float ang01 = frac(atan2(p.x, p.y - 1e-4) / TAU);
                float sweep = frac(_Time.y * _SweepSpeed);
                float behind = frac(sweep - ang01);                   // 0 у луча, растёт назад
                float beam = exp(-behind * 7.0) * 0.85 + step(behind, 0.004) * 0.6;

                // --- до 8 затухающих целей из текстуры
                float blips = 0.0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float4 t = SAMPLE_TEXTURE2D_LOD(_TargetsTex, sampler_TargetsTex, float2((k + 0.5) / 8.0, 0.5), 0);
                    float d = length(p - t.xy);
                    float solid = smoothstep(0.075, 0.03, d);
                    float hollow = solid - smoothstep(0.045, 0.012, d);       // выше/ниже игрока — кольцо
                    float halo = smoothstep(0.2, 0.0, d) * 0.3;
                    float shape = lerp(solid, hollow, step(0.3, abs(t.w))) + halo;
                    float tAng = frac(atan2(t.x, t.y - 1e-4) / TAU);   // пустой слот (0,0): atan2(0,0) = NaN на GPU, смещаем
                    float refresh = lerp(0.65, 1.0, exp(-frac(sweep - tAng) * 3.0));   // подсвечивается при проходе луча
                    blips += shape * t.z * refresh;
                }

                // --- кольцо дальнего пинга
                float ringPing = (_PingProgress >= 0.0 && _PingProgress <= 1.0)
                    ? (1.0 - smoothstep(0.0, 0.035, abs(r - _PingProgress))) * (1.0 - _PingProgress) : 0.0;

                float signal = saturate(grid * 0.42 + beam * 0.55 + blips + ringPing * 0.9);

                // --- CRT: строки развёртки, шум, виньетка, круглая маска
                float scan = 0.86 + 0.14 * sin(i.uv.y * 260.0 + _Time.y * 5.0);
                float noise = (Hash21(floor(i.uv * 180.0) + floor(_Time.y * 24.0)) - 0.5) * 0.07;
                float vignette = smoothstep(1.0, 0.72, r);
                float mask = 1.0 - smoothstep(0.965, 0.985, r);

                float3 col = _BgColor.rgb + _BaseColor.rgb * (signal * scan + noise) * vignette;
                col += _BaseColor.rgb * 0.08 * smoothstep(0.985, 0.94, r) * step(0.965, r + 0.001);  // тонкий ободок
                col *= _Power;
                return half4(col * mask + float3(0.003, 0.006, 0.005) * (1.0 - mask), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
