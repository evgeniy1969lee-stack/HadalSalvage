using System;
using HadalSalvage.Core;
using Hadal.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    /// <summary>
    /// Бросок светящейся шашки на G (работает при любом выбранном инструменте). Шашка — <see cref="FlareProjectile"/>:
    /// тонет в воде с сопротивлением, светит красным 25 секунд. Число шашек ограничено; одновременно горят не больше
    /// <c>maxBurning</c> (самые старые гаснут).
    /// </summary>
    public class FlareTool : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField] Rigidbody playerBody;
        [SerializeField, Tooltip("Префаб шашки с FlareProjectile. Пусто = собрать из примитивов.")] FlareProjectile flarePrefab;

        [Header("Бросок")]
        [SerializeField] int startCount = 5;
        [SerializeField] float throwSpeed = 7f;
        [SerializeField, Tooltip("Доля скорости игрока, наследуемая шашкой.")] float inheritVelocity = 1f;
        [SerializeField] float cooldown = 0.8f;
        [SerializeField] int maxBurning = 6;

        [Header("Звук (необязательно)")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip throwClip;

        InputAction throwAction;
        int count;
        float nextThrow;

        public int Remaining => count;
        public event Action<int> CountChanged;

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (playerBody == null) playerBody = GetComponentInParent<Rigidbody>();
            count = startCount;
            throwAction = new InputAction("FlareThrow", InputActionType.Button, "<Keyboard>/g");
            throwAction.AddBinding("<Gamepad>/dpad/down");
            InputRebindRegistry.Register(throwAction, "Бросить шашку");
        }

        void OnEnable() => throwAction.Enable();
        void OnDisable() => throwAction.Disable();
        void OnDestroy()
        {
            InputRebindRegistry.Unregister(throwAction);
            throwAction?.Dispose();
        }

        public void AddFlares(int amount)
        {
            count += amount;
            CountChanged?.Invoke(count);
        }

        void Update()
        {
            if (!ToolSelector.CanAct || count <= 0 || Time.time < nextThrow || !throwAction.WasPressedThisFrame()) return;
            Throw();
        }

        void Throw()
        {
            nextThrow = Time.time + cooldown;
            count--;
            FlareProjectile.EnforceLimit(maxBurning);

            Transform cam = viewCamera.transform;
            Vector3 pos = cam.position + cam.forward * 0.5f + cam.right * 0.15f - cam.up * 0.12f;
            FlareProjectile flare = flarePrefab != null ? Instantiate(flarePrefab) : FlareProjectile.CreateDefault();
            flare.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(cam.forward) * Quaternion.Euler(90f, 0f, 0f));

            if (playerBody != null)   // шашка не должна биться о самого игрока
                foreach (Collider mine in playerBody.GetComponentsInChildren<Collider>())
                    foreach (Collider theirs in flare.GetComponentsInChildren<Collider>())
                        Physics.IgnoreCollision(mine, theirs);

            Vector3 inherited = playerBody != null ? playerBody.linearVelocity * inheritVelocity : Vector3.zero;
            flare.Launch(cam.forward * throwSpeed + cam.up * 0.8f + inherited, UnityEngine.Random.insideUnitSphere * 4f);

            if (audioSource != null && throwClip != null) audioSource.PlayOneShot(throwClip);
            CountChanged?.Invoke(count);
        }
    }
}
