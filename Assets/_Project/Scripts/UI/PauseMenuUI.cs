using Hadal.Audio;
using Hadal.Core;
using Hadal.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Пауза: Esc (геймпад Start) открывает, Esc / B / «Продолжить» закрывает. Заодно единственный «диспетчер» Esc:
    /// если открыто меню (настройки, терминал) — Esc закрывает верхний экран стека, а пауза не открывается.
    /// Пока пауза открыта: Time.timeScale = 0, шины SFX и Ambience FMOD на паузе (шина UI звучит), игровой ввод выключен.
    /// Не открывается поверх рюкзака (там Esc закрывает рюкзак), в шкафчике и после смерти.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour, IMenuScreen
    {
        [SerializeField] SettingsMenuUI settings;
        [SerializeField] int sortingOrder = 90;

        GameObject window;
        CanvasGroup group;
        Button resume;
        InputAction pause, back;
        float savedTimeScale = 1f;
        int inventoryClosedFrame = -1;
        bool inventoryOpen, dead;

        public bool IsOpen { get; private set; }
        public GameObject DefaultSelection => resume != null ? resume.gameObject : null;

        void Awake()
        {
            if (settings == null) settings = GetComponent<SettingsMenuUI>();
            if (settings == null) settings = gameObject.AddComponent<SettingsMenuUI>();
            pause = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");
            back = new InputAction("MenuBack", InputActionType.Button, "<Gamepad>/buttonEast");
            BuildUI();
        }

        void OnEnable()
        {
            pause.Enable(); back.Enable();
            InventoryScreenUI.OpenChanged += OnInventory;
            PlayerVitalsEvents.OnPlayerDied += OnDied;
        }

        void OnDisable()
        {
            pause.Disable(); back.Disable();
            InventoryScreenUI.OpenChanged -= OnInventory;
            PlayerVitalsEvents.OnPlayerDied -= OnDied;
            if (IsOpen) Close();
        }

        void OnDestroy() { pause?.Dispose(); back?.Dispose(); }

        void OnInventory(bool open)
        {
            inventoryOpen = open;
            if (!open) inventoryClosedFrame = Time.frameCount;
        }

        void OnDied() => dead = true;

        void Update()
        {
            bool pressed = pause.WasPressedThisFrame();
            if ((pressed || back.WasPressedThisFrame()) && MenuStack.TryBack()) return;
            if (pressed && CanOpen()) Open();
            if (IsOpen) MenuStack.KeepFocus(this);
        }

        bool CanOpen() =>
            !IsOpen && MenuStack.Count == 0 && !MenuStack.BackBlocked && !dead && !inventoryOpen && !LockerHidable.PlayerIsHidden
            && MenuStack.LastChangeFrame != Time.frameCount && inventoryClosedFrame != Time.frameCount;

        public void Open()
        {
            if (IsOpen) return;
            MenuUIKit.EnsureEventSystem();
            IsOpen = true;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SetWorldAudioPaused(true);
            window.SetActive(true);
            MenuStack.Push(this);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (settings != null && settings.IsOpen) settings.Close();
            IsOpen = false;
            window.SetActive(false);
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            SetWorldAudioPaused(false);
            MenuStack.Remove(this);
        }

        public void OnBack() => Close();

        public void SetInteractable(bool value)
        {
            group.interactable = value;
            group.blocksRaycasts = value;
            group.alpha = value ? 1f : 0.35f;   // под настройками пауза тускнеет, но видна
        }

        static void SetWorldAudioPaused(bool paused)
        {
            IAudioService audio = AudioService.Current;
            audio.SetBusPaused(AudioBuses.Sfx, paused);
            audio.SetBusPaused(AudioBuses.Ambience, paused);
            // Шина Music появится в банках, когда в неё пойдёт первое событие музыки; тогда добавить сюда.
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void BuildUI()
        {
            Canvas canvas = MenuUIKit.CreateCanvas(transform, "PauseCanvas", sortingOrder);
            window = MenuUIKit.Fill(canvas.transform, "Dim", new Color(0f, 0.015f, 0.02f, 0.7f)).gameObject;
            group = window.AddComponent<CanvasGroup>();
            Image panel = MenuUIKit.CenteredPanel(window.transform, "Panel", new Vector2(560f, 520f), MenuUIKit.Panel);

            var col = MenuUIKit.Column(panel.transform, "Buttons", 18f, new RectOffset(60, 60, 44, 40));
            InventoryUIKit.Stretch((RectTransform)col.transform, 0f);
            col.childAlignment = TextAnchor.UpperCenter;
            MenuUIKit.Text(col.transform, "ПАУЗА", 44, MenuUIKit.Phosphor, TextAnchor.MiddleCenter);
            MenuUIKit.Text(col.transform, "давление стабильно · таймер остановлен", 18, MenuUIKit.PhosphorDim, TextAnchor.MiddleCenter);
            resume = MenuUIKit.Button(col.transform, "Продолжить", -1f, 64f, Close, 28);
            MenuUIKit.Button(col.transform, "Настройки", -1f, 64f, () => settings.Open(), 28);
            MenuUIKit.Button(col.transform, "Выйти из игры", -1f, 64f, Quit, 28);
            MenuUIKit.Text(col.transform, "Esc / Start — продолжить", 18, MenuUIKit.PhosphorDim, TextAnchor.MiddleCenter);

            MenuUIKit.Scanlines(panel.transform, 0.08f);
            window.SetActive(false);
        }
    }
}
