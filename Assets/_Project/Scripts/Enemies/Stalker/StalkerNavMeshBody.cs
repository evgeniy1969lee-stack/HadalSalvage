using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Generation;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// <see cref="IStalkerBody"/> on a <see cref="NavMeshAgent"/>: synchronous complete-path moves, stuck detection,
    /// closed-door handling (probe along the steering direction, pause, open) and slow turning while stopped.
    /// </summary>
    public sealed class StalkerNavMeshBody : IStalkerBody
    {
        private const float SampleRadius = 2f;
        private const float ArriveTolerance = 0.25f;
        private const float StuckSeconds = 2f;
        private const float ProgressEpsilon = 0.1f;
        private const float WanderRadius = 12f;
        private const float ProbeHeight = 1f;

        private readonly NavMeshAgent _agent;
        private readonly Transform _transform;
        private readonly StalkerProfile _profile;
        private readonly NavMeshPath _path = new();
        private readonly StalkerDoorProbe _doorProbe;
        private readonly List<Vector3> _patrolPoints = new();

        private bool _hasRoute;
        private bool _hasFacing;
        private Quaternion _facing;
        private float _now;
        private float _bestRemaining;
        private float _progressDeadline;
        private int _lastPatrolIndex = -1;

        public StalkerNavMeshBody(NavMeshAgent agent, StalkerProfile profile)
        {
            _agent = agent;
            _transform = agent.transform;
            _profile = profile;
            _doorProbe = new StalkerDoorProbe(_transform);
        }

        public LayerMask DoorMask { get; set; } = ~0;
        public StalkerDoorOpener Doors { get; } = new();
        public Vector3 Position => _transform.position;
        public bool IsStuck => _hasRoute && !Doors.IsOpening && _now >= _progressDeadline;

        public bool HasArrived => !_hasRoute || !CanNavigate ||
                                  (!_agent.pathPending && (!_agent.hasPath ||
                                   _agent.remainingDistance <= Mathf.Max(_agent.stoppingDistance, ArriveTolerance)));

        private bool CanNavigate => _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;

        private NavMeshQueryFilter QueryFilter =>
            new() { agentTypeID = _agent.agentTypeID, areaMask = _agent.areaMask };

        public void SetPatrolPoints(IReadOnlyList<EnemySpawnPoint> points)
        {
            _patrolPoints.Clear();
            _lastPatrolIndex = -1;
            if (points == null) return;
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] != null) _patrolPoints.Add(points[i].transform.position);
            }
        }

        public void Tick(float now)
        {
            _now = now;
            if (!CanNavigate) return;
            IDoor ahead = _hasRoute && !Doors.IsOpening ? ProbeDoorAhead() : null;
            bool hold = Doors.Tick(now, ahead, _profile.tuning.doorOpenPauseSeconds);
            if (_hasRoute)
            {
                _agent.isStopped = hold;
                if (hold)
                {
                    _agent.velocity = Vector3.zero;
                    _progressDeadline = now + StuckSeconds;
                }
                else
                {
                    TrackProgress(now);
                }
            }

            if (_hasFacing)
            {
                float step = _profile.tuning.turnSpeedDegrees * Time.deltaTime;
                _transform.rotation = Quaternion.RotateTowards(_transform.rotation, _facing, step);
                _hasFacing = Quaternion.Angle(_transform.rotation, _facing) > 0.5f;
            }
        }

        public bool MoveTo(Vector3 destination, float speed)
        {
            if (!CanNavigate) return false;
            if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, SampleRadius, QueryFilter) ||
                !_agent.CalculatePath(hit.position, _path) || _path.status != NavMeshPathStatus.PathComplete ||
                !_agent.SetPath(_path))
            {
                return false;
            }

            _agent.speed = speed;
            _agent.isStopped = Doors.IsOpening;
            _hasRoute = true;
            _hasFacing = false;
            _bestRemaining = float.PositiveInfinity;
            _progressDeadline = _now + StuckSeconds;
            return true;
        }

        public void Stop()
        {
            _hasRoute = false;
            Doors.Cancel();
            if (!CanNavigate) return;
            _agent.ResetPath();
            _agent.isStopped = true;
        }

        public void TurnTowards(Vector3 point, bool instant)
        {
            Vector3 direction = point - _transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            Quaternion rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            if (instant)
            {
                _transform.rotation = rotation;
                _hasFacing = false;
                return;
            }

            _facing = rotation;
            _hasFacing = true;
        }

        public bool TryGetPatrolPoint(Vector3? farFrom, out Vector3 point)
        {
            int count = _patrolPoints.Count;
            if (count > 0)
            {
                // Plain patrol: one random point other than the last. Retreat: the farthest of a few random picks.
                int best = -1;
                float bestScore = float.NegativeInfinity;
                int tries = farFrom.HasValue ? 6 : 3;
                for (int t = 0; t < tries; t++)
                {
                    int index = Random.Range(0, count);
                    if (index == _lastPatrolIndex && count > 1) continue;
                    float score = farFrom.HasValue ? (_patrolPoints[index] - farFrom.Value).sqrMagnitude : 0f;
                    if (score > bestScore) { bestScore = score; best = index; }
                    if (!farFrom.HasValue) break;
                }

                if (best < 0) best = (_lastPatrolIndex + 1) % count;
                _lastPatrolIndex = best;
                point = _patrolPoints[best];
                return true;
            }

            Vector3 origin = _transform.position;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector2 circle = Random.insideUnitCircle * WanderRadius;
                Vector3 candidate = origin + new Vector3(circle.x, 0f, circle.y);
                if (farFrom.HasValue)
                {
                    Vector3 away = origin - farFrom.Value;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.01f && Vector3.Dot(candidate - origin, away) < 0f)
                    {
                        candidate = origin - (candidate - origin);
                    }
                }

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, QueryFilter))
                {
                    point = hit.position;
                    return true;
                }
            }

            point = origin;
            return false;
        }

        private void TrackProgress(float now)
        {
            if (_agent.pathPending) return;
            float remaining = _agent.remainingDistance;
            if (remaining < _bestRemaining - ProgressEpsilon)
            {
                _bestRemaining = remaining;
                _progressDeadline = now + StuckSeconds;
            }
        }

        private IDoor ProbeDoorAhead()
        {
            Vector3 direction = _agent.steeringTarget - _transform.position;
            direction.y = 0f;
            return _doorProbe.FindClosedDoor(_transform.position + Vector3.up * ProbeHeight, direction,
                _profile.tuning.doorProbeDistance, DoorMask);
        }
    }
}
