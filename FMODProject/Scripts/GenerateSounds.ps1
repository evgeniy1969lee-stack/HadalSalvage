# Генерирует синтетические ЗАГЛУШКИ звуков для FMOD-проекта (16 бит, моно, 44.1 кГц).
# Это временные звуки: чтобы события звучали и их можно было проверить. Настоящие записи подменяются прямо в Studio.
param([string]$OutDir = (Join-Path $PSScriptRoot "..\PlaceholderAudio"))

Add-Type -TypeDefinition @"
using System;
using System.IO;

public static class PlaceholderSounds
{
    const int Rate = 44100;
    static Random rng = new Random(1234);

    static float Noise() { return (float)(rng.NextDouble() * 2.0 - 1.0); }

    // однополюсный фильтр нижних частот
    static float[] LowPass(float[] x, double cutoff)
    {
        double a = 1.0 - Math.Exp(-2.0 * Math.PI * cutoff / Rate);
        float[] y = new float[x.Length]; double s = 0;
        for (int i = 0; i < x.Length; i++) { s += a * (x[i] - s); y[i] = (float)s; }
        return y;
    }
    static float[] HighPass(float[] x, double cutoff)
    {
        float[] lp = LowPass(x, cutoff); float[] y = new float[x.Length];
        for (int i = 0; i < x.Length; i++) y[i] = x[i] - lp[i];
        return y;
    }
    static float[] NoiseBuf(double seconds)
    {
        float[] n = new float[(int)(seconds * Rate)];
        for (int i = 0; i < n.Length; i++) n[i] = Noise();
        return n;
    }
    static void Normalize(float[] x, double peak)
    {
        float m = 1e-6f; for (int i = 0; i < x.Length; i++) m = Math.Max(m, Math.Abs(x[i]));
        float g = (float)(peak / m); for (int i = 0; i < x.Length; i++) x[i] *= g;
    }
    // делает буфер зацикливаемым: хвост подмешивается в начало
    static float[] MakeLoop(float[] x, int fade)
    {
        int n = x.Length - fade; float[] y = new float[n];
        for (int i = 0; i < n; i++) y[i] = x[i];
        for (int i = 0; i < fade; i++)
        {
            double t = (double)i / fade;
            y[i] = (float)(y[i] * t + x[n + i] * (1.0 - t));
        }
        return y;
    }
    static double Swell(double t, double a, double b) // 0..1 плавный горб между a и b
    {
        if (t <= a || t >= b) return 0;
        double u = (t - a) / (b - a);
        return Math.Sin(Math.PI * u) * Math.Sin(Math.PI * u);
    }

    static void Write(string dir, string name, float[] x)
    {
        string path = Path.Combine(dir, name);
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = x.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' }); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            for (int i = 0; i < x.Length; i++)
            {
                double v = Math.Max(-1.0, Math.Min(1.0, x[i]));
                w.Write((short)(v * 32000));
            }
        }
    }

    public static void Generate(string dir)
    {
        Directory.CreateDirectory(dir);

        // 1. Дыхание в регуляторе: вдох, пауза, выдох; зацикливается (тишина по краям).
        {
            double len = 3.6; float[] b = LowPass(HighPass(NoiseBuf(len), 500), 3200); float[] y = new float[b.Length];
            for (int i = 0; i < y.Length; i++)
            {
                double t = (double)i / Rate;
                double env = Swell(t, 0.05, 1.5) * 1.0 + Swell(t, 1.8, 3.4) * 0.75;
                double click = (t > 0.05 && t < 0.09) ? Math.Exp(-(t - 0.05) * 160) * Math.Sin(2 * Math.PI * 900 * t) * 0.4 : 0;
                double valve = Math.Sin(2 * Math.PI * 140 * t) * 0.05 * env;
                y[i] = (float)(b[i] * env + click + valve);
            }
            Normalize(y, 0.6); Write(dir, "breath_loop.wav", y);
        }

        // 2. Сердцебиение: два удара (тум-тум) за 0.9 с.
        {
            float[] y = new float[(int)(0.9 * Rate)];
            double[] at = { 0.0, 0.27 }; double[] amp = { 1.0, 0.75 };
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < y.Length; i++)
                {
                    double t = (double)i / Rate - at[k]; if (t < 0) continue;
                    double env = Math.Exp(-t * 18);
                    y[i] += (float)(amp[k] * env * (Math.Sin(2 * Math.PI * (52 + 30 * Math.Exp(-t * 25)) * t) + 0.4 * Math.Sin(2 * Math.PI * 96 * t)));
                }
            Normalize(y, 0.85); Write(dir, "heartbeat_loop.wav", y);
        }

        // 3. Фон: мы ВНУТРИ корпуса под толщей воды. Ровное давящее давление (инфранизкие тона без пульсаций —
        //    никаких «волн прибоя» и «мурчания»), глухой бурый шум за стенкой и редкие тупые удары по корпусу.
        //    Всё срезано выше ~300 Гц: звук идёт через металл и воду. Частоты кратны 1/12 Гц — петля без шва.
        {
            double len = 12.0; int n = (int)(len * Rate) + Rate;
            float[] nz = LowPass(LowPass(NoiseBuf(len + 1), 90), 90);
            float[] y = new float[n];
            double[] knockAt = { 2.7, 7.9, 10.4 }; double[] knockF = { 61, 48, 74 }; double[] knockA = { 0.5, 0.35, 0.25 };
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double s = 0.55 * Math.Sin(2 * Math.PI * (27.0 + 1.0 / 12) * t) + 0.3 * Math.Sin(2 * Math.PI * (38.0 + 2.0 / 12) * t + 1.0)
                         + 0.12 * Math.Sin(2 * Math.PI * (55.0 + 3.0 / 12) * t + 2.0);
                double knocks = 0;
                for (int k = 0; k < knockAt.Length; k++)
                {
                    double u = t - knockAt[k];
                    if (u > 0 && u < 1.5) knocks += knockA[k] * Math.Exp(-u * 5) * Math.Sin(2 * Math.PI * knockF[k] * u);
                }
                y[i] = (float)(s + nz[i] * 9.0 + knocks);
            }
            float[] loop = MakeLoop(LowPass(LowPass(y, 300), 300), Rate); Normalize(loop, 0.55); Write(dir, "abyss_bed_loop.wav", loop);
        }

        // 4. Треск корпуса: скрип металла.
        {
            double len = 2.6; float[] y = new float[(int)(len * Rate)]; double ph = 0;
            for (int i = 0; i < y.Length; i++)
            {
                double t = (double)i / Rate;
                double f = 70 + 55 * Math.Sin(Math.PI * t / len) + 6 * Math.Sin(2 * Math.PI * 7.5 * t);
                ph += 2 * Math.PI * f / Rate;
                double saw = 0; for (int h = 1; h <= 9; h++) saw += Math.Sin(h * ph) / h;
                double env = Swell(t, 0.0, len);
                double stutter = 0.65 + 0.35 * Math.Sin(2 * Math.PI * 22 * t + 3 * Math.Sin(2 * Math.PI * 1.3 * t));
                y[i] = (float)(saw * env * stutter + Noise() * 0.08 * env);
            }
            Normalize(y, 0.7); Write(dir, "hull_creak.wav", y);
        }

        // 5. Пузыри: россыпь коротких «бульков».
        {
            double len = 2.2; float[] y = new float[(int)(len * Rate)];
            for (int k = 0; k < 14; k++)
            {
                double t0 = rng.NextDouble() * (len - 0.3); double f0 = 260 + rng.NextDouble() * 700; double a = 0.3 + rng.NextDouble() * 0.7;
                for (int i = (int)(t0 * Rate); i < y.Length && i < (int)((t0 + 0.2) * Rate); i++)
                {
                    double t = (double)i / Rate - t0;
                    y[i] += (float)(a * Math.Exp(-t * 28) * Math.Sin(2 * Math.PI * f0 * (1 + 2.5 * t) * t));
                }
            }
            Normalize(y, 0.7); Write(dir, "bubbles.wav", y);
        }

        // 6. Далёкий гул: тяжёлый стон давления в толще воды (тональный, без шумового «наката волны»).
        {
            double len = 6.0; float[] nz = LowPass(LowPass(NoiseBuf(len), 80), 80); float[] y = new float[nz.Length];
            for (int i = 0; i < y.Length; i++)
            {
                double t = (double)i / Rate; double env = Math.Min(1.0, t / 0.8) * Math.Exp(-Math.Max(0, t - 1.2) * 0.7);
                double f = 31 - 4 * t / len;
                y[i] = (float)((0.7 * Math.Sin(2 * Math.PI * f * t) + 0.35 * Math.Sin(2 * Math.PI * f * 1.51 * t + 0.7) + nz[i] * 4.0) * env);
            }
            y = LowPass(y, 220); Normalize(y, 0.75); Write(dir, "distant_rumble.wav", y);
        }

        // 7. Радио Сталкера: помехи, писк и «бормотание».
        {
            double len = 4.0; float[] st = HighPass(NoiseBuf(len), 1800); float[] vo = LowPass(HighPass(NoiseBuf(len), 300), 2400);
            float[] y = new float[st.Length];
            for (int i = 0; i < y.Length; i++)
            {
                double t = (double)i / Rate;
                double gate = (Math.Sin(2 * Math.PI * 3.1 * t) + Math.Sin(2 * Math.PI * 7.3 * t + 1) > 0.2) ? 1.0 : 0.25;
                double mumble = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 4.2 * t + 2 * Math.Sin(2 * Math.PI * 0.9 * t));
                double beep = (t > 1.2 && t < 1.32) || (t > 2.7 && t < 2.76) ? Math.Sin(2 * Math.PI * 1180 * t) * 0.5 : 0;
                double env = Math.Min(1.0, Math.Min(t / 0.05, (len - t) / 0.05));
                y[i] = (float)((st[i] * 0.55 * gate + vo[i] * 1.2 * mumble * gate + beep) * env);
            }
            Normalize(y, 0.55); Write(dir, "stalker_radio_loop.wav", y);
        }
    }
}
"@

[PlaceholderSounds]::Generate((New-Item -ItemType Directory -Force $OutDir).FullName)
Get-ChildItem $OutDir -Filter *.wav | Select-Object Name, @{n='KB';e={[math]::Round($_.Length/1KB)}}
