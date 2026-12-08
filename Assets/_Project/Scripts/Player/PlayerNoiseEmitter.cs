using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>
    /// Шум игрока для врагов Dev 1. Обычный шаг в магнитных ботинках бесшумен; тяжёлый бег раз в шаг
    /// и рывок в воде кричат в <see cref="NoiseBus"/>. Задержка дыхания приглушает шум.
    /// </summary>
    public class PlayerNoiseEmitter : MonoBehaviour
    {
        [SerializeField] UnderwaterPlayerController controller;
        [SerializeField] BreathHoldController breath;

        [Header("Радиусы, м")]
        [SerializeField, Tooltip("Обычный шаг. 0 = тихо.")] float walkRadius = 0f;
        [SerializeField] float runRadius = 8f;
        [SerializeField] float dashRadius = 6f;

        [Header("Ритм")]
        [SerializeField, Tooltip("Длина шага в метрах: шум при каждом пройденном шаге.")] float strideLength = 1.2f;
        [SerializeField, Range(0f, 1f), Tooltip("Во сколько раз радиус меньше при полной задержке дыхания.")] float holdBreathRadiusFactor = 0.5f;

        float strideProgress;

        void Awake()
        {
            if (controller == null) controller = GetComponentInParent<UnderwaterPlayerController>();
            if (breath == null) breath = GetComponentInParent<BreathHoldController>();
        }

        void OnEnable()
        {
            if (controller != null) controller.DashPerformed += OnDash;
        }

        void OnDisable()
        {
            if (controller != null) controller.DashPerformed -= OnDash;
        }

        void Update()
        {
            if (controller == null) return;
            if (controller.Mode != LocomotionMode.MagBoots || controller.PlanarSpeed < 0.3f)
            {
                strideProgress = 0f;
                return;
            }

            strideProgress += controller.PlanarSpeed * Time.deltaTime;
            if (strideProgress < strideLength) return;
            strideProgress -= strideLength;
            Emit(controller.IsSprinting ? runRadius : walkRadius);
        }

        void OnDash() => Emit(dashRadius);

        void Emit(float radius)
        {
            float hold = breath != null ? breath.Blend : 0f;
            radius *= Mathf.Lerp(1f, holdBreathRadiusFactor, hold);
            if (radius <= 0.01f) return;
            NoiseBus.Emit(transform.position, radius, NoiseType.Footstep);
        }
    }
}
