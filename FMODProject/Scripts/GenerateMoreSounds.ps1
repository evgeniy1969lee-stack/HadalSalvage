# Вторая партия синтетических ЗАГЛУШЕК: инструменты, шаги, шкаф, UI, эмбиент. 16 бит, моно, 44.1 кГц.
# Настоящие записи подменяются в Studio; события и автоматизация от этого не меняются.
param([string]$OutDir = (Join-Path $PSScriptRoot "..\PlaceholderAudio"))

Add-Type -TypeDefinition @"
using System;
using System.IO;

public static class MoreSounds
{
    const int R = 44100;
    static Random rng = new Random(777);
    static double N() { return rng.NextDouble() * 2.0 - 1.0; }
    static float[] Buf(double s) { return new float[(int)(s * R)]; }
    static double T(int i) { return (double)i / R; }

    static float[] LP(float[] x, double c) { double a = 1 - Math.Exp(-2 * Math.PI * c / R), s = 0; var y = new float[x.Length]; for (int i = 0; i < x.Length; i++) { s += a * (x[i] - s); y[i] = (float)s; } return y; }
    static float[] HP(float[] x, double c) { var l = LP(x, c); var y = new float[x.Length]; for (int i = 0; i < x.Length; i++) y[i] = x[i] - l[i]; return y; }
    static float[] BP(float[] x, double lo, double hi) { return LP(HP(x, lo), hi); }
    static float[] Noise(double s) { var b = Buf(s); for (int i = 0; i < b.Length; i++) b[i] = (float)N(); return b; }
    static double Hump(double t, double a, double b) { if (t <= a || t >= b) return 0; double u = (t - a) / (b - a); return Math.Sin(Math.PI * u) * Math.Sin(Math.PI * u); }
    static double Dec(double t, double t0, double k) { return t < t0 ? 0 : Math.Exp(-(t - t0) * k); }
    static void Norm(float[] x, double p) { float m = 1e-6f; foreach (var v in x) m = Math.Max(m, Math.Abs(v)); float g = (float)(p / m); for (int i = 0; i < x.Length; i++) x[i] *= g; }
    static float[] Loop(float[] x, int fade) { int n = x.Length - fade; var y = new float[n]; Array.Copy(x, y, n); for (int i = 0; i < fade; i++) { double t = (double)i / fade; y[i] = (float)(y[i] * t + x[n + i] * (1 - t)); } return y; }
    static void Add(float[] y, double t0, Func<double, double> f, double len) { int a = (int)(t0 * R), b = Math.Min(y.Length, (int)((t0 + len) * R)); for (int i = Math.Max(0, a); i < b; i++) y[i] += (float)f(T(i) - t0); }
    // металлический удар: неравномерные обертоны с затуханием
    static double Metal(double t, double f, double k) { if (t < 0) return 0; return Math.Exp(-t * k) * (Math.Sin(2 * Math.PI * f * t) + 0.6 * Math.Sin(2 * Math.PI * f * 2.76 * t) * Math.Exp(-t * k) + 0.35 * Math.Sin(2 * Math.PI * f * 5.40 * t) * Math.Exp(-t * k * 1.5)); }
    static double Thud(double t, double f) { return t < 0 ? 0 : Math.Exp(-t * 22) * Math.Sin(2 * Math.PI * (f + 40 * Math.Exp(-t * 30)) * t); }
    static void Bubbles(float[] y, double t0, double len, int count, double amp) { for (int k = 0; k < count; k++) { double s = t0 + rng.NextDouble() * len, f = 300 + rng.NextDouble() * 900, a = amp * (0.4 + 0.6 * rng.NextDouble()); Add(y, s, t => a * Math.Exp(-t * 30) * Math.Sin(2 * Math.PI * f * (1 + 2.5 * t) * t), 0.15); } }

    // Металлический скрежет створки по раме: шум трения с «прерывистым» прилипанием-проскальзыванием и звон
    // пластины на её резонансах. clangAt >= 0 — в конце тяжёлый лязг защёлки; start > 0 — сначала щелчок замка.
    static void Scrape(string d, string name, double start, double dur, double[] partials, double amp, double clangAt)
    {
        double len = start + dur + (clangAt >= 0 ? 0.75 : 0.3);
        var y = Buf(len);
        if (start > 0) Add(y, 0, t => 0.8 * Metal(t, 2100, 90) + 0.5 * Thud(t, 140), 0.15);
        var fr = BP(Noise(len), 900, 5200);
        double[] pa = { 0.5, 0.3, 0.2 };
        for (int i = 0; i < y.Length; i++)
        {
            double t = T(i) - start;
            if (t <= 0 || t >= dur) continue;
            double env = Math.Min(1, t / 0.04) * Math.Pow(1 - t / dur, 0.7);
            double rasp = 0.35 + 0.65 * Math.Pow(0.5 + 0.5 * Math.Sin(2 * Math.PI * (34 + 9 * Math.Sin(2 * Math.PI * 2.3 * t)) * t), 3);
            double ring = 0; for (int k = 0; k < partials.Length; k++) ring += pa[k] * Math.Sin(2 * Math.PI * partials[k] * (1 + 0.01 * Math.Sin(2 * Math.PI * 3 * t)) * t);
            y[i] += (float)(amp * env * rasp * (fr[i] * 1.6 + ring * 0.22));
        }
        if (clangAt >= 0)
        {
            Add(y, clangAt, t => 1.5 * Thud(t, 70) + 0.9 * Metal(t, 380, 7), 0.7);
            Add(y, clangAt + 0.03, t => 0.5 * Metal(t, 2100, 90), 0.1);
        }
        W(d, name, LP(y, 6500), 0.85);
    }

    static void W(string dir, string name, float[] x, double peak)
    {
        Norm(x, peak);
        using (var w = new BinaryWriter(File.Create(Path.Combine(dir, name))))
        {
            int bytes = x.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(R); w.Write(R * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (var v in x) w.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
        }
    }

    public static void Generate(string d)
    {
        Directory.CreateDirectory(d);

        // ---------- игрок ----------
        for (int v = 0; v < 4; v++)   // шаги: тяжёлые магнитные ботинки скафандра — низкое «ТУН» с весом, металл лишь призвуком
        {
            var y = Buf(0.75); double th = 42 + v * 3, body = 92 + v * 7, f = 210 + v * 23;
            Add(y, 0.0, t => 1.7 * Math.Exp(-t * 8.5) * Math.Sin(2 * Math.PI * (th + 28 * Math.Exp(-t * 18)) * t)
                           + 0.55 * Thud(t, body) + 0.16 * Metal(t, f, 22), 0.75);
            var n = LP(Noise(0.75), 500); for (int i = 0; i < y.Length; i++) y[i] += (float)(n[i] * 1.4 * Dec(T(i), 0, 28));
            W(d, "footstep_" + (v + 1) + ".wav", LP(LP(y, 1300), 1300), 0.9);
        }
        // движение в воде: ровный глухой поток, без «наката волн» (никакой периодической раскачки громкости)
        { var n = LP(LP(Noise(5), 420), 420); var y = Buf(5); for (int i = 0; i < y.Length; i++) y[i] = n[i]; Bubbles(y, 0, 4.5, 4, 0.04); W(d, "swim_move_loop.wav", Loop(LP(y, 900), R / 2), 0.45); }
        { var n = BP(Noise(0.9), 200, 1600); var y = Buf(0.9); for (int i = 0; i < y.Length; i++) y[i] = (float)(n[i] * Hump(T(i), 0, 0.85)); Bubbles(y, 0.2, 0.6, 12, 0.3); W(d, "swim_dash.wav", y, 0.7); }
        { var y = Buf(0.7); Add(y, 0, t => 1.3 * Thud(t, 60) + 0.5 * Metal(t, 260, 9), 0.7); Add(y, 0.02, t => 0.25 * Math.Sin(2 * Math.PI * 50 * t) * Math.Exp(-t * 6), 0.6); W(d, "boots_on.wav", LP(y, 2600), 0.8); }
        { var y = Buf(0.6); Add(y, 0, t => 0.6 * Metal(t, 900, 40), 0.2); var n = HP(Noise(0.6), 1500); for (int i = 0; i < y.Length; i++) y[i] += (float)(n[i] * 0.35 * Hump(T(i), 0.03, 0.55)); W(d, "boots_off.wav", y, 0.6); }
        { var n = HP(Noise(3), 2500); var y = Buf(3); for (int i = 0; i < y.Length; i++) y[i] = (float)(n[i] * (0.8 + 0.2 * Math.Sin(2 * Math.PI * 9 * T(i)))); Bubbles(y, 0, 2.8, 16, 0.25); W(d, "suit_leak_loop.wav", Loop(y, R / 3), 0.5); }
        { var y = Buf(0.9); var n = HP(Noise(0.9), 2500); for (int i = 0; i < y.Length; i++) y[i] = (float)(n[i] * Dec(T(i), 0, 25)); Add(y, 0.005, t => 0.5 * (Math.Sin(2 * Math.PI * 3100 * t) + Math.Sin(2 * Math.PI * 4700 * t) + Math.Sin(2 * Math.PI * 6300 * t)) * Math.Exp(-t * 9), 0.85); W(d, "visor_crack.wav", y, 0.75); }

        // ---------- гарпун ----------
        { var y = Buf(1.0); var n = BP(Noise(1.0), 300, 5000); for (int i = 0; i < y.Length; i++) y[i] = (float)(n[i] * Dec(T(i), 0, 14)); Add(y, 0, t => 1.4 * Thud(t, 55), 0.5); Bubbles(y, 0.08, 0.8, 18, 0.25); W(d, "harpoon_fire.wav", y, 0.85); }
        { var y = Buf(1.3); for (int k = 0; k < 5; k++) Add(y, 0.08 + k * 0.13, t => Metal(t, 1500 + k * 60, 60), 0.12); var n = HP(Noise(1.3), 2000); for (int i = 0; i < y.Length; i++) y[i] += (float)(n[i] * 0.4 * Hump(T(i), 0.8, 1.28)); W(d, "harpoon_reload.wav", y, 0.65); }
        { var y = Buf(0.8); Add(y, 0, t => 1.1 * Thud(t, 90) + 0.7 * Metal(t, 520, 11), 0.8); W(d, "harpoon_impact.wav", LP(y, 3500), 0.8); }

        // ---------- резак, фонарь, сонар, переключение, заплатка, шашка ----------
        { var y = Buf(2.5); double ph = 0; var c = HP(Noise(2.5), 1200); for (int i = 0; i < y.Length; i++) { double t = T(i); ph += 2 * Math.PI * (118 + 4 * Math.Sin(2 * Math.PI * 7 * t)) / R; double saw = 0; for (int h = 1; h < 12; h++) saw += Math.Sin(h * ph) / h; double crackle = rng.NextDouble() < 0.004 ? 1.0 : 0.0; y[i] = (float)(0.35 * saw + c[i] * (0.35 + crackle * 3)); } Bubbles(y, 0, 2.4, 30, 0.2); W(d, "cutter_loop.wav", Loop(y, R / 4), 0.6); }
        { var y = Buf(0.15); Add(y, 0, t => Metal(t, 2600, 120), 0.05); Add(y, 0.06, t => 0.7 * Metal(t, 2200, 140), 0.05); W(d, "flashlight_click.wav", y, 0.5); }
        { var y = Buf(2.6); for (int e = 0; e < 4; e++) { double a = Math.Pow(0.45, e); Add(y, e * 0.42, t => a * Math.Sin(2 * Math.PI * 1450 * t) * Math.Min(1, t / 0.01) * Math.Exp(-t * 5.5), 1.2); } W(d, "sonar_ping.wav", y, 0.6); }
        { var y = Buf(0.3); Add(y, 0, t => 0.8 * Metal(t, 1800, 70), 0.08); var n = BP(Noise(0.3), 800, 4000); for (int i = 0; i < y.Length; i++) y[i] += (float)(n[i] * 0.3 * Hump(T(i), 0.05, 0.25)); Add(y, 0.22, t => 0.6 * Metal(t, 1300, 80), 0.08); W(d, "tool_switch.wav", y, 0.5); }
        { var n = BP(Noise(1.6), 600, 4500); var y = Buf(1.6); for (int i = 0; i < y.Length; i++) y[i] = (float)(n[i] * (0.7 + 0.3 * Math.Sin(2 * Math.PI * 13 * T(i)))); Bubbles(y, 0, 1.5, 25, 0.3); W(d, "patch_spray_loop.wav", Loop(y, R / 5), 0.5); }
        { var y = Buf(0.6); Add(y, 0, t => Thud(t, 110) + 0.4 * Metal(t, 700, 25), 0.6); W(d, "patch_done.wav", y, 0.6); }
        { var y = Buf(1.3); var n = HP(Noise(1.3), 1800); for (int i = 0; i < y.Length; i++) { double t = T(i); y[i] = (float)(n[i] * (Hump(t, 0, 0.25) * 0.8 + Hump(t, 0.2, 1.25) * 0.5)); } Bubbles(y, 0.2, 1.0, 20, 0.3); W(d, "flare_throw.wav", y, 0.7); }
        { var n = BP(Noise(2.2), 900, 6000); var y = Buf(2.2); for (int i = 0; i < y.Length; i++) { double cr = rng.NextDouble() < 0.006 ? 2.5 : 1.0; y[i] = (float)(n[i] * 0.6 * cr); } Bubbles(y, 0, 2.1, 22, 0.25); W(d, "flare_burn_loop.wav", Loop(y, R / 4), 0.45); }

        // ---------- шкаф, инвентарь ----------
        // шкаф: БЕЗ тонального «стона» петель. Закрыть = металлический скрежет створки по раме + тяжёлый лязг защёлки.
        Scrape(d, "locker_enter.wav", 0.0, 0.85, new[] { 612.0, 1418.0, 2290.0 }, 1.0, 0.9);
        Scrape(d, "locker_exit.wav", 0.12, 0.55, new[] { 540.0, 1290.0, 2610.0 }, 0.7, -1);
        { var y = Buf(0.45); for (int k = 0; k < 14; k++) { double s = k * 0.025; Add(y, s, t => N() * Math.Exp(-t * 300), 0.02); } var n = BP(Noise(0.45), 500, 3000); for (int i = 0; i < y.Length; i++) y[i] += (float)(n[i] * 0.3 * Hump(T(i), 0, 0.45)); W(d, "inventory_open.wav", y, 0.45); }
        { var y = Buf(0.35); for (int k = 0; k < 10; k++) { double s = k * 0.022; Add(y, s, t => N() * Math.Exp(-t * 300), 0.02); } Add(y, 0.25, t => 0.6 * Thud(t, 160), 0.1); W(d, "inventory_close.wav", y, 0.45); }

        // ---------- эмбиент ----------
        {   // жизнеобеспечение за переборкой: глухой ровный поток воздуха, без жужжания 60/120 Гц и без пульсаций
            double len = 8; var nz = LP(LP(HP(Noise(len + 1), 60), 350), 350); var y = Buf(len + 1);
            for (int i = 0; i < y.Length; i++) { double t = T(i); y[i] = (float)(nz[i] * 3.0 + 0.08 * Math.Sin(2 * Math.PI * 44.875 * t)); }
            W(d, "station_hum_loop.wav", Loop(y, R), 0.35);
        }
        { var y = Buf(1.8); for (int k = 0; k < 3; k++) { double s = k * (0.35 + rng.NextDouble() * 0.2), f = 210 + rng.NextDouble() * 80; Add(y, s, t => Metal(t, f, 7) + 0.8 * Thud(t, 70), 1.2); } W(d, "metal_knock.wav", LP(y, 1800), 0.75); }
        { var y = Buf(2.4); for (int k = 0; k < 6; k++) { double s = rng.NextDouble() * 2.1, f = 1400 + rng.NextDouble() * 900; Add(y, s, t => Math.Exp(-t * 35) * Math.Sin(2 * Math.PI * f * (1 - 0.35 * t) * t), 0.2); } W(d, "drips.wav", y, 0.55); }
        {
            double len = 9; var y = Buf(len); double ph = 0;
            for (int i = 0; i < y.Length; i++) { double t = T(i); double f = 70 + 35 * Math.Sin(Math.PI * t / len) + 12 * Math.Sin(2 * Math.PI * 0.6 * t) + 3 * Math.Sin(2 * Math.PI * 5 * t); ph += 2 * Math.PI * f / R; y[i] = (float)((Math.Sin(ph) + 0.5 * Math.Sin(2 * ph) + 0.3 * Math.Sin(3 * ph) + 0.15 * Math.Sin(5 * ph)) * Hump(t, 0, len)); }
            var n = LP(Noise(len), 250); for (int i = 0; i < y.Length; i++) y[i] += (float)(n[i] * 1.5 * Hump(T(i), 0, len));
            W(d, "leviathan_call.wav", LP(y, 900), 0.8);
        }
        { var y = Buf(2); var c = HP(Noise(2), 3000); for (int i = 0; i < y.Length; i++) { double t = T(i); double crack = rng.NextDouble() < 0.002 ? 4 : 0; y[i] = (float)(0.5 * Math.Sin(2 * Math.PI * 100 * t) + 0.3 * Math.Sin(2 * Math.PI * 200 * t) + 0.2 * Math.Sin(2 * Math.PI * 300 * t) + c[i] * (0.15 + crack)); } W(d, "lamp_buzz_loop.wav", Loop(y, R / 5), 0.4); }
    }
}
"@

[MoreSounds]::Generate((New-Item -ItemType Directory -Force $OutDir).FullName)
Get-ChildItem $OutDir -Filter *.wav | Measure-Object | Select-Object Count
