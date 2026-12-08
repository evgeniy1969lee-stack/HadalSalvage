using System;
using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    /// <summary>
    /// Плазменный резак. Выбирается клавишей 2. Зажатая ЛКМ жжёт луч вперёд: если в луче заваренная <see cref="IDoor"/>,
    /// каждый кадр зовём <see cref="IDoor.CutProgress"/>; в точке попадания — подводные искры и пузыри, луч и оранжевый отсвет.
    /// Пока горит, раз в 0.5 с кричит в <see cref="NoiseBus"/> (25 м): резать тихо нельзя.
    /// </summary>
    public class PlasmaCutterTool : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] Camera viewCamera;
        [SerializeField] Rigidbody playerBody;
        [SerializeField, Tooltip("Сопло резака; пусто = чуть правее и ниже камеры.")] Transform muzzle;
        [SerializeField, Tooltip("Модель в руках: видна, пока резак выбран.")] GameObject viewModel;
        [SerializeField] LineRenderer beam;
        [SerializeField] Light hitLight;
        [SerializeField, Tooltip("Искры в точке реза (Simulation Space = World).")] ParticleSystem sparks;
        [SerializeField, Tooltip("Пузыри от нагрева (Simulation Space = World).")] ParticleSystem bubbles;

        [Header("Резка")]
        [SerializeField] float range = 2.4f;
        [SerializeField, Min(0.1f), Tooltip("Секунд резки до полного прорезания заваренной двери.")] float cutDurationSeconds = 4f;
        [SerializeField] LayerMask hitMask = ~0;
        [SerializeField] float noiseRadius = 25f;
        [SerializeField] float noiseInterval = 0.5f;

        [Header("Луч")]
        [SerializeField] float hitLightIntensity = 1.5f;
        [SerializeField] float flickerSpeed = 38f;

        [Header("Звук (необязательно)")]
        [SerializeField] AudioSource loopSource;   // loop-клип горения; включается на время резки

        InputAction fire;
        readonly RaycastHit[] hits = new RaycastHit[16];
        float noiseTimer;
        bool cutting;

        public bool IsCutting => cutting;
        /// <summary>Луч сейчас упирается в заваренную дверь.</summary>
        public bool IsCuttingDoor { get; private set; }

        public event Action<bool> CuttingChanged;

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (playerBody == null) playerBody = GetComponentInParent<Rigidbody>();
            fire = new InputAction("CutterFire", InputActionType.Button, "<Mouse>/leftButton");
            fire.AddBinding("<Gamepad>/rightTrigger");
            SetEffects(false, default, false);
        }

        void OnEnable() => fire.Enable();

        void OnDisable()
        {
            fire.Disable();
            if (cutting) StopCutting();
        }

        void OnDestroy() => fire?.Dispose();

        void Update()
        {
            bool active = ToolSelector.IsActive(ToolSlot.Cutter);
            if (viewModel != null && viewModel.activeSelf != active) viewModel.SetActive(active);

            bool want = active && ToolSelector.CanAct && fire.IsPressed();
            if (!want)
            {
                if (cutting) StopCutting();
                return;
            }

            if (!cutting)
            {
                cutting = true;
                noiseTimer = 0f;   // первый шум — сразу при зажигании
                if (loopSource != null) loopSource.Play();
                CuttingChanged?.Invoke(true);
            }
            Burn(Time.deltaTime);
        }

        void Burn(float dt)
        {
            Transform cam = viewCamera.transform;
            Vector3 start = muzzle != null ? muzzle.position : cam.position + cam.right * 0.2f - cam.up * 0.16f + cam.forward * 0.45f;
            Vector3 end = cam.position + cam.forward * range;
            Vector3 normal = -cam.forward;
            bool hitSomething = TryRaycast(new Ray(cam.position, cam.forward), out RaycastHit hit);
            IDoor door = null;
            if (hitSomething)
            {
                end = hit.point; normal = hit.normal;
                door = hit.collider.GetComponentInParent<IDoor>();
            }

            IsCuttingDoor = door != null && door.IsWelded;
            if (IsCuttingDoor) door.CutProgress(dt / Mathf.Max(0.1f, cutDurationSeconds));

            if (beam != null) { beam.SetPosition(0, start); beam.SetPosition(1, end); }
            SetEffects(true, new Pose(end + normal * 0.03f, Quaternion.LookRotation(normal)), hitSomething);
            if (hitLight != null) hitLight.intensity = hitSomething ? hitLightIntensity * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * flickerSpeed, 0.3f)) : 0f;

            noiseTimer -= dt;
            if (noiseTimer <= 0f)
            {
                noiseTimer += noiseInterval;
                NoiseBus.Emit(playerBody != null ? playerBody.position : cam.position, noiseRadius, NoiseType.Cutter);
            }
        }

        void StopCutting()
        {
            cutting = false;
            IsCuttingDoor = false;
            SetEffects(false, default, false);
            if (loopSource != null) loopSource.Stop();
            CuttingChanged?.Invoke(false);
        }

        void SetEffects(bool on, Pose hitPose, bool hasHit)
        {
            if (beam != null) beam.enabled = on;
            if (hitLight != null)
            {
                hitLight.enabled = on && hasHit;
                if (on && hasHit) hitLight.transform.position = hitPose.position + hitPose.rotation * Vector3.forward * 0.3f;   // чуть от стены: без пересвета пятна
            }
            SetParticles(sparks, on && hasHit, hitPose);
            SetParticles(bubbles, on && hasHit, hitPose);
        }

        static void SetParticles(ParticleSystem ps, bool emit, Pose pose)
        {
            if (ps == null) return;
            if (emit)
            {
                ps.transform.SetPositionAndRotation(pose.position, pose.rotation);   // +Z частицы = нормаль поверхности
                if (!ps.isPlaying) ps.Play();
            }
            else if (ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        bool TryRaycast(Ray ray, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(ray, hits, range, hitMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (playerBody != null && hits[i].collider.attachedRigidbody == playerBody) continue;
                if (hits[i].distance >= nearest) continue;
                nearest = hits[i].distance; best = hits[i]; found = true;
            }
            return found;
        }
    }
}
