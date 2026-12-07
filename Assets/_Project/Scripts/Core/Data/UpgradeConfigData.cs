using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Core.Data
{
    public enum UpgradeType
    {
        OxygenTankCapacity = 0,
        BackpackGridSize = 1,
        PressureArmor = 2,
        VisorDurability = 3,
        QuietMagneticBoots = 4
    }

    [Serializable]
    public struct UpgradeLevelTier
    {
        [Min(0)] public int costCredits;
        public float primaryFloatValue;
        public int secondaryIntA;
        public int secondaryIntB;
        [Range(1, 4)] public int requiredUnlockedSector;
    }

    [CreateAssetMenu(fileName = "UpgradeConfigData", menuName = "Hadal Salvage/Data/Upgrade Config")]
    public class UpgradeConfigData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string upgradeId = "upgrade_oxygen";
        [SerializeField] private UpgradeType upgradeType = UpgradeType.OxygenTankCapacity;
        [SerializeField] private string displayNameLocKey = "upgrade.unknown.name";
        [SerializeField] private string descriptionLocKey = "upgrade.unknown.desc";
        [SerializeField] private Sprite icon;

        [Header("Progression Tiers (Index 0 = Level 1)")]
        [SerializeField] private List<UpgradeLevelTier> tiers = new List<UpgradeLevelTier>();

        public string UpgradeId => upgradeId;
        public UpgradeType UpgradeType => upgradeType;
        public string DisplayNameLocKey => displayNameLocKey;
        public string DescriptionLocKey => descriptionLocKey;
        public Sprite Icon => icon;
        public IReadOnlyList<UpgradeLevelTier> Tiers => tiers;
        public int MaxLevel => tiers != null ? tiers.Count : 0;

        public bool TryGetTier(int levelIndex, out UpgradeLevelTier tier)
        {
            if (tiers != null && levelIndex >= 0 && levelIndex < tiers.Count)
            {
                tier = tiers[levelIndex];
                return true;
            }

            tier = default;
            return false;
        }
    }
}
