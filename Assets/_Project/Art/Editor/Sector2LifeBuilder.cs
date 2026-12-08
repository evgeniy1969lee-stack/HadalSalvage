using Hadal.EditorTools.Dev2;
using Hadal.Visuals;
using UnityEngine;

namespace Hadal.Art.Editor
{
    /// <summary>
    /// «Жизнь» тестовой карты: морской снег, пузыри, паровые выбросы, биолюминесцентные огни за окнами и мерцание ламп.
    /// Только частицы URP и компоненты LightFlicker / StructuralStrain, ничего тяжёлого: без теней и без физики.
    /// </summary>
    internal static class Sector2LifeBuilder
    {
        static Material snow, bubble, steam, biolum;

        public static void PrepareMaterials()
        {
            Texture2D dot = Task3ToolsBuilder.GetSoftDot();
            snow = Task3ToolsBuilder.Particle("M_Sector2_Snow", dot, new Color(0.75f, 0.95f, 1f, 0.55f), true);
            bubble = Task3ToolsBuilder.Particle("M_Sector2_Bubble", dot, new Color(0.7f, 0.9f, 1f, 0.4f), false);
            steam = Task3ToolsBuilder.Particle("M_Sector2_Steam", dot, new Color(0.7f, 0.85f, 0.95f, 0.5f), false);
            biolum = Task3ToolsBuilder.Particle("M_Sector2_Biolum", dot, Color.white, true);
        }

        // Мелкая взвесь в воздухе помещения: еле плывёт, ловит свет и фонарь.
        public static void MarineSnow(Transform parent, Vector3 center, Vector3 size, float rate)
        {
            var ps = Make(parent, "MarineSnow", center, snow, Quaternion.identity);
            var main = ps.main;
            main.duration = 10f; main.loop = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.032f);
            main.startColor = new Color(0.8f, 0.97f, 1f, 0.6f);
            main.maxParticles = 160; main.gravityModifier = -0.002f;
            Emission(ps, rate);
            Box(ps, size);
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.25f; noise.scrollSpeed = 0.1f;
            Fade(ps, 0.2f);
            ps.Play();
        }

        // Столбик пузырей со дна: поднимается и мелеет.
        public static void Bubbles(Transform parent, Vector3 pos, float rate)
        {
            var ps = Make(parent, "Bubbles", pos, bubble, Quaternion.Euler(-90f, 0f, 0f));
            var main = ps.main;
            main.duration = 8f; main.loop = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.maxParticles = 80;
            Emission(ps, rate);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.15f;
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f;
            Fade(ps, 0.15f);
            ps.Play();
        }

        // Прорыв пара: короткий выброс раз в несколько секунд, облако растёт и тает.
        public static void Steam(Transform parent, Vector3 pos, float period)
        {
            var ps = Make(parent, "SteamVent", pos, steam, Quaternion.Euler(-90f, 0f, 0f));
            var main = ps.main;
            main.duration = period; main.loop = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startColor = new Color(0.75f, 0.9f, 1f, 0.14f);
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 9f; shape.radius = 0.05f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.6f));
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.5f;
            Fade(ps, 0.3f);
            ps.Play();
        }

        // Огни глубины за окном: большие мягкие пятна цвета морской биолюминесценции плывут, разгораются и гаснут.
        public static void Biolum(Transform parent, Vector3 center)
        {
            var ps = Make(parent, "BioluminescentDrift", center, biolum, Quaternion.identity);
            var main = ps.main;
            main.duration = 20f; main.loop = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.15f, 0.85f, 1f, 0.5f), new Color(0.35f, 1f, 0.6f, 0.4f));
            main.maxParticles = 24;
            Emission(ps, 0.9f);
            Box(ps, new Vector3(9f, 5f, 8f));
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.15f; noise.scrollSpeed = 0.2f;
            Fade(ps, 0.35f);
            ps.Play();
        }

        // Перебои питания на всех лампах-источниках модуля; «умирающие» мигают заметно чаще.
        public static void Flicker(Light light, bool dying)
        {
            var f = light.gameObject.AddComponent<LightFlicker>();
            if (dying) f.Configure(0.5f, 0.35f);
            else f.Configure(0.22f, 0.025f);
        }

        // ------------------------------------------------------------------ помощники
        static ParticleSystem Make(Transform parent, string name, Vector3 localPos, Material mat, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, rot);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static void Emission(ParticleSystem ps, float rate)
        {
            var em = ps.emission;
            em.enabled = true; em.rateOverTime = rate;
        }

        static void Box(ParticleSystem ps, Vector3 size)
        {
            var shape = ps.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = size;
        }

        // Плавно появляется и тает: без резких вспышек на границах жизни частицы.
        static void Fade(ParticleSystem ps, float edge)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, edge), new GradientAlphaKey(1f, 1f - edge), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
    }
}
