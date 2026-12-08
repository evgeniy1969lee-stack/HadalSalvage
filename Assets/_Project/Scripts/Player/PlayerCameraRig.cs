using HadalSalvage.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>
    /// Камера от первого лица на Cinemachine 3. Вешается на CinemachineCamera.
    /// Взгляд (yaw/pitch) задаёт повороты viewPivot; CinemachineCamera жёстко следует за cameraTarget.
    /// Против укачивания: нет покачивания от шагов и смещений вбок, наклон при стрейфе малый и сглаженный,
    /// всё масштабируется общим comfortScale (0 = выключить, 1 = полностью).
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class PlayerCameraRig : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] PlayerInputReader input;
        [SerializeField] UnderwaterPlayerController controller;
        [SerializeField] BreathHoldController breath;
        [SerializeField, Tooltip("Вращается взглядом (yaw/pitch). Ребёнок Body.")] Transform viewPivot;
        [SerializeField, Tooltip("Ребёнок viewPivot: сюда добавляется дыхательное покачивание.")] Transform cameraTarget;

        [Header("Взгляд")]
        [SerializeField] float mouseSensitivity = 0.09f;
        [SerializeField] float stickSensitivity = 120f;
        [SerializeField] bool invertY;
        [SerializeField] float pitchLimit = 85f;

        [Header("Линза")]
        [SerializeField] float baseFov = 75f;
        [SerializeField, Tooltip("На сколько градусов сужается FOV при полной задержке дыхания.")] float holdBreathFovNarrow = 6f;

        [Header("Комфорт")]
        [SerializeField, Range(0f, 1f)] float comfortScale = 1f;
        [SerializeField] float strafeTiltDegrees = 2.5f;
        [SerializeField] float tiltSmoothTime = 0.25f;

        [Header("Дыхание")]
        [SerializeField] float breathBobHeight = 0.008f;
        [SerializeField] float breathBobPitch = 0.25f;
        [SerializeField] float calmBreathPeriod = 4.5f;
        [SerializeField] float panicBreathPeriod = 2.6f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля покачивания, остающаяся при задержке дыхания.")] float holdBreathBobRemain = 0.2f;

        CinemachineCamera cam;
        float yaw, pitch;
        float tilt, tiltVelocity;
        float breathPhase;
        float oxygen01 = 1f;
        bool lookLocked;
        float recoilPitch, recoilPitchVel, recoilYaw, recoilYawVel, fovPunch, fovPunchVel;

        public float BaseFov { get => baseFov; set => baseFov = Mathf.Clamp(value, 40f, 120f); }
        public float MouseSensitivity { get => mouseSensitivity; set => mouseSensitivity = Mathf.Max(0f, value); }
        public bool InvertY { get => invertY; set => invertY = value; }
        /// <summary>Множитель чувствительности из настроек игрока (мышь и стик); базовые значения остаются в инспекторе.</summary>
        public float LookSensitivityScale { get; set; } = 1f;
        public float ComfortScale { get => comfortScale; set => comfortScale = Mathf.Clamp01(value); }
        public float Yaw => yaw;
        public float Pitch => pitch;

        void Awake()
        {
            cam = GetComponent<CinemachineCamera>();
            if (cameraTarget != null && cam.Follow == null) cam.Follow = cameraTarget;
            if (viewPivot != null)
            {
                yaw = viewPivot.eulerAngles.y;
                pitch = 0f;
            }
        }

        void OnEnable() => PlayerVitalsEvents.OnOxygenChanged += OnOxygenChanged;
        void OnDisable() => PlayerVitalsEvents.OnOxygenChanged -= OnOxygenChanged;

        void OnOxygenChanged(float value) => oxygen01 = Mathf.Clamp01(value);

        /// <summary>Блокирует поворот взгляда (шкафчик, терминал).</summary>
        public void SetLookLocked(bool value) => lookLocked = value;

        public void SetLook(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -pitchLimit, pitchLimit);
            ApplyLook();
        }

        void Update()
        {
            if (input == null || viewPivot == null) return;
            float dt = Time.deltaTime;

            if (!lookLocked)
            {
                Vector2 look = (input.MouseDelta * mouseSensitivity + input.StickLook * (stickSensitivity * dt)) * LookSensitivityScale;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch + (invertY ? look.y : -look.y), -pitchLimit, pitchLimit);
            }
            DecayRecoil(dt);
            ApplyLook();
            UpdateBreathing(dt);
            UpdateLens(dt);
        }

        /// <summary>Резкий толчок камеры (отдача). Пружина сама вернёт взгляд. pitchKick &gt; 0 — вверх.</summary>
        public void AddKick(float pitchKick, float yawKick = 0f, float fovKick = 0f)
        {
            recoilPitch -= pitchKick * comfortScale;
            recoilYaw += yawKick * comfortScale;
            fovPunch += fovKick * comfortScale;
        }

        // Отдача — отдельное смещение поверх взгляда: игрок не теряет прицел после выстрела.
        void ApplyLook() => viewPivot.rotation = Quaternion.Euler(pitch + recoilPitch, yaw + recoilYaw, 0f);

        void DecayRecoil(float dt)
        {
            recoilPitch = Mathf.SmoothDamp(recoilPitch, 0f, ref recoilPitchVel, 0.18f, Mathf.Infinity, dt);
            recoilYaw = Mathf.SmoothDamp(recoilYaw, 0f, ref recoilYawVel, 0.18f, Mathf.Infinity, dt);
            fovPunch = Mathf.SmoothDamp(fovPunch, 0f, ref fovPunchVel, 0.2f, Mathf.Infinity, dt);
        }

        // Покачивание только от дыхания: медленное, малое. При панике (мало кислорода) дышим чаще.
        void UpdateBreathing(float dt)
        {
            if (cameraTarget == null) return;
            float period = Mathf.Lerp(panicBreathPeriod, calmBreathPeriod, oxygen01);
            breathPhase = Mathf.Repeat(breathPhase + dt / period, 1f);
            float hold = breath != null ? breath.Blend : 0f;
            float amount = comfortScale * Mathf.Lerp(1f, holdBreathBobRemain, hold);
            float wave = Mathf.Sin(breathPhase * Mathf.PI * 2f);
            cameraTarget.localPosition = new Vector3(0f, wave * breathBobHeight * amount, 0f);
            cameraTarget.localRotation = Quaternion.Euler(wave * breathBobPitch * amount, 0f, 0f);
        }

        // Наклон (Dutch) при стрейфе и сужение FOV при задержке дыхания.
        void UpdateLens(float dt)
        {
            float strafe = 0f;
            if (controller != null)
            {
                float reference = Mathf.Max(0.1f, controller.RunSpeed);
                strafe = Mathf.Clamp(Vector3.Dot(controller.Velocity, viewPivot.right) / reference, -1f, 1f);
            }
            // Отрицательный Dutch = крен в сторону движения.
            float targetTilt = -strafe * strafeTiltDegrees * comfortScale;
            tilt = Mathf.SmoothDamp(tilt, targetTilt, ref tiltVelocity, tiltSmoothTime, Mathf.Infinity, dt);

            float hold = breath != null ? breath.Blend : 0f;
            LensSettings lens = cam.Lens;
            lens.Dutch = tilt;
            lens.FieldOfView = baseFov - holdBreathFovNarrow * hold * comfortScale + fovPunch;
            cam.Lens = lens;
        }
    }
}
