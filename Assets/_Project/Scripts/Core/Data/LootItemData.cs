using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Core.Data
{
    public enum LootRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Relic = 3,
        MissionCritical = 4
    }

    public enum LootCategory
    {
        Salvage = 0,
        Consumable = 1,
        KeyItem = 2,
        ReactorCore = 3
    }

    [CreateAssetMenu(fileName = "LootItemData", menuName = "Hadal Salvage/Data/Loot Item")]
    public class LootItemData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string itemId = "loot_item";
        [SerializeField] private string displayNameLocKey = "loot.unknown.name";
        [SerializeField] private string descriptionLocKey = "loot.unknown.desc";
        [SerializeField] private LootCategory category = LootCategory.Salvage;
        [SerializeField] private LootRarity rarity = LootRarity.Common;

        [Header("Grid Inventory")]
        [SerializeField, Min(1)] private int width = 1;
        [SerializeField, Min(1)] private int height = 1;
        [SerializeField] private bool canRotate = true;
        [SerializeField] private bool allowedInSecurePouch = true;

        [Header("Economy & Physics")]
        [SerializeField, Min(0f)] private float weightKg = 1f;
        [SerializeField, Min(0)] private int baseValue = 100;
        [SerializeField, Range(1, 4)] private int minSectorTier = 1;
        [SerializeField] private bool isHighValueSonarTarget;
        [SerializeField] private List<string> contractTags = new List<string>();

        [Header("Presentation")]
        [SerializeField] private Sprite icon;
        [SerializeField] private GameObject worldPrefab;

        public string ItemId => itemId;
        public string DisplayNameLocKey => displayNameLocKey;
        public string DescriptionLocKey => descriptionLocKey;
        public LootCategory Category => category;
        public LootRarity Rarity => rarity;
        public int Width => width;
        public int Height => height;
        public bool CanRotate => canRotate;
        public bool AllowedInSecurePouch => allowedInSecurePouch;
        public float WeightKg => weightKg;
        public int BaseValue => baseValue;
        public int MinSectorTier => minSectorTier;
        public bool IsHighValueSonarTarget => isHighValueSonarTarget;
        public IReadOnlyList<string> ContractTags => contractTags;
        public Sprite Icon => icon;
        public GameObject WorldPrefab => worldPrefab;

        private void OnValidate()
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            weightKg = Mathf.Max(0f, weightKg);
            baseValue = Mathf.Max(0, baseValue);
            minSectorTier = Mathf.Clamp(minSectorTier, 1, 4);
        }
    }
}
