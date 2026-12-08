// HADAL SALVAGE: стекло визора водолазного шлема (Задача 6, Dev 2).
// Один файл для двух потребителей:
//   1) Shader Graph: нода Custom Function, Type = File, Source = этот файл, Name = VisorGlass
//      (precision Single, Shader Graph сам допишет _float). Схема графа: docs/VISOR_SHADERGRAPH.md.
//   2) Рабочий шейдер Hadal/VisorGlass (VisorGlass.shader) включает этот же файл; свойства совпадают 1-в-1.
// Стекло висит на камере, поэтому «экран» и «стекло» совпадают: всё считается в экранных UV (y вверх).
// Сцену за стеклом берём из _CameraOpaqueTexture, которую URP и так копирует после опаков: второго рендера сцены нет.
// Бюджет (GTX 1060 / Steam Deck): в покое 1 выборка сцены на пиксель; капли, туман и трещины считаются только
// там, где они есть (ветки по uniform-значениям и по маскам), без переключения ключевых слов.

#ifndef HADAL_VISOR_GLASS_INCLUDED
#define HADAL_VISOR_GLASS_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"

#if !defined(SHADERGRAPH_PREVIEW)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#endif

// 6 точек диска для размытия запотевания (кольца радиуса 1 и 0.55, поворачиваются шумом на пиксель).
static const float2 VISOR_DISK[6] =
{
    float2(1.0, 0.0), float2(0.275, 0.476), float2(-0.5, 0.866),
    float2(-0.55, 0.0), float2(-0.5, -0.866), float2(0.275, -0.476)
};

// Сцена за стеклом. LOD 0 задан явно: выборки стоят внутри динамических веток, где неявных производных нет.
float3 Visor_Scene(float2 uv)
{
#if defined(SHADERGRAPH_PREVIEW)
    return float3(0.03, 0.10 + 0.25 * uv.y, 0.12 + 0.2 * uv.x);
#else
    uv = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraOpaqueTexture_TexelSize.xy);
    return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb;
#endif
}

float2 Visor_ScreenSize()
{
#if defined(SHADERGRAPH_PREVIEW)
    return float2(512.0, 512.0);
#else
    return _ScaledScreenParams.xy;
#endif
}

// Хэши без синуса (Hoskins): одинаковые на всех GPU, без полос на больших аргументах.
float Visor_Hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float Visor_Hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float3 Visor_Hash31(float p)
{
    float3 p3 = frac(p * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xxy + p3.yzz) * p3.zyx);
}

float Visor_Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Visor_Hash21(i);
    float b = Visor_Hash21(i + float2(1.0, 0.0));
    float c = Visor_Hash21(i + float2(0.0, 1.0));
    float d = Visor_Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// «A поверх B» для премультиплицированных цветов.
float4 Visor_Over(float4 top, float4 bottom)
{
    return top + bottom * (1.0 - top.a);
}

// Один слой стекающих капель. g: координаты стекла в ширинах колонки (y вверх).
// lens: где пиксель внутри капли (-1..1, для ободка и блика); offs: вектор от центра капли в единицах слоя;
// cover: покрытие каплей или бусинкой следа; wet: мокрый след, который стирает запотевание и мелкую морось.
void Visor_DropLayer(float2 g, float t, float density, out float2 lens, out float2 offs, out float cover, out float wet)
{
    const float H = 3.0;                                          // клетка: 1 колонка в ширину, 3 в высоту
    lens = 0.0; offs = 0.0; cover = 0.0; wet = 0.0;

    float col = floor(g.x);
    g.y += Visor_Hash11(col * 7.31 + 3.7) * H;                    // колонки сдвинуты: капли не идут шеренгой
    float row = floor(g.y / H);
    float2 p = float2(g.x - col, g.y - row * H);                  // x 0..1, y 0..H внутри клетки
    float3 r = Visor_Hash31(col * 37.1 + row * 113.7 + 0.5);
    if (r.x >= density) return;                                   // пустая клетка: плотность растёт с _WaterDrops

    // Капля ползёт вниз рывками: монотонная «лестница» (3 ступени за цикл; 0.05 < 1/18.85, поэтому без отката вверх).
    float phase = frac(t * (0.05 + 0.05 * r.y) + r.z);
    float slide = phase + sin(phase * 18.849556) * 0.05;
    const float yTop = H - 0.3;
    const float yBot = 0.3;
    float y = lerp(yTop, yBot, slide);
    float life = smoothstep(0.0, 0.05, phase) * smoothstep(1.0, 0.8, phase);   // набухает и усыхает
    float radius = max((0.12 + 0.1 * r.z) * life, 1e-3);

    float wobble = r.z * 6.2831853;
    float2 d = p - float2(0.5 + (r.y - 0.5) * 0.45 + sin(y * 2.3 + wobble) * 0.07, y);
    d.y *= d.y > 0.0 ? 0.7 : 1.1;                                 // хвостик вверх, тяжёлое «брюхо» внизу
    float dropCover = smoothstep(radius, radius * 0.75, length(d));

    // Мокрый след над каплей по её же траектории; тает к месту рождения.
    float trailX = 0.5 + (r.y - 0.5) * 0.45 + sin(p.y * 2.3 + wobble) * 0.07;
    float along = step(y, p.y) * (1.0 - saturate((p.y - y) / max(yTop - y, 0.05))) * life;
    float width = radius * 0.5 + 0.015;
    float trail = smoothstep(width, width * 0.3, abs(p.x - trailX)) * along;

    // Бусинки, оставшиеся в следе (ряд через каждые 1/6 высоты).
    float beadRow = (floor(p.y * 6.0) + 0.5) / 6.0;
    float beadAlong = step(y + radius, beadRow) * (1.0 - saturate((beadRow - y) / max(yTop - y, 0.05))) * life;
    float beadR = max(0.05 * beadAlong * (0.5 + 0.5 * Visor_Hash11(beadRow * 17.0 + col)), 1e-3);
    float2 b = float2(p.x - trailX, p.y - beadRow);
    float beadCover = smoothstep(beadR, beadR * 0.55, length(b)) * step(0.002, beadR);

    cover = max(dropCover, beadCover);
    lens = (d / radius) * dropCover + (b / beadR) * beadCover;
    offs = d * dropCover + b * beadCover;
    wet = saturate(trail + dropCover);
}

// ----------------------------------------------------------------------------------------------------------------
// Custom Function для Shader Graph. Входы и выходы в том же порядке, что порты ноды (см. docs/VISOR_SHADERGRAPH.md).
//   ScreenUV       Screen Position (Default).xy           TimeSec     Time.Time
//   WaterDrops     _WaterDrops 0..1 (капли)               FogIntensity _FogIntensity 0..1 (запотевание)
//   CrackMask      _CrackMask 0..3 (удары по стеклу)      CrackFlash  _CrackFlash 0..1 (вспышка удара)
//   DropsTex       _DropsTex: RG линза, B купол, A зерно  CrackTex    _CrackTex: RGB трещины 1..3 удара, A путь от удара
//   CrackTransform _CrackTransform: xy отражение, zw сдвиг рисунка трещин
//   FogColor       _FogColor (rgb цвет конденсата, a подсветка в темноте)
//   FrameColor     _FrameColor (латунь рамки)
//   Refraction     _Refraction: сила линзы капель        Chromatic   _Chromatic: сдвиг RGB вдоль трещин (UV)
//   FrameInset     _FrameInset: размер стекла в рамке (1 = касается краёв кадра)
// Выходы: Color (премультиплирован) и Alpha → Fragment Base Color / Alpha; Blending Mode = Premultiply (One, 1-SrcAlpha).
// ----------------------------------------------------------------------------------------------------------------
void VisorGlass_float(
    float2 ScreenUV, float TimeSec,
    float WaterDrops, float FogIntensity, float CrackMask, float CrackFlash,
    UnityTexture2D DropsTex, UnityTexture2D CrackTex, float4 CrackTransform,
    float4 FogColor, float4 FrameColor,
    float Refraction, float Chromatic, float FrameInset,
    out float3 Color, out float Alpha)
{
    const float3 LUMA = float3(0.2126, 0.7152, 0.0722);
    float2 uv = ScreenUV;
    float2 screen = Visor_ScreenSize();
    float aspect = screen.x / max(screen.y, 1.0);
    float2 px = 1.0 / max(screen, 1.0);
    float2 glass = float2(uv.x * aspect, uv.y);                   // 1 единица = высота кадра

    // ---------- 1. Капли: два слоя стекающих + неподвижная морось из карты нормалей ----------
    // В _CameraOpaqueTexture нет прозрачных объектов (лучи света, частицы). Поэтому картинку заменяют только крупные
    // капли (их линза и есть эффект); морось лишь бликует и затеняет край, иначе в дымке она «прожигает» тёмные точки.
    float2 offsUV = 0.0;
    float dropCover = 0.0;     // покрытие крупными каплями: заменяют картинку преломлённой
    float wipe = 0.0;          // где вода стёрла запотевание (капли, морось, мокрые следы)
    float rim = 0.0;
    float glint = 0.0;
    float drizzleGlint = 0.0;
    float drizzleShade = 0.0;
    [branch] if (WaterDrops > 0.001)
    {
        const float S1 = 4.5;                                     // колонок на высоту кадра: крупные капли
        const float S2 = 10.0;                                    // и средние
        float2 l1, o1, l2, o2;
        float c1, w1, c2, w2;
        Visor_DropLayer(glass * S1, TimeSec, WaterDrops * 0.6, l1, o1, c1, w1);
        Visor_DropLayer(glass * S2 + float2(31.7, 11.3), TimeSec * 1.3, WaterDrops * 0.85, l2, o2, c2, w2);
        float wet = saturate(w1 + w2);

        float4 s = SAMPLE_TEXTURE2D_LOD(DropsTex.tex, DropsTex.samplerstate, glass * 2.6, 0);
        float sLife = frac(TimeSec * 0.03 + s.a * 7.0);           // морось медленно появляется и высыхает
        float sShow = step(s.a, WaterDrops * 0.5) * smoothstep(0.0, 0.15, sLife) * smoothstep(1.0, 0.7, sLife) * (1.0 - wet);
        float sCover = saturate(s.b * 2.5) * sShow;
        float2 sLens = s.rg * 2.0 - 1.0;                          // вектор от центра капли / RMAX
        float sEdge = (1.0 - s.b) * (1.0 - s.b);
        drizzleShade = sEdge * sCover * 0.3;
        drizzleGlint = saturate(dot(sLens * rsqrt(max(dot(sLens, sLens), 1e-8)), float2(-0.6, 0.8))) * sEdge * sCover * 0.5;

        float2 run = o1 / S1 + o2 / S2;                           // в высотах кадра
        offsUV = -run * Refraction * float2(1.0 / aspect, 1.0);   // минус: капля-линза переворачивает вид

        float2 lens = c1 >= c2 ? l1 : l2;
        dropCover = max(c1, c2);
        wipe = max(saturate(wet + dropCover), sCover);
        rim = smoothstep(0.7, 1.0, length(lens)) * dropCover * 0.8;                          // тонкий тёмный ободок
        glint = smoothstep(0.38, 0.05, length(lens - float2(-0.32, 0.42))) * dropCover       // блик-полумесяц сверху
              + smoothstep(0.5, 0.15, length(lens - float2(0.25, -0.45))) * dropCover * 0.35; // каустика снизу
    }

    // ---------- 2. Трещины: маска из текстуры раскрывается от точки удара ----------
    float crack = 0.0;
    float crackLine = 0.0;
    float2 crackN = 0.0;
    [branch] if (CrackMask > 0.001)
    {
        float2 cuv = float2(0.5 + (uv.x - 0.5) * aspect * 0.5, uv.y);     // текстура 2:1 вписана по высоте кадра
        cuv = (cuv - 0.5) * CrackTransform.xy + 0.5 + CrackTransform.zw;    // своя раскладка на каждую серию ударов
        float3 grow = saturate(CrackMask - float3(0.0, 1.0, 2.0)) * 1.15;
        float4 c0 = SAMPLE_TEXTURE2D_LOD(CrackTex.tex, CrackTex.samplerstate, cuv, 0);
        float4 cx = SAMPLE_TEXTURE2D_LOD(CrackTex.tex, CrackTex.samplerstate, cuv + float2(CrackTex.texelSize.x, 0.0), 0);
        float4 cy = SAMPLE_TEXTURE2D_LOD(CrackTex.tex, CrackTex.samplerstate, cuv + float2(0.0, CrackTex.texelSize.y), 0);
        float3 g0 = saturate((grow - c0.a) * 8.0);                // фронт трещины: A = путь от точки удара 0..1
        float f0 = max(max(c0.r * g0.x, c0.g * g0.y), c0.b * g0.z);
        float fx = max(max(cx.r * g0.x, cx.g * g0.y), cx.b * g0.z);
        float fy = max(max(cy.r * g0.x, cy.g * g0.y), cy.b * g0.z);
        float2 grad = float2(fx - f0, fy - f0) * CrackTransform.xy;  // ориентация экрана с учётом отражений
        crackN = grad / (length(grad) + 1e-4);
        crack = f0;
        crackLine = smoothstep(0.45, 0.85, f0);
        offsUV += crackN * crack * Chromatic * 0.75 * float2(1.0 / aspect, 1.0);   // край скола ломает картинку
    }

    // ---------- 3. Сцена за стеклом (+ хроматический сдвиг вдоль трещин) ----------
    float2 uvR = uv + offsUV;
    float3 scene = Visor_Scene(uvR);
    [branch] if (crack > 0.01)
    {
        float2 ca = crackN * Chromatic * crack * (1.0 + CrackFlash * 2.5) * float2(1.0 / aspect, 1.0);
        scene.r = Visor_Scene(uvR + ca).r;
        scene.b = Visor_Scene(uvR - ca).b;
    }
    // Край капли: полное внутреннее отражение. Линза собирает свет (и отчасти возвращает дымку, которой нет в opaque-текстуре).
    scene *= (1.0 - rim * 0.7) * (1.0 + dropCover * 0.3);
    float sceneLum = dot(scene, LUMA);
    scene += glint * (0.1 + sceneLum * 1.5) * float3(0.85, 0.97, 1.0);

    // ---------- 4. Запотевание: от краёв к центру, рваный фронт, мокрые следы капель его стирают ----------
    float fogA = 0.0;
    float grain = 1.0;
    float3 fogCol = 0.0;
    [branch] if (FogIntensity > 0.001)
    {
        float2 q = abs(uv * 2.0 - 1.0);
        float edge = pow(q.x * q.x * q.x + q.y * q.y * q.y, 1.0 / 3.0);    // 0 в центре, 1 у краёв кадра
        float n = Visor_Noise(glass * 3.0 + TimeSec * 0.02) * 0.65 + Visor_Noise(glass * 8.0 - TimeSec * 0.03) * 0.35;
        float threshold = 1.05 - FogIntensity * 1.45;             // при 1 фронт доходит до центра
        float mask = smoothstep(threshold - 0.15, threshold + 0.15, edge + (n - 0.5) * 0.5);
        grain = lerp(0.6, 1.0, Visor_Noise(glass * 40.0));        // микрокапли конденсата
        fogA = mask * grain * lerp(0.7, 0.95, saturate(edge)) * saturate(FogIntensity * 3.0);
        fogA *= 1.0 - wipe * 0.85;
    }
    [branch] if (fogA > 0.003)
    {
        float sn, cs;
        sincos(Visor_Hash21(uv * screen) * 6.2831853, sn, cs);    // поворот диска на пиксель: зерно вместо полос
        float2 rad = px * lerp(3.0, 12.0, fogA);
        float3 acc = scene;
        [unroll] for (int k = 0; k < 6; k++)
        {
            float2 v = VISOR_DISK[k];
            acc += Visor_Scene(uvR + float2(cs * v.x - sn * v.y, sn * v.x + cs * v.y) * rad);
        }
        float3 blurred = acc / 7.0;
        // Конденсат рассеивает свет: картинка мутнеет, тёмное затягивает молочной дымкой, яркое расплывается ореолом.
        fogCol = blurred * 0.65 + FogColor.rgb * (FogColor.a * 0.12 + dot(blurred, LUMA) * 1.4);
        fogCol *= lerp(0.85, 1.15, grain);
    }

    // ---------- 5. Рамка шлема: суперэллипс, латунная кромка, тень стекла у рамки ----------
    float2 ef = abs((uv * 2.0 - 1.0) * float2(aspect, 1.0)) / (float2(aspect, 1.0) * FrameInset);
    float e = pow(pow(ef.x, 6.0) + pow(ef.y, 6.0), 1.0 / 6.0);   // 1 = кромка стекла
    float aa = max(fwidth(e), 1e-4) * 1.5;
    float frameA = smoothstep(1.0 - aa, 1.0 + aa, e);
    float lipD = (e - 1.012) / 0.009;
    float lip = exp(-lipD * lipD);                                // pow() от отрицательного числа дал бы NaN
    float innerShadow = smoothstep(0.82, 1.0, e) * 0.45;
    float light = sceneLum * 0.5 + 0.015;                         // рамку освещает то же, что видно рядом с ней
    float3 frameCol = FrameColor.rgb * light * (0.3 + lip * 3.0);

    // ---------- 6. Сборка слоёв (премультиплированно) ----------
    float aRefr = saturate(max(dropCover, crack));
    float4 P = float4(scene * aRefr, aRefr);
    float3 drizzleLight = drizzleGlint * (0.08 + sceneLum * 1.5) * float3(0.85, 0.97, 1.0);
    P = Visor_Over(float4(drizzleLight, drizzleShade), P);       // морось: блик складывается, тень края приглушает
    P = Visor_Over(float4(fogCol * fogA, fogA), P);
    const float3 GLASS_WHITE = float3(0.75, 0.9, 0.95);
    float frost = crack * 0.3;                                    // раздробленное стекло вокруг скола рассеивает свет
    P = Visor_Over(float4(GLASS_WHITE * (0.05 + sceneLum * 1.5) * frost, frost * 0.6), P);
    float facing = saturate(0.5 + 0.5 * dot(crackN, float2(-0.55, 0.83)));   // одна грань скола светлее другой
    float3 crackCol = lerp(scene * 0.25, GLASS_WHITE * (0.25 + sceneLum * 3.0), facing) * (1.0 + CrackFlash * 3.0);
    P = Visor_Over(float4(crackCol * crackLine, crackLine), P);
    P = Visor_Over(float4(0.0, 0.0, 0.0, innerShadow), P);
    P = Visor_Over(float4(frameCol * frameA, frameA), P);

    // Премультиплированный выход (блики мороси — чистое сложение света при нулевой альфе).
    // Shader Graph: Blending Mode = Premultiply (URP Unlit не домножает Base Color на альфу); .shader: Blend One OneMinusSrcAlpha.
    Color = P.rgb;
    Alpha = saturate(P.a);
}

#endif // HADAL_VISOR_GLASS_INCLUDED
