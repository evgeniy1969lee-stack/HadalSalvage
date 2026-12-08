using Hadal.Tools;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Звуки инструментов игрока. Сами инструменты про FMOD не знают: компонент слушает их события
    /// (выстрел и перезарядка гарпуна, резак, фонарь, сонар, заплатка, шашки, переключение слота). Вешается на корень PlayerRig.
    /// </summary>
    public class ToolAudio : MonoBehaviour
    {
        [SerializeField, Tooltip("Удар гарпуна звучит, только если рядом с точкой есть коллайдер (не в открытой воде).")] float impactProbeRadius = 0.3f;
        [SerializeField, Tooltip("Секунды после включения, когда щелчок переключения не играет (инструменты настраиваются при старте).")] float startupSilence = 0.5f;

        HarpoonTool harpoon;
        PlasmaCutterTool cutter;
        FlashlightTool flashlight;
        WristSonarTool sonar;
        SuitPatchTool patch;
        FlareTool flare;

        IAudioService sound;
        IAudioEmitter cutterLoop, sprayLoop;
        int flares;
        float lastPatchProgress, sprayUntil, enabledAt;

        void Awake()
        {
            harpoon = GetComponentInChildren<HarpoonTool>(true);
            cutter = GetComponentInChildren<PlasmaCutterTool>(true);
            flashlight = GetComponentInChildren<FlashlightTool>(true);
            sonar = GetComponentInChildren<WristSonarTool>(true);
            patch = GetComponentInChildren<SuitPatchTool>(true);
            flare = GetComponentInChildren<FlareTool>(true);
        }

        void OnEnable()
        {
            sound = AudioService.Current;
            enabledAt = Time.time;
            if (harpoon != null) { harpoon.Fired += OnHarpoonFired; harpoon.ReloadStarted += OnHarpoonReload; harpoon.Impacted += OnHarpoonImpact; }
            if (cutter != null) cutter.CuttingChanged += OnCutting;
            if (flashlight != null) flashlight.LightChanged += OnLight;
            if (sonar != null) sonar.Pinged += OnPing;
            if (patch != null) patch.Applied += OnPatched;
            if (flare != null) { flares = flare.Remaining; flare.CountChanged += OnFlares; }
            ToolSelector.ActiveChanged += OnToolSwitched;
        }

        // FlareTool задаёт стартовое число шашек в своём Awake, который может идти после нашего OnEnable.
        void Start()
        {
            if (flare != null) flares = flare.Remaining;
        }

        void OnDisable()
        {
            if (harpoon != null) { harpoon.Fired -= OnHarpoonFired; harpoon.ReloadStarted -= OnHarpoonReload; harpoon.Impacted -= OnHarpoonImpact; }
            if (cutter != null) cutter.CuttingChanged -= OnCutting;
            if (flashlight != null) flashlight.LightChanged -= OnLight;
            if (sonar != null) sonar.Pinged -= OnPing;
            if (patch != null) patch.Applied -= OnPatched;
            if (flare != null) flare.CountChanged -= OnFlares;
            ToolSelector.ActiveChanged -= OnToolSwitched;
            cutterLoop?.Dispose(); cutterLoop = null;
            sprayLoop?.Dispose(); sprayLoop = null;
        }

        Vector3 Here => sound.Listener != null ? sound.Listener.position : transform.position;
        void Play(string path) => sound.PlayOneShot(path, Here);

        void OnHarpoonFired() => Play(AudioEvents.HarpoonFire);
        void OnHarpoonReload() => Play(AudioEvents.HarpoonReload);

        void OnHarpoonImpact(Vector3 point)
        {
            if (Physics.CheckSphere(point, impactProbeRadius, ~0, QueryTriggerInteraction.Ignore))
                sound.PlayOneShot(AudioEvents.HarpoonImpact, point);
        }

        void OnCutting(bool on)
        {
            if (on)
            {
                cutterLoop ??= sound.CreateEmitter(AudioEvents.CutterLoop, transform);
                cutterLoop.Start();
            }
            else cutterLoop?.Stop();
        }

        void OnLight(bool on) => Play(AudioEvents.FlashlightClick);
        void OnPing() => Play(AudioEvents.SonarPing);
        void OnPatched() => Play(AudioEvents.PatchDone);

        void OnFlares(int count)
        {
            if (count < flares) Play(AudioEvents.FlareThrow);
            flares = count;
        }

        void OnToolSwitched(ToolSlot slot)
        {
            if (Time.time - enabledAt > startupSilence) Play(AudioEvents.ToolSwitch);
        }

        // Заплатка не шлёт событие «начал/бросил»: распыление звучит, пока растёт прогресс.
        void Update()
        {
            if (patch == null) return;
            float p = patch.Progress;
            if (p > lastPatchProgress + 0.0001f) sprayUntil = Time.time + 0.15f;
            lastPatchProgress = p;

            bool spraying = Time.time < sprayUntil;
            if (spraying && (sprayLoop == null || !sprayLoop.IsPlaying))
            {
                sprayLoop ??= sound.CreateEmitter(AudioEvents.PatchSpray, transform);
                sprayLoop.Start();
            }
            else if (!spraying && sprayLoop != null && sprayLoop.IsPlaying) sprayLoop.Stop();
        }
    }
}
