using Hadal.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Временная подсказка «[E] текст» под перекрестием. Простой uGUI (TMP Essentials не импортированы).
    /// Заменится HUD визора (Задача 6).
    /// </summary>
    public class InteractionPromptHUD : MonoBehaviour
    {
        [SerializeField] PlayerInteractionRaycaster source;
        [SerializeField] PlayerInputReader input;
        [SerializeField] Text label;

        void OnEnable()
        {
            if (source != null) source.FocusChanged += OnFocusChanged;
            OnFocusChanged(source != null ? source.CurrentPrompt : null);
        }

        void OnDisable()
        {
            if (source != null) source.FocusChanged -= OnFocusChanged;
        }

        void OnFocusChanged(string prompt)
        {
            if (label == null) return;
            bool show = !string.IsNullOrEmpty(prompt);
            label.enabled = show;
            if (!show) return;
            string key = input != null ? input.InteractKeyLabel : "E";
            label.text = "[" + key + "]  " + prompt;
        }
    }
}
