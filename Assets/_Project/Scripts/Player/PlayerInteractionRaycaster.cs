using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>
    /// Луч из центра экрана. Находит <see cref="IInteractable"/> / <see cref="IHidable"/>, отдаёт PromptText
    /// подписчикам (HUD) и по E вызывает Interact (для чистого IHidable — Enter/Exit).
    /// Вешается на основную камеру.
    /// </summary>
    public class PlayerInteractionRaycaster : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField] PlayerInputReader input;
        [SerializeField, Tooltip("Тело игрока: исключается из луча и передаётся как interactor.")] Rigidbody playerBody;
        [SerializeField] float maxDistance = 2.2f;
        [SerializeField] LayerMask mask = ~0;

        static readonly Comparer<RaycastHit> ByDistance = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));
        readonly RaycastHit[] hits = new RaycastHit[16];

        IInteractable interactable;
        IHidable hidable;
        IHidable activeHidable;   // укрытие, в котором мы сейчас сидим (из него луч не работает)
        PlayerContext cachedContext;
        string prompt;

        public string CurrentPrompt => prompt;
        public bool HasTarget => interactable != null || hidable != null;

        /// <summary>Вызывается при смене цели или её текста; null = ничего не наведено.</summary>
        public event Action<string> FocusChanged;

        void Awake()
        {
            if (viewCamera == null) viewCamera = GetComponent<Camera>();
            if (viewCamera == null) viewCamera = Camera.main;
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
        }

        void OnDisable() => SetFocus(null, null);

        void Update()
        {
            if (viewCamera == null || input == null) return;

            if (activeHidable != null)
            {
                if (!activeHidable.IsOccupied) activeHidable = null;
                else
                {
                    SetFocus(null, null);
                    if (input.InteractPressed) activeHidable.Exit(Context);
                    return;
                }
            }

            Find(out IInteractable foundInteractable, out IHidable foundHidable);
            if (foundInteractable != null && !foundInteractable.CanInteract(Context))
            {
                foundInteractable = null;
            }

            SetFocus(foundInteractable, foundHidable);

            if (!input.InteractPressed) return;
            if (interactable != null)
            {
                if (interactable.CanInteract(Context))
                {
                    interactable.Interact(Context);
                    if (hidable != null && hidable.IsOccupied) activeHidable = hidable;
                }
            }
            else if (hidable != null)
            {
                if (hidable.IsOccupied) hidable.Exit(Context);
                else
                {
                    hidable.Enter(Context);
                    if (hidable.IsOccupied) activeHidable = hidable;
                }
            }
        }

        PlayerContext Context
        {
            get
            {
                GameObject owner = playerBody != null ? playerBody.gameObject : gameObject;
                if (cachedContext == null || cachedContext.PlayerObject != owner)
                {
                    Transform rigRoot = owner.transform.root;
                    cachedContext = new PlayerContext(
                        owner,
                        cameraTransform: viewCamera != null ? viewCamera.transform : null,
                        damageable: rigRoot.GetComponentInChildren<IDamageable>(true),
                        lightState: rigRoot.GetComponentInChildren<IPlayerLightState>(true));
                }

                return cachedContext;
            }
        }

        void Find(out IInteractable foundInteractable, out IHidable foundHidable)
        {
            foundInteractable = null;
            foundHidable = null;

            Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            int count = Physics.RaycastNonAlloc(ray, hits, maxDistance, mask, QueryTriggerInteraction.Collide);
            Array.Sort(hits, 0, count, ByDistance);

            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (playerBody != null && c.attachedRigidbody == playerBody) continue;   // свои коллайдеры

                IInteractable i1 = c.GetComponentInParent<IInteractable>();
                IHidable h1 = c.GetComponentInParent<IHidable>();
                if (i1 == null && h1 == null)
                {
                    if (c.isTrigger) continue;   // чужие триггеры (зоны шума и т.п.) луч не загораживают
                    return;                      // стена или предмет закрыл цель
                }
                foundInteractable = i1;
                foundHidable = h1;
                return;
            }
        }

        void SetFocus(IInteractable newInteractable, IHidable newHidable)
        {
            string text = newInteractable != null ? newInteractable.PromptText
                        : newHidable != null ? (newHidable.IsOccupied ? "Выйти" : "Спрятаться") : null;
            bool changed = !ReferenceEquals(newInteractable, interactable) || !ReferenceEquals(newHidable, hidable) || text != prompt;
            interactable = newInteractable;
            hidable = newHidable;
            prompt = text;
            if (changed) FocusChanged?.Invoke(prompt);
        }
    }
}
