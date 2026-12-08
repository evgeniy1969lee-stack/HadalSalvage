using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>Тестовый источник целей для сонара: отдаёт позиции перечисленных объектов. В игру не идёт.</summary>
    public class DebugSonarProvider : MonoBehaviour, ISonarProvider
    {
        [SerializeField] Transform[] targets;

        public List<SonarBlip> GetBlipsInRadius(Vector3 origin, float radius)
        {
            var results = new List<SonarBlip>();
            if (targets == null) return results;
            float r2 = radius * radius;
            foreach (Transform t in targets)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if ((t.position - origin).sqrMagnitude > r2) continue;
                results.Add(new SonarBlip(t.position, SonarBlipType.Enemy));
            }
            return results;
        }
    }
}
