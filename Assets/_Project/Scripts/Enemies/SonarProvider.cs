using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Inventory;
using UnityEngine;

namespace HadalSalvage.Enemies
{
    public sealed class SonarProvider : MonoBehaviour, ISonarProvider
    {
        public const float MaximumRange = 25f;

        private static readonly Dictionary<Component, SonarBlipType> Targets = new();
        private static readonly List<Component> StaleTargets = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTargets()
        {
            Targets.Clear();
            StaleTargets.Clear();
        }

        /// <summary>Registers a live contact. Spawners can use a Transform for loose salvage.</summary>
        public static void RegisterTarget(Component target, SonarBlipType type)
        {
            if (target != null)
            {
                Targets[target] = type;
            }
        }

        public static void UnregisterTarget(Component target) => Targets.Remove(target);

        public List<SonarBlip> GetBlipsInRadius(Vector3 origin, float radius = MaximumRange)
        {
            var blips = new List<SonarBlip>();
            if (!(radius > 0f))
            {
                return blips;
            }

            float range = Mathf.Min(radius, MaximumRange);
            float rangeSquared = range * range;
            StaleTargets.Clear();

            foreach (var entry in Targets)
            {
                Component target = entry.Key;
                if (target == null)
                {
                    StaleTargets.Add(target);
                    continue;
                }

                if (!target.gameObject.activeInHierarchy || (target is Behaviour behavior && !behavior.enabled))
                {
                    continue;
                }

                Vector3 position = target.transform.position;
                if ((position - origin).sqrMagnitude <= rangeSquared && IsDetectable(target))
                {
                    blips.Add(new SonarBlip(position, entry.Value));
                }
            }

            for (int i = 0; i < StaleTargets.Count; i++)
            {
                Targets.Remove(StaleTargets[i]);
            }

            StaleTargets.Clear();
            return blips;
        }

        private static bool IsDetectable(Component target)
        {
            return target is not LootContainerInteractable container || container.HasHighValueLoot();
        }
    }
}
