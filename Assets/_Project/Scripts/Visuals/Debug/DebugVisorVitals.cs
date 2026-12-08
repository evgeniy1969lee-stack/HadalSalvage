using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Visuals.Debugging
{
    /// <summary>
    /// Отладка визора, пока нет PlayerVitals напарника: F10 — ещё удар по стеклу (после третьего — снова целое),
    /// F11 — слив кислорода до нуля / возврат, F12 — брызги на стекло. Шлёт те же события, что и PlayerVitals.
    /// </summary>
    public class DebugVisorVitals : MonoBehaviour
    {
        [SerializeField] float drainSeconds = 25f;

        SuitVisorController visor;
        bool draining;
        float oxygen = 1f;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (visor == null) visor = FindFirstObjectByType<SuitVisorController>();

            if (kb.f10Key.wasPressedThisFrame)
            {
                int next = ((visor != null ? visor.CrackHits : 0) + 1) % 4;
                PlayerVitalsEvents.RaiseVisorDamageChanged(next);
            }
            if (kb.f11Key.wasPressedThisFrame) draining = !draining;
            if (kb.f12Key.wasPressedThisFrame && visor != null) visor.AddSplash(1f);

            float target = draining ? 0f : 1f;
            if (Mathf.Approximately(oxygen, target)) return;
            oxygen = Mathf.MoveTowards(oxygen, target, Time.deltaTime / drainSeconds * (draining ? 1f : 4f));
            PlayerVitalsEvents.RaiseOxygenChanged(oxygen);
        }
    }
}
