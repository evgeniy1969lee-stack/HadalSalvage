using System.Collections.Generic;
using UnityEngine;

namespace Hadal.Tools
{
    /// <summary>
    /// Экран наручного сонара: хранит до 8 целей, переводит их из мира в «вид сверху» относительно взгляда игрока
    /// и отдаёт материалу <c>Hadal/SonarScreen</c> (или Shader Graph с теми же свойствами).
    /// Цели — текстура 8×1 RGBAFloat: xy = позиция на экране (−1..1, вверх = вперёд), z = яркость 0..1, w = высота (−1..1).
    /// </summary>
    public class SonarScreenDisplay : MonoBehaviour
    {
        public const int MaxTargets = 8;

        static readonly int TargetsTexId = Shader.PropertyToID("_TargetsTex");
        static readonly int PowerId = Shader.PropertyToID("_Power");
        static readonly int PingProgressId = Shader.PropertyToID("_PingProgress");
        static readonly int RangeId = Shader.PropertyToID("_Range");

        [SerializeField] Renderer screen;
        [SerializeField, Tooltip("Откуда смотрим: обычно основная камера. Её горизонтальный курс = «вверх» на экране.")] Transform reference;
        [SerializeField] float passiveRange = 6f;
        [SerializeField, Tooltip("Как быстро шкала экрана переключается между пассивным и дальним режимом.")] float rangeLerp = 3.5f;
        [SerializeField] float pingRingTime = 1.6f;

        struct Slot { public Vector3 pos; public float born, life; public bool wave; }

        readonly Slot[] slots = new Slot[MaxTargets];
        readonly float[] slotDist = new float[MaxTargets];
        readonly Vector4[] texels = new Vector4[MaxTargets];
        Texture2D targetsTex;
        Material mat;
        float range, rangeTarget, holdUntil, pingStart = -100f, power;
        bool powered;
        Vector3 lastFlatForward = Vector3.forward;

        /// <summary>Идёт дальний пинг (пассивный скан в это время не затирает цели).</summary>
        public bool PingActive => Time.time < holdUntil;
        public float DisplayRange => range;

        void Awake()
        {
            if (reference == null && Camera.main != null) reference = Camera.main.transform;
            range = rangeTarget = passiveRange;
            targetsTex = new Texture2D(MaxTargets, 1, TextureFormat.RGBAFloat, false, true)
            {
                name = "SonarTargets", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            if (screen != null) { mat = screen.material; mat.SetTexture(TargetsTexId, targetsTex); }
            Push(0f);
        }

        void OnDestroy()
        {
            if (targetsTex != null) Destroy(targetsTex);
            if (mat != null) Destroy(mat);
        }

        public void SetPowered(bool on) => powered = on;

        /// <summary>Дальний пинг: шкала растёт до <paramref name="radius"/> на <paramref name="hold"/> секунд, бежит кольцо.</summary>
        public void StartPing(float radius, float hold)
        {
            rangeTarget = radius;
            holdUntil = Time.time + hold;
            pingStart = Time.time;
        }

        /// <summary>Заменяет цели. <paramref name="revealSpeed"/> &gt; 0 — цель вспыхивает, когда до неё «дойдёт» волна.</summary>
        public void SetTargets(List<Vector3> points, float lifetime, float revealSpeed)
        {
            System.Array.Clear(slots, 0, slots.Length);
            if (reference == null) return;
            Vector3 origin = reference.position;
            int used = 0;
            for (int i = 0; i < points.Count; i++)
            {
                float d = Vector3.Distance(points[i], origin);
                int slot = used < MaxTargets ? used++ : Farthest(d);
                if (slot < 0) continue;
                slotDist[slot] = d;
                slots[slot] = new Slot { pos = points[i], born = Time.time + (revealSpeed > 0f ? d / revealSpeed : 0f), life = lifetime, wave = revealSpeed > 0f };
            }
        }

        int Farthest(float candidate)
        {
            int worst = 0;
            for (int i = 1; i < MaxTargets; i++) if (slotDist[i] > slotDist[worst]) worst = i;
            return slotDist[worst] > candidate ? worst : -1;
        }

        void Update()
        {
            power = Mathf.MoveTowards(power, powered ? 1f : 0f, Time.deltaTime * (powered ? 4f : 7f));
            if (power <= 0.001f && !powered) { if (mat != null) mat.SetFloat(PowerId, 0f); return; }

            if (Time.time >= holdUntil) rangeTarget = passiveRange;
            range = Mathf.Lerp(range, rangeTarget, 1f - Mathf.Exp(-rangeLerp * Time.deltaTime));
            Push(power);
        }

        void Push(float powerNow)
        {
            if (mat == null) return;
            ComputeTexels();
            targetsTex.SetPixelData(texels, 0);
            targetsTex.Apply(false);
            float ping = (Time.time - pingStart) / pingRingTime;
            mat.SetFloat(PowerId, powerNow);
            mat.SetFloat(PingProgressId, ping);
            mat.SetFloat(RangeId, range);
        }

        void ComputeTexels()
        {
            if (reference == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(reference.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = lastFlatForward;
            fwd.Normalize();
            lastFlatForward = fwd;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 origin = reference.position;

            for (int i = 0; i < MaxTargets; i++)
            {
                Slot s = slots[i];
                float age = Time.time - s.born;
                if (s.life <= 0f || age < 0f || age >= s.life) { texels[i] = Vector4.zero; continue; }

                Vector3 d = s.pos - origin;
                float x = Vector3.Dot(d, right) / range;
                float y = Vector3.Dot(d, fwd) / range;
                float h = Mathf.Clamp(d.y / range, -1f, 1f);
                // Пинг: вспышка в момент прихода волны и плавное затухание. Пассив: ровное тусклое свечение без мерцания.
                float brightness = s.wave
                    ? Mathf.Min(1f, (1f - age / s.life) * (1f + 0.8f * Mathf.Exp(-age * 5f)))
                    : 0.6f * Mathf.Clamp01((s.life - age) / 0.25f);
                if (x * x + y * y > 1f) brightness = 0f;
                texels[i] = new Vector4(x, y, brightness, h);
            }
        }
    }
}
