using Hadal.Core;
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

        public void Interact(GameObject interactor)
        {
            presses++;
            Debug.Log("[Hadal] DebugInteractable '" + name + "' нажат: " + interactor.name + ", раз: " + presses);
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
