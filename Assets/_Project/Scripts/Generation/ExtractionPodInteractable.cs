using System;
using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Generation
{
    public sealed class ExtractionPodInteractable : MonoBehaviour, IInteractable
    {
        public enum ExtractionStatus
        {
            Ready,
            AlarmActive,
            Succeeded
        }

        private const float DurationSeconds = 20f;
        private const float AlarmIntervalSeconds = 3f;
        private const float AlarmRadius = 45f;

        [SerializeField] private string promptText = "Start extraction";

        private PlayerContext _requestingPlayer;
        private double _startedAt;
        private float _nextAlarmElapsed;

        public string PromptText => Status == ExtractionStatus.Ready ? promptText : string.Empty;
        public ExtractionStatus Status { get; private set; }
        public float RemainingSeconds { get; private set; }

        /// <summary>Raised once after the session is marked successfully evacuated.</summary>
        public event Action<PlayerContext> OnExtractionSucceeded;

        public bool CanInteract(PlayerContext ctx) =>
            isActiveAndEnabled && ctx != null && Status == ExtractionStatus.Ready;

        public void Interact(PlayerContext ctx)
        {
            if (!CanInteract(ctx))
            {
                return;
            }

            _requestingPlayer = ctx;
            _startedAt = Time.timeAsDouble;
            _nextAlarmElapsed = AlarmIntervalSeconds;
            RemainingSeconds = DurationSeconds;
            Status = ExtractionStatus.AlarmActive;
        }

        private void Update() => Advance(Time.timeAsDouble - _startedAt);

        private void Advance(double elapsed)
        {
            if (Status != ExtractionStatus.AlarmActive)
            {
                return;
            }

            RemainingSeconds = Mathf.Max(0f, DurationSeconds - (float)elapsed);
            while (_nextAlarmElapsed < DurationSeconds && elapsed >= _nextAlarmElapsed)
            {
                _nextAlarmElapsed += AlarmIntervalSeconds;
                NoiseBus.Emit(transform.position, AlarmRadius, NoiseType.Alarm);
                if (!isActiveAndEnabled)
                {
                    return;
                }
            }

            if (elapsed >= DurationSeconds)
            {
                Status = ExtractionStatus.Succeeded;
                PlayerContext player = _requestingPlayer;
                _requestingPlayer = null;
                OnExtractionSucceeded?.Invoke(player);
            }
        }
    }
}
