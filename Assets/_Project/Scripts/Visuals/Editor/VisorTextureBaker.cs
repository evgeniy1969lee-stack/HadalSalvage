#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Tools/Hadal/Bake Visor Textures: процедурно печёт текстуры стекла визора в Art/Textures/Visor (линейные, без мипов):
    ///  T_VisorDrops.png  512×512 тайл мороси: RG = вектор от центра капли / RMAX (линза), B = купол капли, A = зерно 1..255;
    ///  T_VisorCracks.png 2048×1024 трещины: R/G/B = 1-й/2-й/3-й удар (1 в ядре → 0 в ореоле), A = путь от точки удара 0..1.
    /// PNG можно заменить нарисованными вручную (Aseprite), сохранив раскладку каналов: шейдер читает только её.
    /// </summary>
    public static class VisorTextureBaker
    {
        public const string Dir = "Assets/_Project/Art/Textures/Visor";
        public const string DropsPath = Dir + "/T_VisorDrops.png";
        public const string CracksPath = Dir + "/T_VisorCracks.png";

        const int DropsSize = 512, DropCount = 1500;
        const float DropRMax = 10f;                       // = 0.0075 высоты кадра в VisorGlass.hlsl (тайл 1/2.6 кадра)
        const int CrackW = 2048, CrackH = 1024;
        const float Halo = 4.5f;                          // ореол трещины в ширинах линии

        struct Seg { public Vector2 a, b; public float s0, s1, w; }

        [MenuItem("Tools/Hadal/Bake Visor Textures")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(Dir);
            BakeDrops();
            BakeCracks();
            Configure(DropsPath, TextureWrapMode.Repeat);
            Configure(CracksPath, TextureWrapMode.Clamp);
            Debug.Log("[Hadal] Текстуры визора запечены: " + Dir);
        }

        public static void EnsureBaked()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(DropsPath) == null || AssetDatabase.LoadAssetAtPath<Texture2D>(CracksPath) == null)
                BakeAll();
        }

        // ------------------------------------------------------------------ морось
        static void BakeDrops()
        {
            const int n = DropsSize;
            var px = new Color32[n * n];
            var dome = new float[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 0, 0);
            var rng = new System.Random(7341);

            for (int k = 0; k < DropCount; k++)
            {
                float cx = Rnd(rng) * n, cy = Rnd(rng) * n;
                float r = Mathf.Lerp(1.6f, DropRMax, Mathf.Pow(Rnd(rng), 2.4f));   // в основном мелкие
                byte seed = (byte)rng.Next(1, 256);
                int r0 = Mathf.CeilToInt(r) + 1;
                for (int dy = -r0; dy <= r0; dy++)
                for (int dx = -r0; dx <= r0; dx++)
                {
                    int ix = Mathf.FloorToInt(cx) + dx, iy = Mathf.FloorToInt(cy) + dy;
                    float ox = ix + 0.5f - cx, oy = iy + 0.5f - cy;
                    float d2 = (ox * ox + oy * oy) / (r * r);
                    if (d2 >= 1f) continue;
                    float h = Mathf.Sqrt(1f - d2);
                    int i = Wrap(iy, n) * n + Wrap(ix, n);                         // бесшовный тайл
                    if (h <= dome[i]) continue;
                    dome[i] = h;
                    px[i] = new Color32(ToByteSigned(ox / DropRMax), ToByteSigned(oy / DropRMax), ToByte(h), seed);
                }
            }
            Save(DropsPath, n, n, px);
        }

        // ------------------------------------------------------------------ трещины
        static void BakeCracks()
        {
            var lines = new[] { new float[CrackW * CrackH], new float[CrackW * CrackH], new float[CrackW * CrackH] };
            var path = new float[CrackW * CrackH];
            var best = new float[CrackW * CrackH];
            var rng = new System.Random(90210);

            // Точки удара в долях текстуры (кадр 16:9 видит x ≈ 0.06..0.94). Третий удар — почти в центр, самый длинный.
            Vector2[] impacts = { new Vector2(0.71f, 0.64f), new Vector2(0.27f, 0.35f), new Vector2(0.49f, 0.52f) };
            int[] rays = { 8, 9, 12 };
            float[] reach = { 380f, 460f, 760f };
            for (int k = 0; k < 3; k++)
                BakeImpact(Vector2.Scale(impacts[k], new Vector2(CrackW, CrackH)), rays[k], reach[k], k == 2, rng, lines[k], path, best);

            var px = new Color32[CrackW * CrackH];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(ToByte(lines[0][i]), ToByte(lines[1][i]), ToByte(lines[2][i]), ToByte(path[i]));
            Save(CracksPath, CrackW, CrackH, px);
        }

        static void BakeImpact(Vector2 c, int rayCount, float reach, bool heavy, System.Random rng, float[] dst, float[] path, float[] best)
        {
            var segs = new List<Seg>();
            var rays = new List<List<Vector2>>();
            float baseAngle = Rnd(rng) * Mathf.PI * 2f;
            for (int i = 0; i < rayCount; i++)
            {
                float a = baseAngle + (i + (Rnd(rng) - 0.5f) * 0.5f) * Mathf.PI * 2f / rayCount;
                rays.Add(Walk(c, a, reach * Mathf.Lerp(0.45f, 1f, Rnd(rng)), 0f, heavy ? 1.5f : 1.3f, 0, rng, segs));
            }

            // Кольца паутины: ломаные хорды между соседними лучами, часть пролётов пропущена.
            float[] rings = heavy ? new[] { 50f, 120f, 230f, 360f } : new[] { 42f, 105f, 190f };
            foreach (float ringR in rings)
                for (int i = 0; i < rayCount; i++)
                {
                    if (Rnd(rng) > 0.72f) continue;
                    if (!PointAt(rays[i], c, ringR * Mathf.Lerp(0.85f, 1.15f, Rnd(rng)), out Vector2 p0)) continue;
                    if (!PointAt(rays[(i + 1) % rayCount], c, ringR * Mathf.Lerp(0.85f, 1.15f, Rnd(rng)), out Vector2 p1)) continue;
                    Vector2 mid = (p0 + p1) * 0.5f + Perp(p0, p1) * (Rnd(rng) - 0.5f) * 0.25f;   // хорда с изломом
                    float s = ringR * 1.05f;
                    segs.Add(new Seg { a = p0, b = mid, s0 = s, s1 = s, w = 0.8f });
                    segs.Add(new Seg { a = mid, b = p1, s0 = s, s1 = s, w = 0.8f });
                }

            // Крошка стекла в точке удара.
            for (int i = 0; i < (heavy ? 22 : 14); i++)
            {
                float a = Rnd(rng) * Mathf.PI * 2f;
                Vector2 start = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rnd(rng) * 8f;
                Walk(start, Rnd(rng) * Mathf.PI * 2f, Mathf.Lerp(8f, 34f, Rnd(rng)), 0f, 0.9f, 2, rng, segs);
            }

            float maxS = 1f;
            foreach (Seg sg in segs) maxS = Mathf.Max(maxS, sg.s1);
            foreach (Seg sg in segs) Raster(sg, maxS, dst, path, best);
        }

        static Vector2 Perp(Vector2 p0, Vector2 p1) => new Vector2(-(p1.y - p0.y), p1.x - p0.x);

        // Трещина стекла: почти прямые отрезки с редкими резкими изломами и тягой наружу; изредка ветвится (до 2 уровней).
        static List<Vector2> Walk(Vector2 start, float angle, float length, float s0, float width, int depth, System.Random rng, List<Seg> segs)
        {
            var pts = new List<Vector2> { start };
            Vector2 p = start;
            float s = s0, a = angle;
            while (s - s0 < length)
            {
                float step = Mathf.Lerp(6f, 16f, Rnd(rng));
                float turn = (Rnd(rng) - 0.5f) * 0.12f;                              // мелкая дрожь
                if (Rnd(rng) < 0.14f) turn += (Rnd(rng) < 0.5f ? -1f : 1f) * Mathf.Lerp(0.2f, 0.55f, Rnd(rng));   // излом
                a = Mathf.LerpAngle((a + turn) * Mathf.Rad2Deg, angle * Mathf.Rad2Deg, 0.12f) * Mathf.Deg2Rad;
                Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * step;
                float w = width * Mathf.Lerp(1f, 0.45f, (s - s0) / length);     // к кончику тоньше
                segs.Add(new Seg { a = p, b = q, s0 = s, s1 = s + step, w = w });
                p = q; s += step;
                pts.Add(p);
                if (depth < 2 && Rnd(rng) < 0.045f)
                {
                    float side = Rnd(rng) < 0.5f ? -1f : 1f;
                    Walk(p, a + side * Mathf.Lerp(0.35f, 0.9f, Rnd(rng)), length * Mathf.Lerp(0.15f, 0.4f, Rnd(rng)), s, w * 0.8f, depth + 1, rng, segs);
                }
            }
            return pts;
        }

        static bool PointAt(List<Vector2> ray, Vector2 c, float radius, out Vector2 point)
        {
            foreach (Vector2 p in ray)
                if ((p - c).sqrMagnitude >= radius * radius) { point = p; return true; }
            point = default;
            return false;
        }

        static void Raster(Seg sg, float maxS, float[] dst, float[] path, float[] best)
        {
            float ext = Halo * sg.w + 1f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(sg.a.x, sg.b.x) - ext)), x1 = Mathf.Min(CrackW - 1, Mathf.CeilToInt(Mathf.Max(sg.a.x, sg.b.x) + ext));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(sg.a.y, sg.b.y) - ext)), y1 = Mathf.Min(CrackH - 1, Mathf.CeilToInt(Mathf.Max(sg.a.y, sg.b.y) + ext));
            Vector2 ab = sg.b - sg.a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - sg.a, ab) / len2);
                float v = 1f - (p - (sg.a + ab * t)).magnitude / sg.w / Halo;
                if (v <= 0f) continue;
                v *= v;
                int i = y * CrackW + x;
                if (v > dst[i]) dst[i] = v;
                if (v > best[i]) { best[i] = v; path[i] = Mathf.Lerp(sg.s0, sg.s1, t) / maxS; }
            }
        }

        // ------------------------------------------------------------------ утилиты
        static float Rnd(System.Random rng) => (float)rng.NextDouble();
        static int Wrap(int v, int n) => ((v % n) + n) % n;
        static byte ToByte(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
        static byte ToByteSigned(float v) => (byte)Mathf.RoundToInt(128f + Mathf.Clamp(v, -1f, 1f) * 127f);

        static void Save(string assetPath, int w, int h, Color32[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void Configure(string assetPath, TextureWrapMode wrap)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false;                                   // данные, а не цвет
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.mipmapEnabled = false;                                 // стекло ~1:1 к экрану, шейдер читает LOD 0
            imp.wrapMode = wrap;
            imp.filterMode = FilterMode.Bilinear;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;   // BC7 на ПК и Steam Deck
            imp.SaveAndReimport();
        }
    }
}
#endif
