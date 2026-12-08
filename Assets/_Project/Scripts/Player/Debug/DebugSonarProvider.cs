using System.Collections.Generic;
using Hadal.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>Тестовый источник целей для сонара: отдаёт позиции перечисленных объектов. В игру не идёт.</summary>
    public class DebugSonarProvider : MonoBehaviour, ISonarProvider
    {
        [SerializeField] Transform[] targets;

        public int GetSonarTargets(Vector3 origin, float radius, List<Vector3> results)
        {
            int added = 0;
            float r2 = radius * radius;
            foreach (Transform t in targets)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if ((t.position - origin).sqrMagnitude > r2) continue;
                results.Add(t.position);
                added++;
            }
            return added;
        }
    }
}
