using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Economy
{
    public enum ConsumableType
    {
        OxygenCanister = 0,
        Battery = 1,
        Harpoon = 2,
        RepairKit = 3,
        Flare = 4
    }

    public readonly struct ContractDefinition
    {
        public string ContractId { get; }
        public string TitleLocKey { get; }
        public string TargetTag { get; }
        public float BonusMultiplier { get; }

        public ContractDefinition(string contractId, string titleLocKey, string targetTag, float bonusMultiplier = 1.5f)
        {
            ContractId = string.IsNullOrEmpty(contractId) ? "contract_unnamed" : contractId;
            TitleLocKey = titleLocKey ?? string.Empty;
            TargetTag = targetTag ?? string.Empty;
            BonusMultiplier = Mathf.Max(1f, bonusMultiplier);
        }
    }

    public readonly struct SaleSummary
    {
        public int ItemsSold { get; }
        public int BaseCredits { get; }
        public int ContractBonusCredits { get; }
        public int TotalCredits => BaseCredits + ContractBonusCredits;
        public IReadOnlyList<string> MatchedContractIds { get; }

        public SaleSummary(int itemsSold, int baseCredits, int contractBonusCredits, IReadOnlyList<string> matchedContractIds)
        {
            ItemsSold = itemsSold;
            BaseCredits = baseCredits;
            ContractBonusCredits = contractBonusCredits;
            MatchedContractIds = matchedContractIds ?? Array.Empty<string>();
        }
    }
}
