using System;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>
    /// Задержка дыхания (Ctrl / LB). Сам ничего не решает: шлёт запрос в PlayerVitals напарника
    /// (<see cref="PlayerVitalsEvents.RequestBreathHold"/>) и включает эффекты только по ответу OnBreathHoldState.
    /// Пока PlayerVitals не подписан (песочница), состояние включается локально.
    /// </summary>
    public class BreathHoldController : MonoBehaviour
    {
        [SerializeField] PlayerInputReader input;
        [SerializeField, Min(0.05f)] float blendTime = 0.6f;

        bool wanted;

        public bool IsHolding { get; private set; }
        /// <summary>Сглаженная интенсивность 0..1 для камеры (FOV), движения и шума.</summary>
        public float Blend { get; private set; }

        public event Action<bool> BreathHoldChanged;

        void Awake()
        {
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
        }

        void OnEnable()
        {
            PlayerVitalsEvents.OnBreathHoldState += OnVitalsState;
            PlayerVitalsEvents.OnPlayerDied += OnPlayerDied;
        }

        void OnDisable()
        {
            PlayerVitalsEvents.OnBreathHoldState -= OnVitalsState;
            PlayerVitalsEvents.OnPlayerDied -= OnPlayerDied;
            wanted = false;
            Apply(false);
            Blend = 0f;
        }

        void Update()
        {
            bool want = input != null && input.HoldBreathHeld;
            if (want != wanted)
            {
                wanted = want;
                PlayerVitalsEvents.RequestBreathHold(want);
                if (!want) Apply(false);                                              // отпустить можно всегда
                else if (!PlayerVitalsEvents.HasBreathHoldListener) Apply(true);      // нет PlayerVitals — решаем сами
            }
            Blend = Mathf.MoveTowards(Blend, IsHolding ? 1f : 0f, Time.deltaTime / blendTime);
        }

        // PlayerVitals ответил: разрешил (true) или прервал удержание, например кончился воздух (false).
        void OnVitalsState(bool state, float panic) => Apply(state && wanted);

        void OnPlayerDied()
        {
            wanted = false;
            Apply(false);
        }

        void Apply(bool value)
        {
            if (IsHolding == value) return;
            IsHolding = value;
            BreathHoldChanged?.Invoke(value);
        }
    }
}
