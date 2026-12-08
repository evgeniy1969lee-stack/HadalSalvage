using Hadal.Tools;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Подсказка и полоса прогресса ремкомплекта под перекрестием, пока выбрана заплатка. Строится из кода внутри
    /// своего объекта. Временный HUD: заменится HUD визора (Задача 6).
    /// </summary>
    public class SuitPatchHUD : MonoBehaviour
    {
        const float BarWidth = 260f;

        [SerializeField] SuitPatchTool tool;

        TMP_Text label;
        Image barBack, barFill;

        void Awake()
        {
            var rt = (RectTransform)transform;
            label = InventoryUIKit.Label(rt, "PatchLabel", 24, TextAnchor.MiddleCenter, new Color(0.75f, 0.95f, 1f, 0.9f), Vector2.zero, new Vector2(900f, 36f));
            Center(label.rectTransform, new Vector2(0f, -120f));
            barBack = InventoryUIKit.Box(rt, "PatchBarBack", new Color(0f, 0.05f, 0.07f, 0.7f), Vector2.zero, new Vector2(BarWidth, 8f));
            Center(barBack.rectTransform, new Vector2(0f, -150f));
            barFill = InventoryUIKit.Box(barBack.transform, "PatchBarFill", new Color(0.35f, 1f, 0.75f, 0.95f), Vector2.zero, new Vector2(0f, 8f));
            SetVisible(false);
        }

        void Update()
        {
            if (tool == null || !tool.IsSelected) { SetVisible(false); return; }
            SetVisible(true);
            switch (tool.State)
            {
                case PatchState.Applying: label.text = "Наложение заплатки…  не отпускай"; break;
                case PatchState.NoDamage: label.text = "Скафандр цел: течи и трещин нет"; break;
                case PatchState.NoPatches: label.text = "Заплаток нет"; break;
                default: label.text = $"[ЛКМ / RT] удерживай {tool.HoldSeconds:0} с — залатать течь и трещины   (заплаток: {tool.PatchesLeft})"; break;
            }
            barFill.rectTransform.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(tool.Progress), 8f);
            barBack.enabled = tool.State == PatchState.Applying;
            barFill.enabled = barBack.enabled;
        }

        void SetVisible(bool on)
        {
            label.enabled = on; barBack.enabled = on; barFill.enabled = on;
        }

        static void Center(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
        }
    }
}
