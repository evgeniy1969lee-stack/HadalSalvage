using Hadal.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Окно настроек: чувствительность мыши, FOV 65–100, инверсия Y, громкость Master/SFX/Ambience (подпись в дБ,
    /// усиление = слайдер²), качество тумана и теней, переназначение клавиш (<see cref="KeyRebindPanel"/>).
    /// Изменения применяются сразу (<see cref="GameSettingsApplier"/>), в PlayerPrefs пишутся при закрытии.
    /// Открывается из паузы (<see cref="PauseMenuUI"/>) или будущего главного меню; закрывается Esc / B / «Назад».
    /// </summary>
    public class SettingsMenuUI : MonoBehaviour, IMenuScreen
    {
        [SerializeField] int sortingOrder = 92;

        GameObject window;
        CanvasGroup group;
        Slider sensitivity, fov, master, sfx, ambience, fog, shadows;
        TMP_Text sensitivityValue, fovValue, masterValue, sfxValue, ambienceValue, fogValue, shadowsValue, status;
        Toggle invertY;
        KeyRebindPanel keys;
        bool refreshing;

        public bool IsOpen { get; private set; }
        public GameObject DefaultSelection => sensitivity != null ? sensitivity.gameObject : null;

        void Awake() => BuildUI();

        void OnDestroy()
        {
            keys?.Dispose();
            if (IsOpen) MenuStack.Remove(this);
        }

        public void Open()
        {
            if (IsOpen) return;
            MenuUIKit.EnsureEventSystem();
            IsOpen = true;
            window.SetActive(true);
            Refresh();
            status.text = "Изменения применяются сразу.";
            MenuStack.Push(this);
        }

        public void Close()
        {
            if (!IsOpen) return;
            keys.Cancel();
            GameSettings.Current.Save();
            IsOpen = false;
            window.SetActive(false);
            MenuStack.Remove(this);
        }

        public void OnBack()
        {
            if (keys.IsRebinding) return;
            Close();
        }

        public void SetInteractable(bool value)
        {
            group.interactable = value;
            group.blocksRaycasts = value;
        }

        void Update()
        {
            if (!IsOpen) return;
            keys.Tick();
            if (!keys.IsRebinding) MenuStack.KeepFocus(this);
        }

        // ------------------------------------------------------------------ значения

        void Refresh()
        {
            GameSettings s = GameSettings.Current;
            refreshing = true;
            sensitivity.SetValueWithoutNotify(s.MouseSensitivity);
            fov.SetValueWithoutNotify(s.Fov);
            invertY.SetIsOnWithoutNotify(s.InvertY);
            master.SetValueWithoutNotify(s.MasterVolume);
            sfx.SetValueWithoutNotify(s.SfxVolume);
            ambience.SetValueWithoutNotify(s.AmbienceVolume);
            fog.SetValueWithoutNotify(s.FogQuality);
            shadows.SetValueWithoutNotify(s.ShadowQuality);
            refreshing = false;
            RefreshLabels();
        }

        void RefreshLabels()
        {
            GameSettings s = GameSettings.Current;
            sensitivityValue.text = "×" + s.MouseSensitivity.ToString("0.00");
            fovValue.text = s.Fov.ToString("0") + "°";
            masterValue.text = GameSettingsApplier.VolumeLabel(s.MasterVolume);
            sfxValue.text = GameSettingsApplier.VolumeLabel(s.SfxVolume);
            ambienceValue.text = GameSettingsApplier.VolumeLabel(s.AmbienceVolume);
            fogValue.text = GraphicsQuality.FogLevels[s.FogQuality];
            shadowsValue.text = GraphicsQuality.ShadowLevels[s.ShadowQuality];
        }

        void OnValueChanged()
        {
            if (refreshing) return;
            GameSettings s = GameSettings.Current;
            s.MouseSensitivity = sensitivity.value;
            s.Fov = fov.value;
            s.InvertY = invertY.isOn;
            s.MasterVolume = master.value;
            s.SfxVolume = sfx.value;
            s.AmbienceVolume = ambience.value;
            s.FogQuality = Mathf.RoundToInt(fog.value);
            s.ShadowQuality = Mathf.RoundToInt(shadows.value);
            GameSettings.NotifyChanged();
            RefreshLabels();
        }

        void ResetDefaults()
        {
            GameSettings.Current.ResetToDefaults();
            GameSettings.NotifyChanged();
            Refresh();
            status.text = "Настройки сброшены (клавиши — отдельной кнопкой).";
        }

        // ------------------------------------------------------------------ вёрстка

        void BuildUI()
        {
            Canvas canvas = MenuUIKit.CreateCanvas(transform, "SettingsCanvas", sortingOrder);
            window = MenuUIKit.Fill(canvas.transform, "Dim", new Color(0f, 0.01f, 0.01f, 0.55f)).gameObject;
            group = window.AddComponent<CanvasGroup>();
            Image panel = MenuUIKit.CenteredPanel(window.transform, "Panel", new Vector2(1560f, 900f), MenuUIKit.Panel);

            var root = MenuUIKit.Column(panel.transform, "Root", 14f, new RectOffset(40, 40, 30, 30));
            InventoryUIKit.Stretch((RectTransform)root.transform, 0f);
            MenuUIKit.Text(root.transform, "НАСТРОЙКИ", 40, MenuUIKit.Phosphor);

            var columns = MenuUIKit.Row(root.transform, "Columns", 680f, 50f);
            columns.childAlignment = TextAnchor.UpperLeft;
            var left = MenuUIKit.Column(columns.transform, "Left", 12f);
            MenuUIKit.Size(left.gameObject, 700f, -1f);
            var right = MenuUIKit.Column(columns.transform, "Right", 12f);
            MenuUIKit.Size(right.gameObject, -1f, -1f, 1f);

            Header(left.transform, "УПРАВЛЕНИЕ");
            sensitivity = SliderRow(left.transform, "Чувствительность", GameSettings.MinSensitivity, GameSettings.MaxSensitivity, false, out sensitivityValue);
            fov = SliderRow(left.transform, "Поле зрения (FOV)", GameSettings.MinFov, GameSettings.MaxFov, true, out fovValue);
            var invRow = MenuUIKit.Row(left.transform, "InvertY", 40f);
            MenuUIKit.Text(invRow.transform, "Инверсия оси Y", 22, MenuUIKit.PhosphorDim, TextAnchor.MiddleLeft, 260f);
            invertY = MenuUIKit.Toggle(invRow.transform, 34f);
            invertY.onValueChanged.AddListener(_ => OnValueChanged());

            Header(left.transform, "ЗВУК");
            master = SliderRow(left.transform, "Общая громкость", 0f, 1f, false, out masterValue);
            sfx = SliderRow(left.transform, "Эффекты", 0f, 1f, false, out sfxValue);
            ambience = SliderRow(left.transform, "Окружение", 0f, 1f, false, out ambienceValue);

            Header(left.transform, "ГРАФИКА");
            fog = SliderRow(left.transform, "Качество тумана", 0f, GraphicsQuality.FogLevels.Length - 1, true, out fogValue);
            shadows = SliderRow(left.transform, "Качество теней", 0f, GraphicsQuality.ShadowLevels.Length - 1, true, out shadowsValue);

            Header(right.transform, "КЛАВИШИ (клавиатура)");
            keys = new KeyRebindPanel(right.transform, 560f, msg => status.text = msg);
            MenuUIKit.Button(right.transform, "Сбросить клавиши", -1f, 44f, () => keys.ResetAll(), 22);

            status = MenuUIKit.Text(root.transform, string.Empty, 20, MenuUIKit.Amber);
            var bottom = MenuUIKit.Row(root.transform, "Bottom", 56f, 24f);
            bottom.childAlignment = TextAnchor.MiddleCenter;
            MenuUIKit.Button(bottom.transform, "Назад", 300f, 56f, Close, 26);
            MenuUIKit.Button(bottom.transform, "По умолчанию", 300f, 56f, ResetDefaults, 26);
            MenuUIKit.Text(bottom.transform, "Esc / B — назад", 20, MenuUIKit.PhosphorDim, TextAnchor.MiddleRight);

            MenuUIKit.Scanlines(panel.transform, 0.08f);
            window.SetActive(false);
        }

        static void Header(Transform parent, string text) => MenuUIKit.Text(parent, text, 24, MenuUIKit.Amber);

        Slider SliderRow(Transform parent, string label, float min, float max, bool whole, out TMP_Text value)
        {
            var row = MenuUIKit.Row(parent, label, 40f);
            MenuUIKit.Text(row.transform, label, 22, MenuUIKit.PhosphorDim, TextAnchor.MiddleLeft, 260f);
            Slider s = MenuUIKit.Slider(row.transform, min, max, whole, 290f);
            value = MenuUIKit.Text(row.transform, string.Empty, 22, MenuUIKit.Phosphor, TextAnchor.MiddleRight, 120f);
            s.onValueChanged.AddListener(_ => OnValueChanged());
            return s;
        }
    }
}
