// Custom Function (File) для Shader Graph «SG_SonarScreen»: цели сонара из текстуры 8x1.
// Texel k: xy = позиция цели на экране (-1..1, +y = вперёд), z = яркость 0..1, w = высота (-1..1; |w|>0.3 => кольцо).
// Подключение: Custom Function node → Type: File, Source: этот файл, Name: SonarTargets.
#ifndef HADAL_SONAR_TARGETS_INCLUDED
#define HADAL_SONAR_TARGETS_INCLUDED

void SonarTargets_float(float2 P, UnityTexture2D Targets, float SweepPhase, out float Blips)
{
    const float TAU = 6.2831853;
    float acc = 0.0;
    [unroll] for (int k = 0; k < 8; k++)
    {
        float4 t = SAMPLE_TEXTURE2D_LOD(Targets.tex, Targets.samplerstate, float2((k + 0.5) / 8.0, 0.5), 0);
        float d = length(P - t.xy);
        float solid = smoothstep(0.075, 0.03, d);
        float hollow = solid - smoothstep(0.045, 0.012, d);
        float halo = smoothstep(0.2, 0.0, d) * 0.3;
        float shape = lerp(solid, hollow, step(0.3, abs(t.w))) + halo;
        float tAng = frac(atan2(t.x, t.y - 1e-4) / TAU);   // пустой слот (0,0): atan2(0,0) = NaN на GPU, смещаем
        float refresh = lerp(0.65, 1.0, exp(-frac(SweepPhase - tAng) * 3.0));   // подсветка, когда луч прошёл по цели
        acc += shape * t.z * refresh;
    }
    Blips = acc;
}

void SonarTargets_half(half2 P, UnityTexture2D Targets, half SweepPhase, out half Blips)
{
    float b;
    SonarTargets_float(P, Targets, SweepPhase, b);
    Blips = b;
}

#endif
