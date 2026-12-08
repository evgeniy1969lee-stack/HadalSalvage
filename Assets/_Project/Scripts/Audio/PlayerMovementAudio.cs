using Hadal.Player;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Звуки движения: шаги магнитных ботинок (раз в шаг, громче на бегу), шелест воды при плавании (параметр Speed),
    /// рывок, щелчок ботинок при смене режима. Вешается на корень PlayerRig рядом с UnderwaterPlayerController.
    /// </summary>
    public class PlayerMovementAudio : MonoBehaviour
    {
        [SerializeField] UnderwaterPlayerController controller;
        [SerializeField, Tooltip("Длина шага, м: один звук шага на каждый пройденный шаг.")] float strideLength = 1.1f;
        [SerializeField, Tooltip("Ниже этой скорости шагов нет, м/с.")] float minStepSpeed = 0.3f;
        [SerializeField, Tooltip("Скорость в воде, при которой шелест на максимуме, м/с.")] float fullSwimSpeed = 4f;
        [SerializeField, Min(0.01f)] float swimSmoothTime = 0.25f;
        [SerializeField, Tooltip("Секунды после включения без звука смены режима (настройка при старте).")] float startupSilence = 0.5f;

        IAudioService sound;
        IAudioEmitter swim;
        Rigidbody body;
        float stride, swimLevel, swimVelocity, sentSwim = -1f, enabledAt;

        void Awake()
        {
            if (controller == null) controller = GetComponentInChildren<UnderwaterPlayerController>(true);
            if (controller != null) body = controller.GetComponent<Rigidbody>();
        }

        void OnEnable()
        {
            sound = AudioService.Current;
            enabledAt = Time.time;
            if (controller != null) { controller.ModeChanged += OnModeChanged; controller.DashPerformed += OnDash; }
            swim = sound.CreateEmitter(AudioEvents.SwimMove, transform);
            sentSwim = -1f;
            swim.SetParameter(AudioParams.Speed, 0f);
            swim.Start();
        }

        void OnDisable()
        {
            if (controller != null) { controller.ModeChanged -= OnModeChanged; controller.DashPerformed -= OnDash; }
            swim?.Dispose();
            swim = null;
        }

        void Update()
        {
            if (controller == null) return;
            TickFootsteps();
            TickSwim();
        }

        void TickFootsteps()
        {
            float speed = controller.PlanarSpeed;
            if (controller.Mode != LocomotionMode.MagBoots || speed < minStepSpeed)
            {
                stride = strideLength * 0.6f;   // первый шаг после остановки — почти сразу
                return;
            }
            stride += speed * Time.deltaTime;
            if (stride < strideLength) return;
            stride -= strideLength;
            float intensity = controller.IsSprinting ? 1f : Mathf.Clamp01(speed / Mathf.Max(0.1f, controller.RunSpeed));
            sound.PlayOneShot(AudioEvents.Footstep, controller.transform.position, AudioParams.Intensity, intensity);
        }

        void TickSwim()
        {
            float target = 0f;
            if (controller.Mode == LocomotionMode.Swim && body != null)
                target = Mathf.Clamp01(body.linearVelocity.magnitude / Mathf.Max(0.1f, fullSwimSpeed));
            swimLevel = Mathf.SmoothDamp(swimLevel, target, ref swimVelocity, swimSmoothTime);
            if (Mathf.Abs(swimLevel - sentSwim) < 0.005f && swimLevel > 0f) return;
            sentSwim = swimLevel;
            swim.SetParameter(AudioParams.Speed, swimLevel);
        }

        void OnModeChanged(LocomotionMode mode)
        {
            if (Time.time - enabledAt < startupSilence) return;
            sound.PlayOneShot(mode == LocomotionMode.MagBoots ? AudioEvents.BootsOn : AudioEvents.BootsOff, controller.transform.position);
        }

        void OnDash() => sound.PlayOneShot(AudioEvents.SwimDash, controller.transform.position);
    }
}
