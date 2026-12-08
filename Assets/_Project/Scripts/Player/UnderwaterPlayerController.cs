using System;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    public enum LocomotionMode { MagBoots, Swim }

    /// <summary>
    /// Движение водолаза на Rigidbody. Два режима:
    ///  MagBoots — тяжёлый тихий шаг, магнит прижимает к полу, скорость набирается медленно.
    ///  Swim     — свободное плавание: тяга по взгляду, инерция воды через linearDamping, рывок по Shift.
    /// Скорость умножается на вес рюкзака (PlayerMovementEvents) и на задержку дыхания.
    /// Направление берётся из поворота viewPivot (его вращает PlayerCameraRig), само тело не поворачивается.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class UnderwaterPlayerController : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] PlayerInputReader input;
        [SerializeField] Transform viewPivot;
        [SerializeField] BreathHoldController breath;

        [Header("Магнитные ботинки")]
        [SerializeField] float walkSpeed = 1.6f;
        [SerializeField] float runSpeed = 2.6f;
        [SerializeField] float bootsAccel = 5f;
        [SerializeField] float bootsBrake = 8f;
        [SerializeField, Tooltip("Дальность, на которой магнит ещё чувствует пол.")] float magnetReach = 1.2f;
        [SerializeField] float magnetSnapGain = 10f;
        [SerializeField] float magnetMaxPull = 3f;
        [SerializeField, Range(0f, 80f)] float maxSlope = 50f;
        [SerializeField] float pushOffSpeed = 1.5f;

        [Header("Плавание")]
        [SerializeField] float swimSpeed = 3.2f;
        [SerializeField] float swimDrag = 1.8f;
        [SerializeField, Tooltip("Во сколько раз сильнее торможение, когда игрок не гребёт.")] float idleDragBoost = 1.5f;
        [SerializeField] float sinkAccel = 0.15f;
        [SerializeField] float dashSpeed = 4f;
        [SerializeField] float dashCooldown = 1.2f;

        [Header("Модификаторы скорости")]
        [SerializeField, Range(0.05f, 1f)] float minWeightMultiplier = 0.35f;
        [SerializeField, Range(0.05f, 1f)] float breathHoldMoveMultiplier = 0.6f;
        [SerializeField, Range(0.35f, 1f), Tooltip("Отладка: имитация веса рюкзака без инвентаря Dev 1.")] float debugWeightMultiplier = 1f;

        Rigidbody rb;
        CapsuleCollider capsule;
        float weightMultiplier = 1f;
        bool locked, toggleRequested, dashRequested;
        float nextDashTime, lostFloorTimer;
        bool hasFloor;
        float floorGap;
        Vector3 floorNormal = Vector3.up;

        public LocomotionMode Mode { get; private set; } = LocomotionMode.Swim;
        public bool IsSprinting { get; private set; }
        public Vector3 Velocity => rb != null ? rb.linearVelocity : Vector3.zero;
        public float PlanarSpeed => rb == null ? 0f : Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up).magnitude;
        public float RunSpeed => runSpeed;

        public event Action<LocomotionMode> ModeChanged;
        public event Action DashPerformed;

        float SpeedMultiplier =>
            Mathf.Clamp(weightMultiplier, minWeightMultiplier, 1f) * debugWeightMultiplier *
            Mathf.Lerp(1f, breathHoldMoveMultiplier, breath != null ? breath.Blend : 0f);

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            if (viewPivot == null) viewPivot = transform;
        }

        void OnEnable()
        {
            weightMultiplier = PlayerMovementEvents.CurrentMultiplier;
            PlayerMovementEvents.OnSpeedMultiplierChanged += OnWeightChanged;
        }

        void OnDisable() => PlayerMovementEvents.OnSpeedMultiplierChanged -= OnWeightChanged;

        void Start()
        {
            ProbeFloor();
            SetMode(hasFloor && floorGap <= 0.3f ? LocomotionMode.MagBoots : LocomotionMode.Swim);
        }

        void OnWeightChanged(float multiplier) => weightMultiplier = multiplier;

        /// <summary>Блокирует управление (шкафчик, терминал). Скорость при этом гасится как обычно.</summary>
        public void SetMovementLocked(bool value)
        {
            locked = value;
            if (value) toggleRequested = dashRequested = false;
        }

        void Update()
        {
            if (input == null || locked) return;
            // Нажатия ловим в Update (в FixedUpdate их можно пропустить), исполняем в FixedUpdate.
            if (input.BootsTogglePressed) toggleRequested = true;
            if (input.SprintPressed) dashRequested = true;
        }

        void FixedUpdate()
        {
            if (input == null || rb.isKinematic) return;   // кинематика: тело двигает шкафчик, скорость задавать нельзя
            float dt = Time.fixedDeltaTime;
            Vector2 move = locked ? Vector2.zero : input.Move;
            float vert = locked ? 0f : input.Vertical;

            ProbeFloor();
            UpdateMode(vert, dt);

            if (Mode == LocomotionMode.MagBoots) StepBoots(move, dt);
            else StepSwim(move, vert);

            toggleRequested = dashRequested = false;
        }

        // ------------------------------------------------------------------ режимы
        void UpdateMode(float vert, float dt)
        {
            if (Mode == LocomotionMode.MagBoots)
            {
                lostFloorTimer = hasFloor ? 0f : lostFloorTimer + dt;
                if (toggleRequested || lostFloorTimer > 0.2f) SetMode(LocomotionMode.Swim);
                else if (vert > 0.5f)
                {
                    SetMode(LocomotionMode.Swim);   // оттолкнуться от пола
                    rb.AddForce(Vector3.up * pushOffSpeed, ForceMode.VelocityChange);
                }
            }
            else if (toggleRequested && hasFloor)
            {
                SetMode(LocomotionMode.MagBoots);
            }
        }

        void SetMode(LocomotionMode mode)
        {
            Mode = mode;
            lostFloorTimer = 0f;
            rb.linearDamping = mode == LocomotionMode.MagBoots ? 0f : swimDrag;
            if (mode == LocomotionMode.MagBoots) IsSprinting = false;
            ModeChanged?.Invoke(mode);
        }

        // ------------------------------------------------------------------ ботинки
        void StepBoots(Vector2 move, float dt)
        {
            Vector3 n = floorNormal;
            Vector3 dir = Quaternion.Euler(0f, viewPivot.eulerAngles.y, 0f) * new Vector3(move.x, 0f, move.y);
            float mag = Mathf.Min(1f, dir.magnitude);
            Vector3 wish = mag > 0.001f ? Vector3.ProjectOnPlane(dir, n).normalized * mag : Vector3.zero;

            IsSprinting = !locked && mag > 0.1f && input.SprintHeld;
            float top = (IsSprinting ? runSpeed : walkSpeed) * SpeedMultiplier;

            Vector3 v = rb.linearVelocity;
            Vector3 planar = v - n * Vector3.Dot(v, n);
            planar = Vector3.MoveTowards(planar, wish * top, (mag > 0.001f ? bootsAccel : bootsBrake) * dt);

            // Магнит: тянет к полу, чем дальше пол, тем сильнее (до предела), у пола держит с малым усилием.
            float pull = Mathf.Clamp(floorGap * magnetSnapGain, 0.15f, magnetMaxPull);
            rb.linearVelocity = planar - n * pull;
        }

        // ------------------------------------------------------------------ плавание
        void StepSwim(Vector2 move, float vert)
        {
            IsSprinting = false;
            float mul = SpeedMultiplier;
            Vector3 dir = viewPivot.rotation * new Vector3(move.x, 0f, move.y) + Vector3.up * vert;
            float mag = Mathf.Min(1f, dir.magnitude);
            Vector3 wish = mag > 0.001f ? dir.normalized * mag : Vector3.zero;

            // Установившаяся скорость = ускорение / drag, поэтому ускорение берём как скорость * drag.
            rb.linearDamping = swimDrag * (mag > 0.001f ? 1f : idleDragBoost);
            rb.AddForce(wish * (swimSpeed * swimDrag * mul), ForceMode.Acceleration);
            rb.AddForce(Vector3.down * sinkAccel, ForceMode.Acceleration);

            if (dashRequested && Time.time >= nextDashTime)
            {
                Vector3 d = mag > 0.1f ? wish.normalized : viewPivot.forward;
                rb.AddForce(d * (dashSpeed * mul), ForceMode.VelocityChange);
                nextDashTime = Time.time + dashCooldown;
                DashPerformed?.Invoke();
            }
        }

        // ------------------------------------------------------------------ пол
        void ProbeFloor()
        {
            float start = capsule.radius + 0.05f;
            float r = capsule.radius * 0.9f;
            float skin = start - r;                         // расстояние от ступней до нижней точки пробной сферы
            Vector3 origin = rb.position + Vector3.up * start;
            hasFloor = false;
            floorGap = float.MaxValue;
            floorNormal = Vector3.up;
            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit, skin + magnetReach, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= Mathf.Cos(maxSlope * Mathf.Deg2Rad))
            {
                hasFloor = true;
                floorGap = Mathf.Max(0f, hit.distance - skin);
                floorNormal = hit.normal;
            }
        }
    }
}
