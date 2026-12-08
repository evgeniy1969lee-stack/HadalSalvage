using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.UI.Debugging
{
    /// <summary>
    /// [DEV2-DEBUG] Отладочная экономика для терминала подлодки, пока нет SubmarineEconomyService от Dev 1.
    /// Правдоподобные данные: 4 контракта, снаряжение, 3 страховых плана, 5 апгрейдов (типы из UpgradeConfigData Dev 1),
    /// 4 сектора (3 и 4 закрыты). Деньги списываются по-настоящему, «Спуск» пишет в консоль и шлёт <see cref="DiveRequested"/>.
    /// </summary>
    public class DebugSubmarineEconomy : MonoBehaviour, ISubmarineEconomy
    {
        sealed class Item
        {
            public string Id, Title, Details, Note;
            public int Cost, Count, Level, MaxLevel;
            public bool Locked;
            public Item(string id, string title, string details, int cost) { Id = id; Title = title; Details = details; Cost = cost; }
        }

        [SerializeField] int startCredits = 1850;

        readonly List<Item> contracts = new List<Item>
        {
            new Item("c_logs", "Бортовые журналы «Акватиса»", "Сектор 2. Найти 3 бортовых журнала в жилом кольце.", 900),
            new Item("c_core", "Топливные стержни", "Сектор 2. Вынести 2 стержня из энергоблока. Тяжёлые: 6 кг каждый.", 1600),
            new Item("c_bio", "Образец биолюминесценции", "Сектор 1. Контейнер с живым образцом, не повредить.", 650),
            new Item("c_black", "Чёрный ящик «Левиафана»", "Сектор 3. Подробности — после допуска.", 5200) { Locked = true, Note = "нужен допуск к сектору 3" },
        };

        readonly List<Item> shop = new List<Item>
        {
            new Item("i_flare", "Сигнальные шашки ×5", "Красный свет 25 с. Тонут медленно.", 120),
            new Item("i_patch", "Ремкомплект скафандра", "3 заплатки на течь и трещины визора.", 260),
            new Item("i_harpoon", "Гарпуны ×6", "Стальные, многоразовые, если найти.", 180),
            new Item("i_o2", "Аварийный баллон O2", "+45 с воздуха. Занимает 1×2 в рюкзаке.", 340),
        };

        readonly List<Item> insurance = new List<Item>
        {
            new Item("ins_none", "Без страховки", "При гибели всё снаряжение остаётся на дне.", 0),
            new Item("ins_basic", "Базовая", "Возврат 30% стоимости снаряжения при гибели.", 250),
            new Item("ins_full", "Полная", "Возврат 70% снаряжения и подсумка. Действует 1 спуск.", 600),
        };

        readonly List<Item> upgrades = new List<Item>
        {
            new Item("u_oxygen", "Баллон кислорода", "+30 с воздуха за уровень.", 400) { MaxLevel = 4 },
            new Item("u_backpack", "Рюкзак", "Сетка 10×6 → 11×6 → 12×7.", 550) { MaxLevel = 2 },
            new Item("u_armor", "Броня давления", "Течь скафандра медленнее на 20% за уровень.", 700) { MaxLevel = 3 },
            new Item("u_visor", "Прочность визора", "Трещины появляются от более сильных ударов.", 480) { MaxLevel = 3 },
            new Item("u_boots", "Тихие магнитные ботинки", "Шаги по металлу слышно на 40% ближе.", 900) { MaxLevel = 1, Locked = true, Note = "откроется после сектора 2" },
        };

        readonly List<Item> sectors = new List<Item>
        {
            new Item("s1", "Сектор 1 · Причальный узел", "Глубина 1 200 м. Угроза: низкая. Падальщики.", 0),
            new Item("s2", "Сектор 2 · «Акватис», энергоблок", "Глубина 2 450 м. Угроза: средняя. Светочувствительные твари.", 0),
            new Item("s3", "Сектор 3 · Затопленные лаборатории", "Глубина 4 100 м. Угроза: высокая.", 0) { Locked = true, Note = "выполните контракт в секторе 2" },
            new Item("s4", "Сектор 4 · Реактор", "Глубина 6 800 м. Угроза: смертельная.", 0) { Locked = true, Note = "требуется допуск сектора 3" },
        };

        readonly List<EconomyEntry> contractView = new List<EconomyEntry>(), shopView = new List<EconomyEntry>(),
            insuranceView = new List<EconomyEntry>(), upgradeView = new List<EconomyEntry>(), sectorView = new List<EconomyEntry>();

        string activeContract, activeInsurance = "ins_none", selectedSector = "s2";

        public int Credits { get; private set; }
        public event Action Changed;
        /// <summary>Спуск начат: id сектора и контракта. Для отладки сцены (Dev 1 загрузит уровень).</summary>
        public event Action<string, string> DiveRequested;

        public IReadOnlyList<EconomyEntry> Contracts => contractView;
        public IReadOnlyList<EconomyEntry> ShopItems => shopView;
        public IReadOnlyList<EconomyEntry> InsurancePlans => insuranceView;
        public IReadOnlyList<EconomyEntry> Upgrades => upgradeView;
        public IReadOnlyList<EconomyEntry> Sectors => sectorView;

        void Awake()
        {
            Credits = startCredits;
            Rebuild();
        }

        public bool AcceptContract(string id, out string message)
        {
            Item c = contracts.Find(x => x.Id == id);
            if (c == null || c.Locked) { message = "Контракт недоступен."; return false; }
            activeContract = activeContract == id ? null : id;
            message = activeContract == null ? "Контракт снят." : $"Принят контракт «{c.Title}». Награда {c.Cost} кр.";
            return Commit(true);
        }

        public bool BuyItem(string id, out string message)
        {
            Item i = shop.Find(x => x.Id == id);
            if (i == null) { message = "Нет такого товара."; return false; }
            if (!Pay(i.Cost, out message)) return false;
            i.Count++;
            message = $"Куплено: {i.Title}. На борту: {i.Count}.";
            return Commit(true);
        }

        public bool BuyInsurance(string id, out string message)
        {
            Item p = insurance.Find(x => x.Id == id);
            if (p == null) { message = "Нет такого плана."; return false; }
            if (activeInsurance == id) { message = "Этот план уже действует."; return false; }
            if (!Pay(p.Cost, out message)) return false;
            activeInsurance = id;
            message = $"Страховка: {p.Title}.";
            return Commit(true);
        }

        public bool BuyUpgrade(string id, out string message)
        {
            Item u = upgrades.Find(x => x.Id == id);
            if (u == null || u.Locked) { message = "Апгрейд закрыт."; return false; }
            if (u.Level >= u.MaxLevel) { message = "Уже максимальный уровень."; return false; }
            if (!Pay(UpgradeCost(u), out message)) return false;
            u.Level++;
            message = $"{u.Title}: уровень {u.Level}/{u.MaxLevel}.";
            return Commit(true);
        }

        public bool SelectSector(string id, out string message)
        {
            Item s = sectors.Find(x => x.Id == id);
            if (s == null || s.Locked) { message = s != null ? "Сектор закрыт: " + s.Note : "Нет сектора."; return false; }
            selectedSector = id;
            message = "Курс проложен: " + s.Title + ".";
            return Commit(true);
        }

        public bool CanDive(out string reason)
        {
            reason = selectedSector == null ? "не выбран сектор" : activeContract == null ? "не принят контракт" : null;
            return reason == null;
        }

        public void Dive()
        {
            if (!CanDive(out string reason)) { Debug.LogWarning("[Hadal/Economy DEBUG] Спуск отклонён: " + reason); return; }
            Debug.Log($"[Hadal/Economy DEBUG] СПУСК: сектор {selectedSector}, контракт {activeContract}, страховка {activeInsurance}.");
            DiveRequested?.Invoke(selectedSector, activeContract);
        }

        bool Pay(int cost, out string message)
        {
            message = null;
            if (cost > Credits) { message = $"Не хватает {cost - Credits} кр."; return false; }
            Credits -= cost;
            return true;
        }

        static int UpgradeCost(Item u) => u.Cost * (u.Level + 1);

        bool Commit(bool ok)
        {
            Rebuild();
            Changed?.Invoke();
            return ok;
        }

        void Rebuild()
        {
            contractView.Clear();
            foreach (Item c in contracts)
                contractView.Add(new EconomyEntry(c.Id, c.Title, c.Details, c.Cost,
                    c.Locked ? EconomyEntryState.Locked : c.Id == activeContract ? EconomyEntryState.Active : EconomyEntryState.Available, c.Note));

            shopView.Clear();
            foreach (Item i in shop)
                shopView.Add(new EconomyEntry(i.Id, i.Title, i.Details, i.Cost, EconomyEntryState.Available, i.Count > 0 ? "на борту: " + i.Count : null));

            insuranceView.Clear();
            foreach (Item p in insurance)
                insuranceView.Add(new EconomyEntry(p.Id, p.Title, p.Details, p.Cost, p.Id == activeInsurance ? EconomyEntryState.Active : EconomyEntryState.Available));

            upgradeView.Clear();
            foreach (Item u in upgrades)
            {
                EconomyEntryState st = u.Locked ? EconomyEntryState.Locked : u.Level >= u.MaxLevel ? EconomyEntryState.Maxed : EconomyEntryState.Available;
                string details = $"Ур. {u.Level}/{u.MaxLevel}. {u.Details}";
                upgradeView.Add(new EconomyEntry(u.Id, u.Title, details, UpgradeCost(u), st, u.Note));
            }

            sectorView.Clear();
            foreach (Item s in sectors)
                sectorView.Add(new EconomyEntry(s.Id, s.Title, s.Details, 0,
                    s.Locked ? EconomyEntryState.Locked : s.Id == selectedSector ? EconomyEntryState.Active : EconomyEntryState.Available, s.Note));
        }
    }
}
