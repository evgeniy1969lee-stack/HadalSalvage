using HadalSalvage.Core;
using Hadal.Player;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Звук самого игрока. Слушает <see cref="PlayerVitalsEvents"/> и ведёт два ГЛОБАЛЬНЫХ FMOD-параметра:
    /// <c>OxygenRatio</c> (1 — баллон полон, 0 — пуст: дыхание в регуляторе глубже и чаще) и
    /// <c>HoldBreath</c> (0..1: внешний эмбиент уходит под Low-Pass, нарастает стук сердца).
    /// Параметры глобальные, чтобы ими могли управляться и шина эмбиента (Low-Pass), и события Breath / Heartbeat.
    /// </summary>
    public class PlayerAudioController : MonoBehaviour
    {
        [SerializeField, Tooltip("Слушатель (камера). Пусто — Camera.main, затем сам объект.")] Transform listener;
        [SerializeField] string breathEvent = AudioEvents.PlayerBreath;
        [SerializeField] string heartbeatEvent = AudioEvents.PlayerHeartbeat;
        [SerializeField, Min(0.01f), Tooltip("Сглаживание OxygenRatio, секунды (убирает скачки при ударах по баллону).")] float oxygenSmoothTime = 0.35f;
        [SerializeField, Min(0.1f), Tooltip("За сколько секунд HoldBreath растёт 0→1: так сердце «набирает» силу.")] float holdRiseTime = 2.5f;
        [SerializeField, Min(0.1f), Tooltip("За сколько секунд HoldBreath спадает 1→0 после выдоха.")] float holdFallTime = 1.2f;

        [SerializeField] string leakEvent = AudioEvents.SuitLeak;

        IAudioService sound;
        IAudioEmitter breath;
        IAudioEmitter heartbeat;
        IAudioEmitter leakLoop;
        BreathHoldController breathHold;

        float oxygenTarget = 1f, oxygen = 1f, oxygenVelocity;
        float hold, leak, leakTarget;
        bool holding, dead;
        float sentOxygen = -1f, sentHold = -1f, sentLeak = -1f;

        // Без PlayerVitals (песочница) задержка дыхания решается локально и приходит только событием BreathHoldController.
        void Awake() => breathHold = GetComponentInChildren<BreathHoldController>(true);

        /// <summary>Текущие (сглаженные) значения, уходящие в FMOD.</summary>
        public float OxygenRatio => oxygen;
        public float HoldBreath => hold;

        void OnEnable()
        {
            sound = AudioService.Current;
            PlayerVitalsEvents.OnOxygenChanged += OnOxygen;
            PlayerVitalsEvents.OnBreathHoldState += OnVitalsHoldState;
            PlayerVitalsEvents.OnPlayerDied += OnDied;
            PlayerVitalsEvents.OnSuitLeakChanged += OnLeak;
            if (breathHold != null) breathHold.BreathHoldChanged += OnHoldState;

            breath = sound.CreateEmitter(breathEvent, transform);
            heartbeat = sound.CreateEmitter(heartbeatEvent, transform);
            leakLoop = sound.CreateEmitter(leakEvent, transform);
            breath.Start();
        }

        void Start() => sound.SetListener(listener != null ? listener : (Camera.main != null ? Camera.main.transform : transform));

        void OnDisable()
        {
            PlayerVitalsEvents.OnOxygenChanged -= OnOxygen;
            PlayerVitalsEvents.OnBreathHoldState -= OnVitalsHoldState;
            PlayerVitalsEvents.OnPlayerDied -= OnDied;
            PlayerVitalsEvents.OnSuitLeakChanged -= OnLeak;
            if (breathHold != null) breathHold.BreathHoldChanged -= OnHoldState;

            breath?.Dispose();
            heartbeat?.Dispose();
            leakLoop?.Dispose();
            breath = heartbeat = leakLoop = null;
            leak = leakTarget = 0f;
            sentLeak = -1f;
            // Глобальные параметры живут дольше компонента: не оставляем эмбиент приглушённым.
            oxygen = oxygenTarget = 1f;
            hold = 0f;
            holding = false;
            sentOxygen = sentHold = -1f;
            Push();
        }

        void OnOxygen(float value)
        {
            oxygenTarget = Mathf.Clamp01(value);
            if (dead && value > 0.01f)   // игрок возродился
            {
                dead = false;
                breath?.Start();
            }
        }

        void OnHoldState(bool state) => holding = state;
        void OnVitalsHoldState(bool state, float panic) => holding = state;
        void OnLeak(bool hasLeak) => leakTarget = hasLeak ? 1f : 0f;

        void OnDied()
        {
            dead = true;
            holding = false;
            breath?.Stop();
            heartbeat?.Stop();
            leakLoop?.Stop();
        }

        // Шипение течи: плавно за ~0.5 с, петля запускается только пока есть течь.
        void TickLeak()
        {
            leak = Mathf.MoveTowards(leak, dead ? 0f : leakTarget, 2f * Time.deltaTime);
            if (leak > 0.01f && !leakLoop.IsPlaying) leakLoop.Start();
            else if (leak <= 0.005f && leakLoop.IsPlaying) leakLoop.Stop();
            if (!Changed(leak, sentLeak)) return;
            sentLeak = leak;
            leakLoop.SetParameter(AudioParams.Leak, leak);
        }

        void Update()
        {
            oxygen = Mathf.SmoothDamp(oxygen, oxygenTarget, ref oxygenVelocity, oxygenSmoothTime);

            float holdTarget = holding && !dead ? 1f : 0f;
            float rate = holdTarget > hold ? 1f / holdRiseTime : 1f / holdFallTime;
            hold = Mathf.MoveTowards(hold, holdTarget, rate * Time.deltaTime);

            if (!dead)
            {
                if (hold > 0.01f && !heartbeat.IsPlaying) heartbeat.Start();
                else if (hold <= 0.005f && heartbeat.IsPlaying) heartbeat.Stop();
            }
            TickLeak();
            Push();
        }

        void Push()
        {
            if (Changed(oxygen, sentOxygen))
            {
                sentOxygen = oxygen;
                sound.SetGlobalParameter(AudioParams.OxygenRatio, oxygen);
            }
            if (Changed(hold, sentHold))
            {
                sentHold = hold;
                sound.SetGlobalParameter(AudioParams.HoldBreath, hold);
            }
        }

        // Шлём в FMOD только заметные сдвиги, но крайние значения 0 и 1 доводим точно.
        static bool Changed(float value, float sent) =>
            value != sent && (Mathf.Abs(value - sent) >= 0.002f || value == 0f || value == 1f);
    }
}
