using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Inventory;
using UnityEngine;

namespace HadalSalvage.Economy
{
    /// <summary>
    /// Thin MonoBehaviour host for <see cref="SubmarineEconomyTerminalModel"/> so Dev 2's
    /// <c>SubmarineTerminalUI</c> can bind to <see cref="ISubmarineEconomy"/> in scenes.
    /// </summary>
    public sealed class SubmarineEconomyTerminalAdapter : MonoBehaviour, ISubmarineEconomy
    {
        [SerializeField, Min(0)] private int defaultStartingCredits = 500;
        [SerializeField] private List<UpgradeConfigData> upgradeConfigs = new List<UpgradeConfigData>();

        private SubmarineEconomyTerminalModel _model;

        public SubmarineEconomyTerminalModel Model
        {
            get
            {
                EnsureModel();
                return _model;
            }
        }

        public SubmarineEconomyService Service => Model.Service;
        public int SelectedSector => Model.SelectedSector;
        public int Credits => Model.Credits;
        public IReadOnlyList<EconomyEntry> Contracts => Model.Contracts;
        public IReadOnlyList<EconomyEntry> ShopItems => Model.ShopItems;
        public IReadOnlyList<EconomyEntry> InsurancePlans => Model.InsurancePlans;
        public IReadOnlyList<EconomyEntry> Upgrades => Model.Upgrades;
        public IReadOnlyList<EconomyEntry> Sectors => Model.Sectors;

        public event Action Changed;
        public event Action<int> OnDiveRequested;

        private void Awake() => EnsureModel();

        private void OnDestroy() => DisposeModel();

        public void Configure(
            SubmarineEconomyService service,
            PlayerInventoryLoadout loadout = null,
            IReadOnlyList<UpgradeConfigData> configs = null,
            IReadOnlyList<ContractDefinition> contractPool = null)
        {
            DisposeModel();
            if (configs != null && !ReferenceEquals(configs, upgradeConfigs))
            {
                upgradeConfigs = new List<UpgradeConfigData>(configs);
            }

            _model = new SubmarineEconomyTerminalModel(
                service ?? new SubmarineEconomyService(defaultStartingCredits),
                loadout,
                upgradeConfigs,
                contractPool);
            _model.Changed += HandleChanged;
            _model.OnDiveRequested += HandleDiveRequested;
            Changed?.Invoke();
        }

        public bool AcceptContract(string id, out string message) => Model.AcceptContract(id, out message);
        public bool BuyItem(string id, out string message) => Model.BuyItem(id, out message);
        public bool BuyInsurance(string id, out string message) => Model.BuyInsurance(id, out message);
        public bool BuyUpgrade(string id, out string message) => Model.BuyUpgrade(id, out message);
        public bool SelectSector(string id, out string message) => Model.SelectSector(id, out message);
        public bool CanDive(out string reason) => Model.CanDive(out reason);
        public void Dive() => Model.Dive();

        private void EnsureModel()
        {
            if (_model == null)
            {
                Configure(new SubmarineEconomyService(defaultStartingCredits), null, upgradeConfigs, null);
            }
        }

        private void DisposeModel()
        {
            if (_model == null) return;
            _model.Changed -= HandleChanged;
            _model.OnDiveRequested -= HandleDiveRequested;
            _model.Dispose();
            _model = null;
        }

        private void HandleChanged() => Changed?.Invoke();
        private void HandleDiveRequested(int sector) => OnDiveRequested?.Invoke(sector);
    }
}
