using HadalSalvage.Core;
using Hadal.Player;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Окклюзия звука монстра (особенно радио Сталкера). Раз в <see cref="checkInterval"/> пускает луч от монстра к слушателю:
    /// закрытая <see cref="IDoor"/> и стены поднимают целевой <c>Occlusion</c> (0..1). Рост плавный (звук «зажимает»),
    /// спад быстрый: открыли дверь — звук бьёт в уши. Вешается на корень монстра; события и параметры — на его же эмиттере.
    /// </summary>
    public class EnemyAudioOcclusion : MonoBehaviour
    {
        [SerializeField, Tooltip("FMOD-событие, которое играет монстр. Должно иметь локальный параметр Occlusion.")] string eventPath = AudioEvents.StalkerRadio;
        [SerializeField, Tooltip("Запускать петлю при включении. Выключи, если звуком монстра рулит AI Dev 1 (StartLoop / StopLoop).")] bool autoStart = true;
        [SerializeField, Tooltip("Откуда пускать луч (источник звука), относительно монстра.")] Vector3 sourceOffset = new Vector3(0f, 1.2f, 0f);
        [SerializeField] LayerMask occluders = ~0;
        [SerializeField, Min(0.02f)] float checkInterval = 0.1f;
        [SerializeField, Min(1f), Tooltip("Дальше этого расстояния луч не пускаем (звук и так не слышен).")] float maxDistance = 70f;

        [Header("Сколько глушит преграда")]
        [SerializeField, Range(0f, 1f), Tooltip("Закрытая дверь: толстый металл.")] float doorOcclusion = 0.85f;
        [SerializeField, Range(0f, 1f), Tooltip("Любая другая стена или предмет на пути (складывается, максимум 1).")] float wallOcclusion = 0.7f;

        [Header("Скорость, единиц Occlusion в секунду")]
        [SerializeField, Min(0.1f), Tooltip("Звук зажимается плавно.")] float closeSpeed = 2.5f;
        [SerializeField, Min(0.1f), Tooltip("Дверь открыли — звук прорывается почти мгновенно.")] float openSpeed = 12f;

        const int BufferSize = 16;
        static readonly RaycastHit[] hits = new RaycastHit[BufferSize];
        readonly IDoor[] seenDoors = new IDoor[4];

        IAudioService sound;
        IAudioEmitter emitter;
        Transform playerRoot;
        float nextCheck;
        float sent = -1f;

        /// <summary>Сглаженное значение, уходящее в FMOD.</summary>
        public float Occlusion { get; private set; }
        /// <summary>Значение, к которому стремится Occlusion по последнему лучу.</summary>
        public float TargetOcclusion { get; private set; }

        void OnEnable()
        {
            sound = AudioService.Current;
            if (autoStart) StartLoop();
        }

        void OnDisable() => StopLoop();

        public void StartLoop()
        {
            if (emitter == null) emitter = sound.CreateEmitter(eventPath, transform);
            sent = -1f;
            Push();
            emitter.Start();
        }

        public void StopLoop()
        {
            emitter?.Dispose();
            emitter = null;
        }

        void Update()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + checkInterval;
                TargetOcclusion = MeasureOcclusion();
            }
            float speed = TargetOcclusion > Occlusion ? closeSpeed : openSpeed;
            Occlusion = Mathf.MoveTowards(Occlusion, TargetOcclusion, speed * Time.deltaTime);
            Push();
        }

        void Push()
        {
            if (emitter == null) return;
            if (Occlusion == sent || (Mathf.Abs(Occlusion - sent) < 0.002f && Occlusion != 0f && Occlusion != 1f)) return;
            sent = Occlusion;
            emitter.SetParameter(AudioParams.Occlusion, Occlusion);
        }

        float MeasureOcclusion()
        {
            Transform listener = sound.Listener != null ? sound.Listener : (Camera.main != null ? Camera.main.transform : null);
            if (listener == null) return 0f;

            if (playerRoot == null || !listener.IsChildOf(playerRoot))
            {
                UnderwaterPlayerController p = listener.GetComponentInParent<UnderwaterPlayerController>();
                playerRoot = p != null ? p.transform : listener.root;
            }

            Vector3 from = transform.position + sourceOffset;
            Vector3 toListener = listener.position - from;
            float distance = toListener.magnitude;
            if (distance > maxDistance || distance < 0.1f) return 0f;

            int count = Physics.RaycastNonAlloc(from, toListener / distance, hits, distance, occluders, QueryTriggerInteraction.Ignore);
            float total = 0f;
            int doors = 0;
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c.transform.IsChildOf(transform) || c.transform.IsChildOf(playerRoot)) continue;   // сам монстр и игрок не глушат

                IDoor door = c.GetComponentInParent<IDoor>();
                if (door != null)
                {
                    if (door.IsOpen || IsSeen(door, doors)) continue;   // открытая дверь пропускает звук; одну дверь считаем один раз
                    if (doors < seenDoors.Length) seenDoors[doors++] = door;
                    total += doorOcclusion;
                }
                else
                {
                    total += wallOcclusion;
                }
                if (total >= 1f) return 1f;
            }
            return total;
        }

        bool IsSeen(IDoor door, int count)
        {
            for (int i = 0; i < count; i++)
                if (ReferenceEquals(seenDoors[i], door)) return true;
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Transform l = sound != null ? sound.Listener : null;
            if (l == null) return;
            Gizmos.color = Color.Lerp(Color.green, Color.red, Occlusion);
            Gizmos.DrawLine(transform.position + sourceOffset, l.position);
        }
    }
}
