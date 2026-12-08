using System.Collections.Generic;
using Hadal.Audio;
using HadalSalvage.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Настенный ЭЛТ-монитор подлодки-хаба. Вешается на объект монитора с коллайдером: по E (<see cref="IInteractable"/>)
    /// открывает экран с вкладками «Контракты», «Магазин и Страховка», «Апгрейды», «Сектор и Спуск». Все данные и действия —
    /// из <see cref="ISubmarineEconomy"/> (SubmarineEconomyService Dev 1); терминал только рисует и перерисовывается по Changed.
    /// Q/E (LB/RB) — вкладки, A/клик по строке — действие, Esc/B — выход (через <see cref="MenuStack"/>).
    /// </summary>
    public class SubmarineTerminalUI : MonoBehaviour, IInteractable, IMenuScreen
    {
        static readonly string[] TabNames = { "КОНТРАКТЫ", "МАГАЗИН И СТРАХОВКА", "АПГРЕЙДЫ", "СЕКТОР И СПУСК" };

        [SerializeField, Tooltip("Компонент с ISubmarineEconomy. Пусто — найдётся в сцене сам.")] MonoBehaviour economySource;
        [SerializeField] string vesselName = "ТРИТОН-7";
        [SerializeField] int sortingOrder = 85;

        ISubmarineEconomy economy;
        GameObject window;
        CanvasGroup group, screenGroup;
        TMP_Text credits, status, hint;
        readonly List<TMP_Text> tabLabels = new List<TMP_Text>();
        readonly List<Button> tabButtons = new List<Button>();
        TerminalEntryList list;
        Button dive;
        InputAction prevTab, nextTab;
        int tab, openedFrame;
        bool dirty;

        public bool IsOpen { get; private set; }
        public string PromptText => "Терминал подлодки";
        public GameObject DefaultSelection => list?.First != null ? list.First.gameObject : tabButtons[tab].gameObject;

        void Awake()
        {
            prevTab = new InputAction("TerminalPrevTab", InputActionType.Button, "<Keyboard>/q");
            prevTab.AddBinding("<Gamepad>/leftShoulder");
            nextTab = new InputAction("TerminalNextTab", InputActionType.Button, "<Keyboard>/e");
            nextTab.AddBinding("<Gamepad>/rightShoulder");
            BuildUI();
        }

        void OnEnable() { prevTab.Enable(); nextTab.Enable(); }
        void OnDisable() { prevTab.Disable(); nextTab.Disable(); if (IsOpen) Close(); }

        void OnDestroy()
        {
            Bind(null);
            prevTab?.Dispose(); nextTab?.Dispose();
        }

        /// <summary>Подключить экономику явно (иначе ищется при первом открытии).</summary>
        public void Bind(ISubmarineEconomy source)
        {
            if (economy != null) economy.Changed -= MarkDirty;
            economy = source;
            if (economy != null) economy.Changed += MarkDirty;
            dirty = true;
        }

        void MarkDirty() => dirty = true;

        public bool CanInteract(PlayerContext ctx) => isActiveAndEnabled && !IsOpen && MenuStack.Count == 0;

        public void Interact(PlayerContext ctx) => Open();

        public void Open()
        {
            if (IsOpen || MenuStack.Count > 0) return;
            if (economy == null) Bind(economySource as ISubmarineEconomy ?? FindEconomy());
            MenuUIKit.EnsureEventSystem();
            IsOpen = true;
            openedFrame = Time.frameCount;
            window.SetActive(true);
            SetStatus(economy == null ? "НЕТ СВЯЗИ С СЕРВЕРОМ ЭКОНОМИКИ (ISubmarineEconomy не найден)." : "Связь установлена.", economy == null);
            Render();
            MenuStack.Push(this);
            AudioService.Current.PlayOneShot(AudioEvents.InventoryOpen, transform.position);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            window.SetActive(false);
            MenuStack.Remove(this);
            AudioService.Current.PlayOneShot(AudioEvents.InventoryClose, transform.position);
        }

        public void OnBack() => Close();

        public void SetInteractable(bool value) { group.interactable = value; group.blocksRaycasts = value; }

        static ISubmarineEconomy FindEconomy()
        {
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is ISubmarineEconomy e) return e;
            return null;
        }

        void Update()
        {
            if (!IsOpen) return;
            // Мерцание люминофора: почти незаметная «дрожь» яркости, в реальном времени (пауза её не замораживает).
            float t = Time.unscaledTime;
            screenGroup.alpha = 0.965f + 0.035f * Mathf.PerlinNoise(t * 7f, 0.3f);

            if (Time.frameCount != openedFrame && MenuStack.Top == (IMenuScreen)this)
            {
                if (prevTab.WasPressedThisFrame()) SelectTab(tab - 1);
                else if (nextTab.WasPressedThisFrame()) SelectTab(tab + 1);
            }
            if (dirty) Render();
            list.Tick();
            MenuStack.KeepFocus(this);
        }

        void SelectTab(int index)
        {
            tab = (index + TabNames.Length) % TabNames.Length;
            dirty = true;
            Render();
            list.ScrollToTop();
            MenuStack.Focus(this);
        }

        void Render()
        {
            dirty = false;
            for (int i = 0; i < tabLabels.Count; i++)
            {
                tabLabels[i].text = i == tab ? "[ " + TabNames[i] + " ]" : TabNames[i];
                tabLabels[i].color = i == tab ? MenuUIKit.Amber : MenuUIKit.PhosphorDim;
            }
            credits.text = economy != null ? "СЧЁТ: " + TerminalEntryList.Money(economy.Credits) + " кр" : "СЧЁТ: ---";
            list.Begin();
            dive.gameObject.SetActive(tab == 3);
            if (economy != null)
            {
                switch (tab)
                {
                    case 0: Fill(economy.Contracts, "[ ПРИНЯТ ]", "Принять контракт", true, economy.AcceptContract); break;
                    case 1:
                        list.AddHeader("СНАРЯЖЕНИЕ");
                        Fill(economy.ShopItems, "КУПЛЕНО", "Купить", false, economy.BuyItem);
                        list.AddHeader("СТРАХОВКА СНАРЯЖЕНИЯ — возврат части потерь при гибели");
                        Fill(economy.InsurancePlans, "[ ДЕЙСТВУЕТ ]", "Оформить", false, economy.BuyInsurance);
                        break;
                    case 2: Fill(economy.Upgrades, "УСТАНОВЛЕНО", "Улучшить", false, economy.BuyUpgrade); break;
                    case 3:
                        Fill(economy.Sectors, "[ ВЫБРАН ]", "Выбрать сектор", false, economy.SelectSector);
                        bool can = economy.CanDive(out string reason);
                        dive.interactable = can;
                        hint.text = can ? "Шлюз готов. Проверьте снаряжение перед спуском." : "Спуск невозможен: " + reason;
                        break;
                }
            }
            if (tab != 3) hint.text = "Q / E (LB / RB) — вкладки     A / клик — выбрать     Esc / B — выход";
            list.End();
        }

        void Fill(IReadOnlyList<EconomyEntry> entries, string activeText, string actionText, bool reward, EntryAction act)
        {
            if (entries == null) return;
            for (int i = 0; i < entries.Count; i++)
            {
                EconomyEntry e = entries[i];
                bool affordable = reward || e.Cost <= economy.Credits;
                string price = e.State == EconomyEntryState.Maxed || e.Cost <= 0 ? string.Empty : (reward ? "+" : "") + TerminalEntryList.Money(e.Cost) + " кр";
                string state; Color color;
                switch (e.State)
                {
                    case EconomyEntryState.Active: state = activeText; color = MenuUIKit.Phosphor; break;
                    case EconomyEntryState.Locked: state = "ЗАКРЫТО"; color = MenuUIKit.Alarm; break;
                    case EconomyEntryState.Maxed: state = "МАКСИМУМ"; color = MenuUIKit.PhosphorDim; break;
                    default:
                        state = affordable ? actionText : "НЕ ХВАТАЕТ КРЕДИТОВ";
                        color = affordable ? MenuUIKit.PhosphorDim : MenuUIKit.Amber;
                        break;
                }
                if (!string.IsNullOrEmpty(e.Note)) state += "  ·  " + e.Note;
                string id = e.Id;
                list.AddEntry(e, price, affordable, state, color, () => Execute(act, id));
            }
        }

        void Execute(EntryAction act, string id)
        {
            if (economy == null) return;
            bool ok = act(id, out string message);
            SetStatus(string.IsNullOrEmpty(message) ? (ok ? "Готово." : "Отказано.") : message, !ok);
            dirty = true;
        }

        void Dive()
        {
            string reason = "нет связи с сервером экономики";
            if (economy == null || !economy.CanDive(out reason)) { SetStatus("Спуск невозможен: " + reason, true); return; }
            Close();
            economy.Dive();
        }

        void SetStatus(string text, bool error)
        {
            status.text = "> " + text;
            status.color = error ? MenuUIKit.Alarm : MenuUIKit.Phosphor;
        }

        void BuildUI()
        {
            Canvas canvas = MenuUIKit.CreateCanvas(transform, "TerminalCanvas", sortingOrder);
            window = MenuUIKit.Fill(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.8f)).gameObject;
            group = window.AddComponent<CanvasGroup>();
            Image bezel = MenuUIKit.CenteredPanel(window.transform, "Bezel", new Vector2(1680f, 980f), new Color(0.13f, 0.11f, 0.07f, 1f));
            Image screen = MenuUIKit.Fill(bezel.transform, "Screen", new Color(0.005f, 0.035f, 0.022f, 1f), 30f);
            screenGroup = screen.gameObject.AddComponent<CanvasGroup>();

            var root = MenuUIKit.Column(screen.transform, "Root", 12f, new RectOffset(36, 36, 24, 24));
            InventoryUIKit.Stretch((RectTransform)root.transform, 0f);
            var top = MenuUIKit.Row(root.transform, "Header", 44f);
            MenuUIKit.Text(top.transform, vesselName + " // ТЕРМИНАЛ ЭКИПАЖА", 30, MenuUIKit.Phosphor);
            credits = MenuUIKit.Text(top.transform, string.Empty, 30, MenuUIKit.Amber, TextAnchor.MiddleRight, 420f);

            var tabs = MenuUIKit.Row(root.transform, "Tabs", 52f, 10f);
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                Button b = MenuUIKit.Button(tabs.transform, TabNames[i], 375f, 52f, () => SelectTab(index), 22);
                tabButtons.Add(b);
                tabLabels.Add(b.GetComponentInChildren<TMP_Text>());
            }

            list = new TerminalEntryList(root.transform, 590f);
            dive = MenuUIKit.Button(root.transform, "НАЧАТЬ СПУСК", -1f, 60f, Dive, 30);
            hint = MenuUIKit.Text(root.transform, string.Empty, 22, MenuUIKit.PhosphorDim);
            status = MenuUIKit.Text(root.transform, string.Empty, 24, MenuUIKit.Phosphor);

            window.SetActive(false);
        }
    }
}
