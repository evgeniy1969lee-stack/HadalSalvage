using System.Collections.Generic;
using Hadal.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hadal.Visuals
{
    /// <summary>
    /// Применение графических настроек игрока: «Качество тумана» (объёмные лучи <see cref="LightShaft"/>, плотность
    /// частиц атмосферы — морской снег, пузыри, пар — и глобальный _HadalFogQuality для шейдеров) и «Качество теней»
    /// (дальность, каскады и разрешение карт теней активного URP-ассета). URP-ассет — это файл проекта: исходные
    /// значения запоминаются и возвращаются при выходе (в редакторе — при выходе из Play Mode), чтобы ассет не менялся.
    /// </summary>
    public static class GraphicsQuality
    {
        public static readonly string[] FogLevels = { "Низкое", "Среднее", "Высокое" };
        public static readonly string[] ShadowLevels = { "Выкл.", "Низкое", "Среднее", "Высокое" };

        static readonly int FogQualityId = Shader.PropertyToID("_HadalFogQuality");
        static readonly float[] ShaftScale = { 0f, 1f, 1f };
        static readonly float[] ParticleScale = { 0.35f, 0.65f, 1f };
        static readonly float[] ShadowDistance = { 0f, 18f, 35f, 60f };
        static readonly int[] Cascades = { 1, 1, 2, 4 };
        static readonly int[] MainRes = { 512, 1024, 2048, 4096 };
        static readonly int[] AdditionalRes = { 512, 1024, 2048, 4096 };

        static readonly Dictionary<ParticleSystem, float> baseRates = new Dictionary<ParticleSystem, float>();
        static readonly List<ParticleSystem> dead = new List<ParticleSystem>();
        static UniversalRenderPipelineAsset savedAsset;
        static float savedDistance;
        static int savedCascades, savedMainRes, savedAddRes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            baseRates.Clear();
            savedAsset = null;
            LightShaft.QualityScale = 1f;
        }

        public static void ApplyFog(int level)
        {
            level = Mathf.Clamp(level, 0, FogLevels.Length - 1);
            LightShaft.QualityScale = ShaftScale[level];
            Shader.SetGlobalFloat(FogQualityId, level / (float)(FogLevels.Length - 1));

            dead.Clear();
            foreach (KeyValuePair<ParticleSystem, float> kv in baseRates) if (kv.Key == null) dead.Add(kv.Key);
            foreach (ParticleSystem ps in dead) baseRates.Remove(ps);

            foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // Только постоянная атмосфера уровня: искры и пузыри инструментов игрока не трогаем.
                if (!ps.main.loop || ps.GetComponentInParent<PlayerInputReader>(true) != null) continue;
                ParticleSystem.EmissionModule em = ps.emission;
                if (!baseRates.TryGetValue(ps, out float baseRate)) baseRates[ps] = baseRate = em.rateOverTimeMultiplier;
                em.rateOverTimeMultiplier = baseRate * ParticleScale[level];
            }
        }

        public static void ApplyShadows(int level)
        {
            level = Mathf.Clamp(level, 0, ShadowLevels.Length - 1);
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return;
            if (savedAsset != asset)
            {
                Restore();
                savedAsset = asset;
                savedDistance = asset.shadowDistance;
                savedCascades = asset.shadowCascadeCount;
                savedMainRes = asset.mainLightShadowmapResolution;
                savedAddRes = asset.additionalLightsShadowmapResolution;
                Application.quitting -= Restore;
                Application.quitting += Restore;
            }
            // Дальность 0 выключает тени солнца/прожекторов полностью, а не просто обрезает их.
            asset.shadowDistance = ShadowDistance[level];
            asset.shadowCascadeCount = Cascades[level];
            asset.mainLightShadowmapResolution = MainRes[level];
            asset.additionalLightsShadowmapResolution = AdditionalRes[level];
        }

        /// <summary>Возвращает URP-ассету значения, с которыми он был до применения настроек.</summary>
        public static void Restore()
        {
            if (savedAsset == null) return;
            savedAsset.shadowDistance = savedDistance;
            savedAsset.shadowCascadeCount = savedCascades;
            savedAsset.mainLightShadowmapResolution = savedMainRes;
            savedAsset.additionalLightsShadowmapResolution = savedAddRes;
            savedAsset = null;
        }
    }
}
