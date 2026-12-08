using Hadal.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Подсказка «[E] текст» под перекрестием. В префабе стоит старый UI.Text (его ставит CreatePlayerRig); при старте он
    /// подменяется чётким TextMeshPro с теми же размерами, цветом и выравниванием, а старый выключается.
    /// </summary>
    public class InteractionPromptHUD : MonoBehaviour
    {
        [SerializeField] PlayerInteractionRaycaster source;
        [SerializeField] PlayerInputReader input;
        [SerializeField] Text label;

        TMP_Text tmp;

        void Awake()
        {
            if (label == null) return;
            var rt = InventoryUIKit.Node(label.transform.parent, "PromptTMP");
            var src = label.rectTransform;
            rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
            rt.anchoredPosition = src.anchoredPosition; rt.sizeDelta = src.sizeDelta;
            tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = label.fontSize;
            tmp.color = label.color;
            tmp.alignment = InventoryUIKit.Align(label.alignment);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            label.enabled = false;
        }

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
            if (tmp == null) return;
            bool show = !string.IsNullOrEmpty(prompt);
            tmp.enabled = show;
            if (!show) return;
            string key = input != null ? input.InteractKeyLabel : "E";
            tmp.text = "[" + key + "]  " + prompt;
        }
    }
}
