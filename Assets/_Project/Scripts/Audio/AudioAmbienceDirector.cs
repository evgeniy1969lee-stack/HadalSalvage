using System;
using Hadal.Visuals;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Hadal.Audio
{
    /// <summary>
    /// Режиссёр эмбиента бездны. Держит фоновую петлю и каждые 15–45 секунд проигрывает случайный 3D-звук
    /// (треск корпуса, пузыри, далёкий гул) в случайной точке вокруг слушателя. Один и тот же звук подряд не повторяется.
    /// Скрип корпуса дополнительно срабатывает в момент <see cref="StructuralStrain.OnStrain"/>, чтобы звук совпал с просадкой света.
    /// </summary>
    public class AudioAmbienceDirector : MonoBehaviour
    {
        [Serializable]
        public struct Cue
        {
            public string name;
            public string eventPath;
            [Min(0f), Tooltip("Относительная вероятность выбора.")] public float weight;
            [Tooltip("Расстояние от слушателя до звука, метры (от, до).")] public Vector2 distance;
            [Range(0f, 1f), Tooltip("1 — звук может быть выше и ниже игрока, 0 — только в горизонтальной плоскости.")] public float verticalSpread;
        }

        [SerializeField, Tooltip("Пауза между звуками, секунды (случайно в диапазоне).")] Vector2 interval = new Vector2(8f, 25f);
        [SerializeField, Tooltip("Первый звук после старта, секунды (случайно в диапазоне).")] Vector2 firstDelay = new Vector2(3f, 6f);
        [SerializeField, Tooltip("2D-петли фона: бездна и гул станции. Пустые строки пропускаются.")] string[] bedEvents = { AudioEvents.AbyssBed, AudioEvents.StationHum };
        [SerializeField] Cue[] cues =
        {
            new Cue { name = "Треск корпуса", eventPath = AudioEvents.HullCreak, weight = 3f, distance = new Vector2(5f, 20f), verticalSpread = 0.6f },
            new Cue { name = "Пузыри", eventPath = AudioEvents.Bubbles, weight = 2f, distance = new Vector2(4f, 14f), verticalSpread = 1f },
            new Cue { name = "Далёкий гул", eventPath = AudioEvents.DistantRumble, weight = 2f, distance = new Vector2(40f, 90f), verticalSpread = 0.3f },
            new Cue { name = "Стук металла", eventPath = AudioEvents.MetalKnock, weight = 2f, distance = new Vector2(8f, 35f), verticalSpread = 0.4f },
            new Cue { name = "Капли", eventPath = AudioEvents.Drips, weight = 2f, distance = new Vector2(2f, 9f), verticalSpread = 0.8f },
            new Cue { name = "Зов Левиафана", eventPath = AudioEvents.LeviathanCall, weight = 0.6f, distance = new Vector2(60f, 150f), verticalSpread = 0.3f },
        };
        [SerializeField, Tooltip("Играть треск корпуса вместе с StructuralStrain (провал света, толчок камеры).")] bool syncWithStructuralStrain = true;
        [SerializeField, Min(0f), Tooltip("После толчка корпуса следующий случайный звук не раньше, чем через столько секунд.")] float quietAfterStrain = 8f;

        IAudioService sound;
        IAudioEmitter[] beds;
        float next;
        int last = -1;

        void OnEnable()
        {
            sound = AudioService.Current;
            beds = new IAudioEmitter[bedEvents.Length];
            for (int i = 0; i < bedEvents.Length; i++)
            {
                if (string.IsNullOrEmpty(bedEvents[i])) continue;
                beds[i] = sound.CreateEmitter(bedEvents[i], null);
                beds[i].Start();
            }
            if (syncWithStructuralStrain) StructuralStrain.OnStrain += OnStrain;
            next = Time.time + Random.Range(firstDelay.x, firstDelay.y);
        }

        void OnDisable()
        {
            StructuralStrain.OnStrain -= OnStrain;
            if (beds != null) foreach (IAudioEmitter b in beds) b?.Dispose();
            beds = null;
        }

        void Update()
        {
            if (Time.time < next) return;
            int index = Pick();
            if (index >= 0) Play(index);
            ScheduleNext();
        }

        void ScheduleNext() => next = Time.time + Random.Range(interval.x, interval.y);

        void OnStrain(float duration)
        {
            if (cues.Length == 0) return;
            Play(0);
            next = Mathf.Max(next, Time.time + quietAfterStrain);
        }

        int Pick()
        {
            float sum = 0f;
            for (int i = 0; i < cues.Length; i++)
                if (i != last || cues.Length == 1) sum += cues[i].weight;
            if (sum <= 0f) return -1;

            float roll = Random.value * sum;
            for (int i = 0; i < cues.Length; i++)
            {
                if (i == last && cues.Length > 1) continue;
                roll -= cues[i].weight;
                if (roll <= 0f) return i;
            }
            return cues.Length - 1;
        }

        void Play(int index)
        {
            Transform listener = sound.Listener != null ? sound.Listener : (Camera.main != null ? Camera.main.transform : null);
            if (listener == null) return;   // игрок ещё не появился: пропускаем, следующий звук по таймеру

            Cue cue = cues[index];
            last = index;
            Vector3 dir = Random.onUnitSphere;
            dir.y *= cue.verticalSpread;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
            sound.PlayOneShot(cue.eventPath, listener.position + dir * Random.Range(cue.distance.x, cue.distance.y));
        }
    }
}
