using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.Player
{
    /// <summary>Заваренная дверь для песочницы: проверяет, что резак вызывает IDoor.CutProgress. В игру не идёт.</summary>
    public class DebugWeldedDoor : MonoBehaviour, IDoor
    {
        [SerializeField] float secondsToCut = 4f;
        [SerializeField] Color weldColor = new Color(0.55f, 0.55f, 0.6f);
        [SerializeField] Color hotColor = new Color(1f, 0.45f, 0.1f);

        float progress;
        bool opened;
        Renderer cached;
        MaterialPropertyBlock block;
        float lastCutTime = -10f;

        public bool IsOpen => opened;
        public bool IsWelded => !opened;
        public float Progress01 => Mathf.Clamp01(progress);

        public void Toggle(bool byEnemy)
        {
            if (IsWelded) return;
            opened = !opened;
        }

        public void CutProgress(float delta)
        {
            if (opened || delta <= 0f) return;
            progress += delta;
            lastCutTime = Time.time;
            if (progress >= 1f) Open();
        }

        void Open()
        {
            opened = true;
            Debug.Log("[Hadal] DebugWeldedDoor '" + name + "' прорезана.");
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        void Update()
        {
            if (cached == null) cached = GetComponentInChildren<Renderer>();
            if (cached == null) return;

            if (opened)
            {
                transform.position += Vector3.up * (2.4f * Time.deltaTime);   // створка уезжает вверх
                if (transform.position.y > 6f) Destroy(gameObject);
                return;
            }

            // Раскаляется по мере резки и остывает, если бросить.
            float heat = Progress01 * (Time.time - lastCutTime < 0.25f ? 1f : 0.6f);
            block ??= new MaterialPropertyBlock();
            cached.GetPropertyBlock(block);
            block.SetColor("_BaseColor", Color.Lerp(weldColor, hotColor, heat));
            cached.SetPropertyBlock(block);
        }
    }
}
