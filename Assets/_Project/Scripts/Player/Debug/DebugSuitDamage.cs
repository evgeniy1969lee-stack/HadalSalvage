using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Player
{
    /// <summary>Отладка в песочнице: F9 «пробивает» скафандр (течь 0.6, трещины визора 0.5), чтобы проверить заплатку.</summary>
    public class DebugSuitDamage : MonoBehaviour
    {
        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.f9Key.wasPressedThisFrame) return;
            PlayerVitalsEvents.RaiseSuitLeakChanged(true);
            PlayerVitalsEvents.RaiseVisorDamageChanged(2);
        }
    }
}
