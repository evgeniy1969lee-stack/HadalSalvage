using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>Мишень для песочницы: проверяет, что гарпун вызывает IDamageable.TakeDamage. В игру не идёт.</summary>
    public class DebugDamageable : MonoBehaviour, IDamageable
    {
        [SerializeField] Color stunColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] float stunSeconds = 1.5f;

        public int Hits { get; private set; }
        public Vector3 LastHitPoint { get; private set; }

        Renderer cached;
        MaterialPropertyBlock block;

        public void TakeDamage(DamageType type, float amount, Vector3 hitPoint)
        {
            Hits++;
            LastHitPoint = hitPoint;
            Debug.Log("[Hadal] DebugDamageable '" + name + "' получил " + type + " (" + amount + ") в " + hitPoint + ", попаданий: " + Hits);
            if (cached == null) cached = GetComponentInChildren<Renderer>();
            if (cached == null) return;
            block ??= new MaterialPropertyBlock();
            cached.GetPropertyBlock(block);
            block.SetColor("_BaseColor", stunColor);
            cached.SetPropertyBlock(block);
            CancelInvoke(nameof(ResetColor));
            Invoke(nameof(ResetColor), stunSeconds);
        }

        void ResetColor()
        {
            if (cached != null) cached.SetPropertyBlock(null);
        }
    }
}
