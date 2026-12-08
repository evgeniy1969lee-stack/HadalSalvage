using System;
using HadalSalvage.Core;
using Hadal.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    /// <summary>
    /// Однозарядный гарпун. ЛКМ — выстрел: луч из центра экрана, гарпун визуально летит к точке попадания
    /// и в момент прилёта бьёт <see cref="IDamageable"/> (враг оглушается). Отдача камеры + лёгкий толчок назад,
    /// шум 18 м на шину. R — ручная перезарядка 4 секунды; прогресс 0..1 доступен HUD.
    /// </summary>
    public class HarpoonTool : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] Camera viewCamera;
        [SerializeField] PlayerCameraRig cameraRig;
        [SerializeField] PlayerInputReader input;
        [SerializeField, Tooltip("Тело игрока: исключается из луча и получает толчок отдачи.")] Rigidbody playerBody;
        [SerializeField, Tooltip("Откуда вылетает гарпун. Пусто = чуть правее и ниже камеры.")] Transform muzzle;
        [SerializeField, Tooltip("Модель гарпуна в руках: видна, пока заряжен.")] GameObject viewModel;

        [Header("Выстрел")]
        [SerializeField] float range = 40f;
        [SerializeField] float flightSpeed = 80f;
        [SerializeField] float damage = 1f;
        [SerializeField] LayerMask hitMask = ~0;
        [SerializeField] float noiseRadius = 18f;

        [Header("Перезарядка")]
        [SerializeField] float reloadTime = 4f;

        [Header("Отдача")]
        [SerializeField] float recoilPitch = 3.5f;
        [SerializeField] float recoilYaw = 0.6f;
        [SerializeField] float fovKick = 3f;
        [SerializeField, Tooltip("Толчок тела назад (м/с). В воде выстрел реально отбрасывает.")] float bodyKick = 1.1f;

        [Header("Снаряд")]
        [SerializeField, Tooltip("Префаб летящего гарпуна (нос вдоль +Z). Пусто = простой стержень.")] GameObject projectilePrefab;
        [SerializeField] float stuckTime = 1.5f;

        [Header("Звук (необязательно)")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip shotClip;
        [SerializeField] AudioClip reloadStartClip;
        [SerializeField] AudioClip reloadDoneClip;

        enum Flight { None, Flying, Stuck }

        InputAction fire, reload;
        readonly RaycastHit[] hits = new RaycastHit[16];
        bool cursorWasLocked;

        bool loaded = true, reloading;
        float reloadElapsed;

        Transform projectile;
        Flight flight;
        Vector3 flightEnd;
        float stuckUntil;
        IDamageable target;
        Vector3 shotDirection;

        public bool IsLoaded => loaded;
        public bool IsReloading => reloading;
        /// <summary>0..1 для полоски на HUD; 1, когда заряжен.</summary>
        public float ReloadProgress => reloading ? Mathf.Clamp01(reloadElapsed / reloadTime) : loaded ? 1f : 0f;

        public event Action Fired;
        public event Action ReloadStarted;
        public event Action<float> ReloadProgressChanged;
        public event Action ReloadCompleted;
        public event Action<Vector3> Impacted;   // гарпун долетел до точки (звук удара)

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (cameraRig == null) cameraRig = GetComponentInParent<PlayerCameraRig>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<PlayerCameraRig>();
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            if (playerBody == null) playerBody = GetComponentInParent<Rigidbody>();

            fire = new InputAction("HarpoonFire", InputActionType.Button);
            fire.AddBinding("<Mouse>/leftButton");
            fire.AddBinding("<Gamepad>/rightTrigger");
            reload = new InputAction("HarpoonReload", InputActionType.Button);
            reload.AddBinding("<Keyboard>/r");
            reload.AddBinding("<Gamepad>/buttonSouth");
            InputRebindRegistry.Register(reload, "Перезарядка гарпуна");
            SetViewModel();
        }

        void OnEnable() { fire.Enable(); reload.Enable(); }

        void OnDisable()
        {
            fire.Disable(); reload.Disable();
            HideProjectile();
        }

        void OnDestroy()
        {
            InputRebindRegistry.Unregister(reload);
            fire?.Dispose(); reload?.Dispose();
            if (projectile != null) Destroy(projectile.gameObject);
        }

        void Update()
        {
            // Клик, которым игрок возвращает захват курсора, не должен стрелять.
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            bool canAct = cursorLocked && cursorWasLocked && (input == null || input.InputEnabled) && !LockerHidable.PlayerIsHidden
                          && ToolSelector.IsActive(ToolSlot.Harpoon);   // ЛКМ делят с резаком и сонаром
            cursorWasLocked = cursorLocked;
            SetViewModel();

            if (canAct && loaded && fire.WasPressedThisFrame()) Shoot();
            else if (canAct && !loaded && !reloading && reload.WasPressedThisFrame()) BeginReload();
            if (reloading) TickReload(Time.deltaTime);
            TickProjectile(Time.deltaTime);
        }

        // ------------------------------------------------------------------ выстрел
        void Shoot()
        {
            if (viewCamera == null) return;
            Transform cam = viewCamera.transform;
            Vector3 aimPoint = cam.position + cam.forward * range;
            target = null;

            if (TryRaycast(new Ray(cam.position, cam.forward), out RaycastHit hit))
            {
                aimPoint = hit.point;
                target = hit.collider.GetComponentInParent<IDamageable>();
            }

            Vector3 start = muzzle != null ? muzzle.position : cam.position + cam.right * 0.22f - cam.up * 0.14f + cam.forward * 0.4f;
            shotDirection = (aimPoint - start).normalized;
            flightEnd = aimPoint;
            StartProjectile(start);

            loaded = false;
            SetViewModel();
            NoiseBus.Emit(playerBody != null ? playerBody.position : cam.position, noiseRadius, NoiseType.HarpoonShot);

            if (cameraRig != null) cameraRig.AddKick(recoilPitch, UnityEngine.Random.Range(-recoilYaw, recoilYaw), fovKick);
            if (playerBody != null && !playerBody.isKinematic)
                playerBody.AddForce(-cam.forward * bodyKick, ForceMode.VelocityChange);

            if (audioSource != null && shotClip != null) audioSource.PlayOneShot(shotClip);
            Fired?.Invoke();
        }

        bool TryRaycast(Ray ray, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(ray, hits, range, hitMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (playerBody != null && hits[i].collider.attachedRigidbody == playerBody) continue;   // свои коллайдеры
                if (hits[i].distance >= nearest) continue;
                nearest = hits[i].distance; best = hits[i]; found = true;
            }
            return found;
        }

        // ------------------------------------------------------------------ снаряд
        void StartProjectile(Vector3 start)
        {
            if (projectile == null) projectile = CreateProjectile();
            projectile.SetPositionAndRotation(start, Quaternion.LookRotation(shotDirection));
            projectile.gameObject.SetActive(true);
            flight = Flight.Flying;
        }

        Transform CreateProjectile()
        {
            GameObject go;
            if (projectilePrefab != null) go = Instantiate(projectilePrefab);
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.localScale = new Vector3(0.035f, 0.035f, 0.7f);
                Destroy(go.GetComponent<Collider>());
            }
            go.name = "HarpoonProjectile (runtime)";
            return go.transform;
        }

        void TickProjectile(float dt)
        {
            if (flight == Flight.Flying)
            {
                projectile.position = Vector3.MoveTowards(projectile.position, flightEnd, flightSpeed * dt);
                if ((projectile.position - flightEnd).sqrMagnitude > 0.0001f) return;

                flight = Flight.Stuck;
                stuckUntil = Time.time + stuckTime;
                Impacted?.Invoke(flightEnd);
                // Unity перегружает == для разрушенных объектов; интерфейс проверяем через приведение.
                if (target != null && !(target is UnityEngine.Object o && o == null))
                    target.TakeDamage(DamageType.PhysicalBite, damage, flightEnd);
                target = null;
            }
            else if (flight == Flight.Stuck && Time.time >= stuckUntil)
            {
                HideProjectile();
            }
        }

        void HideProjectile()
        {
            flight = Flight.None;
            if (projectile != null) projectile.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ перезарядка
        void BeginReload()
        {
            reloading = true;
            reloadElapsed = 0f;
            if (audioSource != null && reloadStartClip != null) audioSource.PlayOneShot(reloadStartClip);
            ReloadStarted?.Invoke();
            ReloadProgressChanged?.Invoke(0f);
        }

        void TickReload(float dt)
        {
            reloadElapsed += dt;
            ReloadProgressChanged?.Invoke(ReloadProgress);
            if (reloadElapsed < reloadTime) return;

            reloading = false;
            loaded = true;
            SetViewModel();
            if (audioSource != null && reloadDoneClip != null) audioSource.PlayOneShot(reloadDoneClip);
            ReloadCompleted?.Invoke();
        }

        void SetViewModel()
        {
            if (viewModel != null) viewModel.SetActive(loaded && ToolSelector.IsActive(ToolSlot.Harpoon));
        }
    }
}
