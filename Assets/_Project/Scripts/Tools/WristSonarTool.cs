using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using Hadal.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    /// <summary>
    /// Наручный сонар. Q — левая рука с экраном плавно поднимается к глазам (и опускается). Пока рука поднята:
    /// пассивный режим тихо показывает цели в 6 м (шума нет); ЛКМ — дальний пинг: цели от всех <see cref="ISonarProvider"/>
    /// в радиусе 40 м, волна бежит по экрану, а в <see cref="NoiseBus"/> уходит шум 22 м — враги слышат «писк».
    /// Подъём руки — собственная лёгкая интерполяция с плавным профилем (DOTween в проект не ставился; поведение то же).
    /// </summary>
    public class WristSonarTool : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] Camera viewCamera;
        [SerializeField, Tooltip("Тело игрока: от него считается шум и дальность.")] Rigidbody playerBody;
        [SerializeField, Tooltip("Рука с экраном. Её начальная локальная поза = опущенная.")] Transform arm;
        [SerializeField] SonarScreenDisplay display;

        [Header("Рука")]
        [SerializeField] Vector3 raisedLocalPosition = new Vector3(-0.1f, -0.13f, 0.3f);
        [SerializeField] Vector3 raisedLocalEuler = new Vector3(-20f, 40f, 0f);
        [SerializeField] float raiseDuration = 0.45f;

        [Header("Сонар")]
        [SerializeField] float passiveRadius = 6f;
        [SerializeField] float pingRadius = 40f;
        [SerializeField] float pingCooldown = 3f;
        [SerializeField, Tooltip("Сколько секунд после пинга цели остаются на экране.")] float pingBlipLife = 6f;
        [SerializeField, Tooltip("Скорость волны по экрану, м/с: цель вспыхивает, когда волна до неё дошла.")] float waveSpeed = 30f;
        [SerializeField] float passiveInterval = 0.3f;
        [SerializeField] float noiseRadius = 22f;

        [Header("Звук (необязательно)")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip pingClip;
        [SerializeField] AudioClip raiseClip;

        InputAction toggle, ping;
        Vector3 loweredPos, raisedPos;
        Quaternion loweredRot, raisedRot;
        float raise;                  // 0 опущена … 1 у глаз
        float nextPing, nextPassive, providersRefreshAt;
        readonly List<Vector3> found = new List<Vector3>(16);
        readonly List<SonarBlip> lastBlips = new List<SonarBlip>(16);
        readonly List<ISonarProvider> providers = new List<ISonarProvider>(8);
        bool wasRaised;

        public IReadOnlyList<SonarBlip> LastBlips => lastBlips;

        public bool IsRaised => ToolSelector.SonarRaised;
        /// <summary>0..1 — готовность следующего пинга (для HUD).</summary>
        public float PingReady01 => Mathf.Clamp01(1f - (nextPing - Time.time) / pingCooldown);

        public event Action Pinged;

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (playerBody == null) playerBody = GetComponentInParent<Rigidbody>();
            if (display == null) display = GetComponentInChildren<SonarScreenDisplay>(true);
            if (arm != null)
            {
                loweredPos = arm.localPosition; loweredRot = arm.localRotation;
                raisedPos = raisedLocalPosition; raisedRot = Quaternion.Euler(raisedLocalEuler);
            }

            toggle = new InputAction("SonarToggle", InputActionType.Button, "<Keyboard>/q");
            toggle.AddBinding("<Gamepad>/dpad/up");
            InputRebindRegistry.Register(toggle, "Наручный сонар");
            ping = new InputAction("SonarPing", InputActionType.Button, "<Mouse>/leftButton");
            ping.AddBinding("<Gamepad>/rightTrigger");
        }

        void OnEnable() { toggle.Enable(); ping.Enable(); }

        void OnDisable()
        {
            toggle.Disable(); ping.Disable();
            if (ToolSelector.SonarRaised) ToolSelector.SetSonarRaised(false);
        }

        void OnDestroy()
        {
            InputRebindRegistry.Unregister(toggle);
            toggle?.Dispose(); ping?.Dispose();
        }

        void Update()
        {
            if (ToolSelector.CanAct && toggle.WasPressedThisFrame()) ToolSelector.SetSonarRaised(!ToolSelector.SonarRaised);

            bool raised = ToolSelector.SonarRaised;
            if (raised != wasRaised)
            {
                wasRaised = raised;
                if (raised && audioSource != null && raiseClip != null) audioSource.PlayOneShot(raiseClip);
            }

            raise = Mathf.MoveTowards(raise, raised ? 1f : 0f, Time.deltaTime / raiseDuration);
            if (arm != null)
            {
                float k = Mathf.SmoothStep(0f, 1f, raise);   // ease in-out
                arm.localPosition = Vector3.Lerp(loweredPos, raisedPos, k);
                arm.localRotation = Quaternion.Slerp(loweredRot, raisedRot, k);
            }

            bool ready = raised && raise > 0.85f;
            if (display != null) display.SetPowered(raised && raise > 0.4f);
            if (!ready || display == null) return;

            if (ToolSelector.CanAct && ping.WasPressedThisFrame() && Time.time >= nextPing) Ping();
            else if (!display.PingActive && Time.time >= nextPassive) PassiveScan();
        }

        Vector3 Origin => playerBody != null ? playerBody.position : viewCamera.transform.position;

        void PassiveScan()
        {
            nextPassive = Time.time + passiveInterval;
            Gather(passiveRadius);
            display.SetTargets(found, passiveInterval * 2.2f, 0f);   // тихо: без шума и без волны
        }

        void Ping()
        {
            nextPing = Time.time + pingCooldown;
            Gather(pingRadius);
            display.SetTargets(found, pingBlipLife, waveSpeed);
            display.StartPing(pingRadius, pingBlipLife);
            NoiseBus.Emit(Origin, noiseRadius, NoiseType.SonarPing);
            if (audioSource != null && pingClip != null) audioSource.PlayOneShot(pingClip);
            Pinged?.Invoke();
        }

        void Gather(float radius)
        {
            found.Clear();
            lastBlips.Clear();
            if (Time.time >= providersRefreshAt) RefreshProviders();
            Vector3 origin = viewCamera != null ? viewCamera.transform.position : Origin;
            for (int i = providers.Count - 1; i >= 0; i--)
            {
                if (providers[i] is UnityEngine.Object o && o == null) { providers.RemoveAt(i); continue; }
                List<SonarBlip> blips = providers[i].GetBlipsInRadius(origin, radius);
                if (blips == null) continue;
                for (int j = 0; j < blips.Count; j++)
                {
                    SonarBlip blip = blips[j];
                    if (blip.Type != SonarBlipType.Unknown)
                    {
                        lastBlips.Add(blip);
                        found.Add(blip.WorldPosition);
                    }
                }
            }
        }

        // Дёшево, пока рука поднята: поиск провайдеров не чаще раза в 3 с (враги появляются по ходу генерации).
        void RefreshProviders()
        {
            providersRefreshAt = Time.time + 3f;
            providers.Clear();
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (mb is ISonarProvider p) providers.Add(p);
        }
    }
}
