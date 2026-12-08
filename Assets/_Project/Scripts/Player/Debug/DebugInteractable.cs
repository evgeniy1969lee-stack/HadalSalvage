using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>Тестовая «кнопка» для песочницы: проверяет луч взаимодействия. В игру не идёт.</summary>
    public class DebugInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "Test Button";
        [SerializeField] Color flashColor = new Color(0.2f, 1f, 0.6f);

        int presses;
        Renderer cached;
        MaterialPropertyBlock block;

        public string PromptText => presses == 0 ? prompt : prompt + " (" + presses + ")";

        public bool CanInteract(PlayerContext ctx) => isActiveAndEnabled && ctx != null;

        public void Interact(PlayerContext ctx)
        {
            presses++;
            string who = ctx != null && ctx.PlayerObject != null ? ctx.PlayerObject.name : "unknown";
            Debug.Log("[Hadal] DebugInteractable '" + name + "' нажат: " + who + ", раз: " + presses);
            Flash();
        }

        void Flash()
        {
            if (cached == null) cached = GetComponentInChildren<Renderer>();
            if (cached == null) return;
            block ??= new MaterialPropertyBlock();
            cached.GetPropertyBlock(block);
            block.SetColor("_BaseColor", flashColor);
            cached.SetPropertyBlock(block);
            CancelInvoke(nameof(ResetColor));
            Invoke(nameof(ResetColor), 0.3f);
        }

        void ResetColor()
        {
            if (cached == null) return;
            cached.SetPropertyBlock(null);
        }
    }
}
