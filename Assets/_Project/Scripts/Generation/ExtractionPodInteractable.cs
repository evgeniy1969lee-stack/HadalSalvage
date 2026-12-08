using System;
using HadalSalvage.Core;
using HadalSalvage.Enemies;
using UnityEngine;

namespace HadalSalvage.Generation
{
    public sealed class ExtractionPodInteractable : MonoBehaviour, IInteractable
    {
        public enum ExtractionStatus
        {
            Ready,
            AlarmActive,
            Succeeded,
            Cancelled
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

        private void OnEnable()
        {
            PlayerVitalsEvents.OnPlayerDied += CancelExtraction;
            SonarProvider.RegisterTarget(this, SonarBlipType.Extraction);
        }

        private void OnDisable()
        {
            PlayerVitalsEvents.OnPlayerDied -= CancelExtraction;
            SonarProvider.UnregisterTarget(this);
            CancelExtraction();
        }

        private void CancelExtraction()
        {
            if (Status == ExtractionStatus.AlarmActive)
            {
                Status = ExtractionStatus.Cancelled;
                RemainingSeconds = 0f;
                _requestingPlayer = null;
            }
        }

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
                if (Status != ExtractionStatus.AlarmActive)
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
