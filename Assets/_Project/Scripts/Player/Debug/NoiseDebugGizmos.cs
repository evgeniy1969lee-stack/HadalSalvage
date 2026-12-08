using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>Отладка: показывает шум из NoiseBus кольцами в Scene view (секунду) и пишет его в консоль.</summary>
    public class NoiseDebugGizmos : MonoBehaviour
    {
        struct Ping { public Vector3 position; public float radius; public NoiseType type; public float time; }

        [SerializeField] bool logToConsole = true;
        [SerializeField] float lifetime = 1f;

        readonly List<Ping> pings = new List<Ping>();

        void OnEnable() => NoiseBus.OnNoiseEmitted += OnNoise;
        void OnDisable() => NoiseBus.OnNoiseEmitted -= OnNoise;

        void OnNoise(NoiseEvent noise)
        {
            pings.Add(new Ping { position = noise.Position, radius = noise.Radius, type = noise.Type, time = Time.time });
            if (logToConsole) Debug.Log("[Hadal] Noise " + noise.Type + " r=" + noise.Radius.ToString("0.0") + " @ " + noise.Position);
        }

        void OnDrawGizmos()
        {
            pings.RemoveAll(p => Time.time - p.time > lifetime);
            foreach (Ping p in pings)
            {
                float t = (Time.time - p.time) / lifetime;
                Gizmos.color = new Color(1f, 0.6f, 0.1f, 1f - t);
                Gizmos.DrawWireSphere(p.position, p.radius * Mathf.Lerp(0.3f, 1f, t));
            }
        }
    }
}
