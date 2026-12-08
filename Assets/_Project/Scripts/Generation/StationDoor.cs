using System;
using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Generation
{
    public sealed class StationDoor : MonoBehaviour, IDoor, IInteractable
    {
        public enum DoorState
        {
            Closed,
            Open,
            Welded
        }

        [SerializeField] private DoorState state;
        [Tooltip("Optional physical blocker. Keep the interaction collider separate.")]
        [SerializeField] private Collider blockingCollider;
        [SerializeField] private NavMeshObstacle navMeshBlocker;
        [SerializeField, Min(0f)] private float toggleNoiseRadius = 12f;
        [Tooltip("Keep closed un-welded doors navigable so enemies like Stalker can path to and open them.")]
        [SerializeField] private bool onlyCarveNavMeshWhenWelded = true;

        public DoorState State => state;
        public bool IsOpen => state == DoorState.Open;
        public bool IsWelded => state == DoorState.Welded;
        public float WeldCutProgress { get; private set; }
        public string PromptText => state switch
        {
            DoorState.Open => "Close door",
            DoorState.Welded => "Cut weld",
            _ => "Open door"
        };

        public event Action<DoorState> OnStateChanged;

        private void OnEnable() => ApplyBlockers();

        public bool CanInteract(PlayerContext ctx) => isActiveAndEnabled && ctx != null && !IsWelded;

        public void Interact(PlayerContext ctx)
        {
            if (CanInteract(ctx))
            {
                Toggle(false);
            }
        }

        public void Toggle(bool byEnemy)
        {
            if (isActiveAndEnabled && !IsWelded)
            {
                SetState(IsOpen ? DoorState.Closed : DoorState.Open);
                if (!byEnemy && toggleNoiseRadius > 0f)
                {
                    NoiseBus.Emit(transform.position, toggleNoiseRadius, NoiseType.DoorOpen);
                }
            }
        }

        public void CutProgress(float delta)
        {
            if (!isActiveAndEnabled || !IsWelded || !(delta > 0f))
            {
                return;
            }

            WeldCutProgress = Mathf.Clamp01(WeldCutProgress + delta);
            if (WeldCutProgress >= 1f)
            {
                SetState(DoorState.Open);
            }
        }

        private void SetState(DoorState nextState)
        {
            state = nextState;
            ApplyBlockers();
            OnStateChanged?.Invoke(state);
        }

        private void ApplyBlockers()
        {
            if (blockingCollider != null)
            {
                blockingCollider.enabled = !IsOpen;
            }

            if (navMeshBlocker != null)
            {
                navMeshBlocker.enabled = onlyCarveNavMeshWhenWelded ? IsWelded : !IsOpen;
            }
        }
    }
}
