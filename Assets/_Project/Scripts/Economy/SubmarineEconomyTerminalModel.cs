using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Inventory;
using UnityEngine;

namespace HadalSalvage.Economy
{
    /// <summary>
    /// Pure C# presenter adapting <see cref="SubmarineEconomyService"/> + <see cref="PlayerInventoryLoadout"/>
    /// to Dev 2's <see cref="ISubmarineEconomy"/> terminal contract.
    /// </summary>
    public sealed class SubmarineEconomyTerminalModel : ISubmarineEconomy, IDisposable
    {
        private static readonly string[] SectorNames =
        {
            "Сектор 1 · Причальный узел",
            "Сектор 2 · Энергоблок «Акватис»",
            "Сектор 3 · Затопленные лаборатории",
            "Сектор 4 · Реактор бездны"
        };

        private static readonly string[] SectorDescriptions =
        {
            "Глубина 1 200 м. Низкое давление. Падальщики.",
            "Глубина 2 450 м. Среднее давление. Светочувствительные хищники.",
            "Глубина 4 100 м. Высокое давление. Мимики.",
            "Глубина 6 800 м. Критическое давление. Ядро станции."
        };

        private readonly SubmarineEconomyService _service;
        private readonly PlayerInventoryLoadout _loadout;
        private readonly List<UpgradeConfigData> _upgradeConfigs = new List<UpgradeConfigData>();
        private readonly List<ContractDefinition> _contractPool = new List<ContractDefinition>();
        private readonly List<EconomyEntry> _contractsView = new List<EconomyEntry>();
        private readonly List<EconomyEntry> _shopView = new List<EconomyEntry>();
        private readonly List<EconomyEntry> _insuranceView = new List<EconomyEntry>();
        private readonly List<EconomyEntry> _upgradesView = new List<EconomyEntry>();
        private readonly List<EconomyEntry> _sectorsView = new List<EconomyEntry>();
        private int _selectedSector = 1;

        public SubmarineEconomyTerminalModel(
            SubmarineEconomyService service,
            PlayerInventoryLoadout loadout = null,
            IReadOnlyList<UpgradeConfigData> upgradeConfigs = null,
            IReadOnlyList<ContractDefinition> contractPool = null)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _loadout = loadout;

            if (upgradeConfigs != null)
            {
                for (int i = 0; i < upgradeConfigs.Count; i++)
                {
                    if (upgradeConfigs[i] != null) _upgradeConfigs.Add(upgradeConfigs[i]);
                }
            }

            if (contractPool != null)
            {
                for (int i = 0; i < contractPool.Count; i++)
                {
                    _contractPool.Add(contractPool[i]);
                }
            }

            _selectedSector = Mathf.Clamp(1, 1, _service.HighestUnlockedSector);
            _service.OnCreditsChanged += HandleCreditsChanged;
            _service.OnUpgradePurchased += HandleUpgradePurchased;
            RebuildViews();
        }

        public SubmarineEconomyService Service => _service;
        public int SelectedSector => _selectedSector;
        public int Credits => _service.Credits;

        public IReadOnlyList<EconomyEntry> Contracts => _contractsView;
        public IReadOnlyList<EconomyEntry> ShopItems => _shopView;
        public IReadOnlyList<EconomyEntry> InsurancePlans => _insuranceView;
        public IReadOnlyList<EconomyEntry> Upgrades => _upgradesView;
        public IReadOnlyList<EconomyEntry> Sectors => _sectorsView;

        public event Action Changed;
        public event Action<int> OnDiveRequested;

        public void Dispose()
        {
            _service.OnCreditsChanged -= HandleCreditsChanged;
            _service.OnUpgradePurchased -= HandleUpgradePurchased;
        }

        public bool AcceptContract(string id, out string message)
        {
            int poolIdx = FindContractIndex(_contractPool, id);
            if (poolIdx < 0)
            {
                message = "Контракт не найден.";
                return false;
            }

            var updated = new List<ContractDefinition>(_service.ActiveContracts);
            int activeIdx = FindContractIndex(updated, id);
            if (activeIdx >= 0)
            {
                updated.RemoveAt(activeIdx);
                _service.SetActiveContracts(updated);
                message = "Контракт снят.";
            }
            else
            {
                if (updated.Count >= SubmarineEconomyService.DefaultActiveContractCount)
                {
                    updated.RemoveAt(0);
                }

                updated.Add(_contractPool[poolIdx]);
                _service.SetActiveContracts(updated);
                message = $"Контракт активирован (бонус x{_contractPool[poolIdx].BonusMultiplier:0.0}).";
            }

            RefreshAndNotify();
            return true;
        }

        public bool BuyItem(string id, out string message)
        {
            if (!Enum.TryParse(id, ignoreCase: true, out ConsumableType type))
            {
                message = "Неизвестный товар.";
                return false;
            }

            int price = _service.GetConsumablePrice(type);
            if (!_service.TryBuyConsumable(type, 1))
            {
                message = $"Не хватает {Mathf.Max(0, price - _service.Credits)} кр.";
                return false;
            }

            message = $"Куплено: {FormatConsumableName(type)} (на борту: {_service.GetConsumableCount(type)}).";
            RefreshAndNotify();
            return true;
        }

        public bool BuyInsurance(string id, out string message)
        {
            if (_loadout == null)
            {
                message = "Инвентарь игрока не подключён.";
                return false;
            }

            if (!_service.TryBuyBackpackInsurance(_loadout, out int paidCost))
            {
                int cost = _service.CalculateInsuranceCost(_loadout.Backpack);
                message = cost <= 0
                    ? "Нет незастрахованных предметов в рюкзаке."
                    : $"Не хватает {Mathf.Max(0, cost - _service.Credits)} кр.";
                return false;
            }

            message = $"Рюкзак застрахован за {paidCost} кр.";
            RefreshAndNotify();
            return true;
        }

        public bool BuyUpgrade(string id, out string message)
        {
            UpgradeConfigData cfg = FindUpgradeConfig(id);
            if (cfg == null)
            {
                message = "Апгрейд не найден.";
                return false;
            }

            if (!_service.TryPurchaseUpgrade(cfg, out _))
            {
                message = _service.GetUpgradeLevel(cfg.UpgradeType) >= cfg.MaxLevel
                    ? "Уже максимальный уровень."
                    : "Недостаточно кредитов или закрыт сектор.";
                return false;
            }

            if (cfg.UpgradeType == UpgradeType.BackpackGridSize && _loadout != null)
            {
                _service.ApplyBackpackUpgrade(_loadout, cfg);
            }

            int level = _service.GetUpgradeLevel(cfg.UpgradeType);
            message = $"{cfg.UpgradeType}: уровень {level}/{cfg.MaxLevel}.";
            RefreshAndNotify();
            return true;
        }

        public bool SelectSector(string id, out string message)
        {
            if (string.IsNullOrEmpty(id) || id.Length < 2 || id[0] != 's' || !int.TryParse(id.Substring(1), out int sector))
            {
                message = "Неизвестный сектор.";
                return false;
            }

            if (!_service.CanAccessSector(sector))
            {
                message = $"Сектор {sector} закрыт — улучшите PressureArmor.";
                return false;
            }

            _selectedSector = sector;
            message = $"Курс проложен: {SectorNames[sector - 1]}.";
            RefreshAndNotify();
            return true;
        }

        public bool CanDive(out string reason)
        {
            if (!_service.CanAccessSector(_selectedSector))
            {
                reason = $"сектор {_selectedSector} не открыт";
                return false;
            }

            reason = null;
            return true;
        }

        public void Dive()
        {
            if (CanDive(out _))
            {
                OnDiveRequested?.Invoke(_selectedSector);
            }
        }

        private void HandleCreditsChanged(int _) => RefreshAndNotify();
        private void HandleUpgradePurchased(UpgradeType _, int __) => RefreshAndNotify();

        private void RefreshAndNotify()
        {
            RebuildViews();
            Changed?.Invoke();
        }

        private void RebuildViews()
        {
            _contractsView.Clear();
            IReadOnlyList<ContractDefinition> source = _contractPool.Count > 0 ? _contractPool : _service.ActiveContracts;
            for (int i = 0; i < source.Count; i++)
            {
                ContractDefinition c = source[i];
                bool active = FindContractIndex(_service.ActiveContracts, c.ContractId) >= 0;
                string title = string.IsNullOrEmpty(c.TitleLocKey) ? c.ContractId : c.TitleLocKey;
                string details = $"Тег: {c.TargetTag} · множитель продажи x{c.BonusMultiplier:0.0}";
                _contractsView.Add(new EconomyEntry(c.ContractId, title, details, 0,
                    active ? EconomyEntryState.Active : EconomyEntryState.Available));
            }

            _shopView.Clear();
            foreach (ConsumableType type in Enum.GetValues(typeof(ConsumableType)))
            {
                int count = _service.GetConsumableCount(type);
                _shopView.Add(new EconomyEntry(type.ToString(), FormatConsumableName(type), "Расходник для вылазки.",
                    _service.GetConsumablePrice(type), EconomyEntryState.Available, count > 0 ? "на борту: " + count : null));
            }

            _insuranceView.Clear();
            int insCost = _loadout != null ? _service.CalculateInsuranceCost(_loadout.Backpack) : 0;
            EconomyEntryState insState = _loadout == null ? EconomyEntryState.Locked
                : insCost <= 0 && _loadout.Backpack.ItemCount > 0 ? EconomyEntryState.Active : EconomyEntryState.Available;
            _insuranceView.Add(new EconomyEntry("ins_backpack", "Страховка рюкзака",
                "Сохраняет все текущие предметы рюкзака при гибели.", insCost, insState));

            _upgradesView.Clear();
            for (int i = 0; i < _upgradeConfigs.Count; i++)
            {
                UpgradeConfigData cfg = _upgradeConfigs[i];
                int lvl = _service.GetUpgradeLevel(cfg.UpgradeType);
                bool hasNext = cfg.TryGetTier(lvl, out UpgradeLevelTier next);
                EconomyEntryState st = !hasNext ? EconomyEntryState.Maxed
                    : _service.HighestUnlockedSector < next.requiredUnlockedSector ? EconomyEntryState.Locked
                    : EconomyEntryState.Available;
                string note = st == EconomyEntryState.Locked ? $"нужен сектор {next.requiredUnlockedSector}" : null;
                _upgradesView.Add(new EconomyEntry(cfg.UpgradeId, cfg.UpgradeType.ToString(),
                    $"Ур. {lvl}/{cfg.MaxLevel}", hasNext ? next.costCredits : 0, st, note));
            }

            _sectorsView.Clear();
            for (int s = 1; s <= 4; s++)
            {
                bool unlocked = _service.CanAccessSector(s);
                EconomyEntryState st = !unlocked ? EconomyEntryState.Locked
                    : s == _selectedSector ? EconomyEntryState.Active : EconomyEntryState.Available;
                _sectorsView.Add(new EconomyEntry("s" + s, SectorNames[s - 1], SectorDescriptions[s - 1], 0, st,
                    unlocked ? null : "требуется PressureArmor"));
            }
        }

        private UpgradeConfigData FindUpgradeConfig(string id)
        {
            for (int i = 0; i < _upgradeConfigs.Count; i++)
            {
                if (string.Equals(_upgradeConfigs[i].UpgradeId, id, StringComparison.Ordinal))
                {
                    return _upgradeConfigs[i];
                }
            }

            return null;
        }

        private static int FindContractIndex(IReadOnlyList<ContractDefinition> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].ContractId, id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private static string FormatConsumableName(ConsumableType type)
        {
            switch (type)
            {
                case ConsumableType.OxygenCanister: return "Аварийный баллон O2";
                case ConsumableType.Battery: return "Батарея фонаря";
                case ConsumableType.Harpoon: return "Гарпун";
                case ConsumableType.RepairKit: return "Ремкомплект скафандра";
                case ConsumableType.Flare: return "Сигнальная шашка";
                default: return type.ToString();
            }
        }
    }
}
