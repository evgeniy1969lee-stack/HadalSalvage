using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Player
{
    /// <summary>
    /// Единственная точка чтения ввода игрока (New Input System). Действия собираются в коде, чтобы не зависеть
    /// от общего .inputactions вне наших папок. Клавиатура + мышь и геймпад (Steam Deck).
    /// Раскладка: WASD, мышь, Space/C вверх-вниз, Shift бег/рывок, Ctrl задержка дыхания, B ботинки, E взаимодействие.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] bool lockCursor = true;

        bool cursorFree;
        InputActionMap map;
        InputAction move, mouseLook, stickLook, vertical, sprint, holdBreath, toggleBoots, interact;

        /// <summary>Карта действий игрока (клавиши переназначаются через <see cref="InputRebindRegistry"/>).</summary>
        public InputActionMap Map => map;

        public bool InputEnabled { get; private set; } = true;

        public Vector2 Move => InputEnabled ? move.ReadValue<Vector2>() : Vector2.zero;
        public float Vertical => InputEnabled ? vertical.ReadValue<float>() : 0f;
        /// <summary>Сырая дельта мыши в пикселях за кадр.</summary>
        public Vector2 MouseDelta => InputEnabled ? mouseLook.ReadValue<Vector2>() : Vector2.zero;
        /// <summary>Правый стик, -1..1.</summary>
        public Vector2 StickLook => InputEnabled ? stickLook.ReadValue<Vector2>() : Vector2.zero;
        public bool SprintHeld => InputEnabled && sprint.IsPressed();
        public bool SprintPressed => InputEnabled && sprint.WasPressedThisFrame();
        public bool HoldBreathHeld => InputEnabled && holdBreath.IsPressed();
        public bool BootsTogglePressed => InputEnabled && toggleBoots.WasPressedThisFrame();
        public bool InteractPressed => InputEnabled && interact.WasPressedThisFrame();

        /// <summary>Читаемое имя клавиши взаимодействия для подсказки на HUD.</summary>
        /// <remarks>Латиницей и без учёта раскладки ОС (на русской GetBindingDisplayString дал бы «У» вместо E).</remarks>
        public string InteractKeyLabel =>
            InputControlPath.ToHumanReadableString(interact.bindings[0].effectivePath, InputControlPath.HumanReadableStringOptions.OmitDevice);

        void Awake()
        {
            BuildActions();
            // Переназначение в меню настроек; сохранённая раскладка накладывается тут же.
            InputRebindRegistry.Register(move, "Движение", "вперёд", "назад", "влево", "вправо");
            InputRebindRegistry.Register(vertical, "Всплыть / погрузиться", "погрузиться", "всплыть");
            InputRebindRegistry.Register(sprint, "Рывок");
            InputRebindRegistry.Register(holdBreath, "Задержать дыхание");
            InputRebindRegistry.Register(toggleBoots, "Магнитные ботинки");
            InputRebindRegistry.Register(interact, "Взаимодействие");
        }

        void OnEnable()
        {
            map.Enable();
            SetCursorLocked(lockCursor);
        }

        void OnDisable()
        {
            map.Disable();
            SetCursorLocked(false);
        }

        void OnDestroy()
        {
            if (map == null) return;
            foreach (InputAction a in map.actions) InputRebindRegistry.Unregister(a);
            map.Dispose();
        }

        void Update()
        {
            if (!lockCursor || cursorFree) return;
            // Esc отпускает курсор (в редакторе это делает и сам Unity), клик мышью возвращает захват.
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) SetCursorLocked(true);
        }

        /// <summary>Выключает весь игровой ввод (меню, терминал, смерть).</summary>
        public void SetInputEnabled(bool enabled) => InputEnabled = enabled;

        /// <summary>
        /// Отдаёт курсор интерфейсу (рюкзак, терминал): он виден и свободен, клик его не захватывает обратно.
        /// false возвращает захват курсора.
        /// </summary>
        public void SetCursorFree(bool free)
        {
            cursorFree = free;
            if (lockCursor) SetCursorLocked(!free);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void BuildActions()
        {
            map = new InputActionMap("Player");

            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            mouseLook = map.AddAction("MouseLook", InputActionType.Value, "<Mouse>/delta");
            stickLook = map.AddAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick");

            vertical = map.AddAction("Vertical", InputActionType.Value);
            vertical.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/c").With("Positive", "<Keyboard>/space");
            vertical.AddCompositeBinding("1DAxis")
                .With("Negative", "<Gamepad>/buttonEast").With("Positive", "<Gamepad>/rightShoulder");

            sprint = map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            sprint.AddBinding("<Gamepad>/leftStickPress");

            holdBreath = map.AddAction("HoldBreath", InputActionType.Button, "<Keyboard>/leftCtrl");
            holdBreath.AddBinding("<Gamepad>/leftShoulder");

            toggleBoots = map.AddAction("ToggleBoots", InputActionType.Button, "<Keyboard>/b");
            toggleBoots.AddBinding("<Gamepad>/buttonNorth");

            interact = map.AddAction("Interact", InputActionType.Button, "<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonWest");
        }
    }
}
