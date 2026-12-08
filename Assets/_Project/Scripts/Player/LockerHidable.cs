using System;
using System.Collections;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>
    /// Шкафчик-укрытие. По E створка открывается, камера плавно заезжает в HideCameraPoint, створка прикрывается
    /// почти вплотную — остаётся узкая щель, через которую видно комнату сквозь жалюзи. Повторный E — выход.
    /// Пока игрок внутри: IsOccupied = true (враги Dev 1 его не видят), движение и взгляд заблокированы,
    /// фонарик принудительно гаснет (событие <see cref="PlayerHiddenChanged"/>).
    /// Реализует и IHidable, и IInteractable: луч игрока вызывает Interact, а Exit получает через activeHidable.
    /// </summary>
    public class LockerHidable : MonoBehaviour, IHidable, IInteractable
    {
        [Header("Точки")]
        [SerializeField, Tooltip("Куда заезжает камера. Её forward = куда смотрит игрок внутри (обычно наружу, через жалюзи).")]
        Transform hideCameraPoint;
        [SerializeField, Tooltip("Куда ставится тело игрока при выходе. Пусто = туда, откуда он вошёл.")]
        Transform exitPoint;

        [Header("Створка")]
        [SerializeField, Tooltip("Шарнир створки: поворачивается вокруг своей локальной Y. Пусто = створка не анимируется.")]
        Transform doorPivot;
        [SerializeField, Tooltip("Угол полностью открытой створки (знак задаёт сторону открывания).")]
        float openAngle = -105f;
        [SerializeField, Tooltip("Насколько створка не доходит до закрытия, пока игрок внутри: это и есть щель. Тот же знак, что у openAngle.")]
        float ajarAngle = -4f;

        [Header("Тайминг")]
        [SerializeField] float doorOpenTime = 0.3f;
        [SerializeField] float moveTime = 0.7f;
        [SerializeField] float doorCloseTime = 0.45f;

        [Header("Подсказки")]
        [SerializeField] string enterPrompt = "Спрятаться";
        [SerializeField] string exitPrompt = "Выйти";

        enum State { Empty, Entering, Hidden, Exiting }

        State state;
        float doorAngle;
        Quaternion doorBaseRotation;
        Coroutine routine;

        // Игрок
        Rigidbody body;
        CapsuleCollider capsule;
        UnderwaterPlayerController controller;
        PlayerCameraRig rig;
        RigidbodyInterpolation savedInterpolation;
        Vector3 entryBodyPosition;

        /// <summary>Игрок спрятался / вышел. Фонарик и HUD слушают это событие.</summary>
        public static event Action<bool> PlayerHiddenChanged;
        public static bool PlayerIsHidden { get; private set; }

        public bool IsOccupied => state != State.Empty;
        public bool IsDoorClosed => Mathf.Abs(doorAngle) <= Mathf.Abs(ajarAngle) + 1f;
        public Transform HideCameraPoint => hideCameraPoint != null ? hideCameraPoint : transform;
        public string PromptText => state == State.Empty ? enterPrompt : exitPrompt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PlayerIsHidden = false;

        void Awake()
        {
            if (hideCameraPoint == null)
                Debug.LogWarning("[Hadal] LockerHidable '" + name + "': HideCameraPoint не задан, камера поедет в центр шкафчика.", this);
            if (doorPivot != null) doorBaseRotation = doorPivot.localRotation;
        }

        void OnDisable()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (state != State.Empty) ReleasePlayer();
            SetDoor(0f);
        }

        public bool CanInteract(PlayerContext ctx) =>
            isActiveAndEnabled && ctx != null && ctx.PlayerObject != null && (state == State.Empty || state == State.Hidden);

        public void Interact(PlayerContext ctx)
        {
            if (state == State.Empty) Enter(ctx);
            else Exit(ctx);
        }

        public void Enter(PlayerContext ctx)
        {
            GameObject who = ctx != null ? ctx.PlayerObject : null;
            if (state != State.Empty || who == null || !CacheHider(who)) return;
            state = State.Entering;
            SetPlayerHidden(true);
            entryBodyPosition = body.position;

            controller.SetMovementLocked(true);
            rig.SetLookLocked(true);
            savedInterpolation = body.interpolation;
            body.interpolation = RigidbodyInterpolation.None;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            capsule.enabled = false;

            routine = StartCoroutine(EnterRoutine());
        }

        public void Exit(PlayerContext ctx)
        {
            // Во время въезда/выезда повторный E игнорируется — иначе камера дёргалась бы туда-сюда.
            if (state != State.Hidden) return;
            state = State.Exiting;
            routine = StartCoroutine(ExitRoutine());
        }

        IEnumerator EnterRoutine()
        {
            yield return TweenDoor(openAngle, doorOpenTime);

            Vector3 cameraOffset = rig.transform.position - body.position;
            Vector3 from = body.position;
            Vector3 to = HideCameraPoint.position - cameraOffset;
            float yawFrom = rig.Yaw, pitchFrom = rig.Pitch;
            Vector3 f = HideCameraPoint.forward;
            float yawTo = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float pitchTo = Mathf.Asin(Mathf.Clamp(-f.y, -1f, 1f)) * Mathf.Rad2Deg;

            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, moveTime))
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                MoveBody(Vector3.Lerp(from, to, k));
                rig.SetLook(Mathf.LerpAngle(yawFrom, yawTo, k), Mathf.LerpAngle(pitchFrom, pitchTo, k));
                yield return null;
            }
            MoveBody(to);
            rig.SetLook(yawTo, pitchTo);

            state = State.Hidden;   // выйти можно, пока створка ещё закрывается
            yield return TweenDoor(ajarAngle, doorCloseTime);
            routine = null;
        }

        IEnumerator ExitRoutine()
        {
            yield return TweenDoor(openAngle, doorOpenTime);

            Vector3 from = body.position;
            Vector3 to = exitPoint != null ? exitPoint.position : entryBodyPosition;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, moveTime * 0.8f))
            {
                MoveBody(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            MoveBody(to);
            ReleasePlayer();

            yield return TweenDoor(0f, doorCloseTime);   // игрок уже свободен, створка закрывается за спиной
            routine = null;
        }

        void ReleasePlayer()
        {
            if (body != null)
            {
                capsule.enabled = true;
                body.isKinematic = false;
                body.interpolation = savedInterpolation;
                body.linearVelocity = Vector3.zero;
            }
            if (controller != null) controller.SetMovementLocked(false);
            if (rig != null) rig.SetLookLocked(false);
            state = State.Empty;
            SetPlayerHidden(false);
        }

        bool CacheHider(GameObject who)
        {
            body = who.GetComponent<Rigidbody>();
            capsule = who.GetComponent<CapsuleCollider>();
            controller = who.GetComponentInChildren<UnderwaterPlayerController>();
            rig = who.GetComponentInChildren<PlayerCameraRig>();
            if (rig == null) rig = FindFirstObjectByType<PlayerCameraRig>();
            if (body != null && capsule != null && controller != null && rig != null) return true;
            Debug.LogError("[Hadal] LockerHidable: у игрока нет Rigidbody / CapsuleCollider / UnderwaterPlayerController / PlayerCameraRig.", this);
            return false;
        }

        void MoveBody(Vector3 position)
        {
            body.position = position;
            body.transform.position = position;
        }

        static void SetPlayerHidden(bool hidden)
        {
            if (PlayerIsHidden == hidden) return;
            PlayerIsHidden = hidden;
            PlayerHiddenChanged?.Invoke(hidden);
        }

        // ------------------------------------------------------------------ створка
        IEnumerator TweenDoor(float target, float time)
        {
            float start = doorAngle;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, time))
            {
                SetDoor(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            SetDoor(target);
        }

        void SetDoor(float angle)
        {
            doorAngle = angle;
            if (doorPivot != null) doorPivot.localRotation = doorBaseRotation * Quaternion.Euler(0f, angle, 0f);
        }

        void OnDrawGizmosSelected()
        {
            Transform p = HideCameraPoint;
            Gizmos.color = new Color(0.2f, 1f, 0.8f);
            Gizmos.DrawWireSphere(p.position, 0.12f);
            Gizmos.DrawRay(p.position, p.forward * 0.5f);
            if (exitPoint == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(exitPoint.position, 0.2f);
        }
    }
}
