using System;
using Hadal.Player;
using UnityEngine;

namespace Hadal.Visuals
{
    /// <summary>
    /// «Скрип корпуса»: раз в 25–55 секунд станция под давлением глубины вздрагивает. Свет с <see cref="LightFlicker"/> проваливается,
    /// камера получает лёгкий толчок. Событие <see cref="OnStrain"/> предназначено и для звука (Задача 7): стон металла.
    /// </summary>
    public class StructuralStrain : MonoBehaviour
    {
        [SerializeField, Tooltip("Пауза между толчками, секунды (случайно в диапазоне).")] Vector2 interval = new Vector2(25f, 55f);
        [SerializeField, Tooltip("Сила толчка камеры, градусы.")] float kick = 0.5f;
        [SerializeField, Tooltip("Первый толчок не раньше, чем через столько секунд.")] float firstDelay = 12f;

        /// <summary>Длительность провала света в секундах.</summary>
        public static event Action<float> OnStrain;

        PlayerCameraRig rig;
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => OnStrain = null;

        void Start() => next = Time.time + firstDelay;

        void Update()
        {
            if (Time.time < next) return;
            Fire();
        }

        [ContextMenu("Fire")]
        public void Fire()
        {
            float duration = UnityEngine.Random.Range(0.5f, 1.2f);
            OnStrain?.Invoke(duration);
            if (rig == null) rig = FindFirstObjectByType<PlayerCameraRig>();
            if (rig != null) rig.AddKick(UnityEngine.Random.Range(0.4f, 1f) * kick, UnityEngine.Random.Range(-0.3f, 0.3f) * kick);
            next = Time.time + UnityEngine.Random.Range(interval.x, interval.y);
        }
    }
}
