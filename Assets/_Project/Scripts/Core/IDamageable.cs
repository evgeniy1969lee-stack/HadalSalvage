using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>
    /// Categories of trauma and hazard damage in HADAL SALVAGE.
    /// </summary>
    public enum DamageType
    {
        PhysicalBite = 0,
        SuitPuncture = 1,
        VisorCrack = 2,
        ElectricShock = 3
    }

    /// <summary>
    /// Contract for any entity capable of receiving typed damage.
    /// </summary>
    public interface IDamageable
    {
        void TakeDamage(DamageType type, float amount, Vector3 hitPoint);
    }
}
