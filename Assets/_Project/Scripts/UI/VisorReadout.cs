using TMPro;
using UnityEngine;

namespace Hadal.UI
{
    /// <summary>
    /// Диегетическая строка визора «O2: 78% | DEPTH: 412m»: TextMeshPro на внутренней стороне стекла в правом нижнем углу кадра.
    /// Держится в углу при любом FOV и соотношении сторон. O2 ниже 25% — мигает оранжевым, ниже 10% — часто мигает красным.
    /// Рисуется после стекла (очередь 3100): запотевание и капли её не прячут. Значения задаёт SuitVisorController.
    /// </summary>
    [RequireComponent(typeof(TextMeshPro))]
    public class VisorReadout : MonoBehaviour
    {
        const string Format = "O2: {0:0}% | DEPTH: {1:0}m";
        const int TextQueue = 3100;

        [SerializeField] Camera viewCamera;
        [SerializeField, Tooltip("От глаза до текста, м: ближе стекла визора, но дальше near plane.")] float distance = 0.07f;
        [SerializeField, Tooltip("Отступ от правого нижнего угла в долях полукадра (x, y).")] Vector2 margin = new Vector2(0.05f, 0.08f);
        [SerializeField, Range(0.01f, 0.08f), Tooltip("Высота строки в долях высоты кадра.")] float lineHeight = 0.03f;
        [SerializeField, Min(1f), Tooltip("HDR-яркость проекции: строка рисуется до пост-обработки, и виньетка с цветокоррекцией её гасят.")] float glow = 3f;

        [Header("Цвета")]
        [SerializeField] Color normalColor = new Color(0.55f, 0.95f, 0.9f, 0.85f);
        [SerializeField] Color warningColor = new Color(1f, 0.55f, 0.12f, 1f);
        [SerializeField] Color criticalColor = new Color(1f, 0.16f, 0.08f, 1f);
        [SerializeField, Range(0f, 1f)] float warningOxygen = 0.25f;
        [SerializeField, Range(0f, 1f)] float criticalOxygen = 0.1f;
        [SerializeField] float warningBlinkHz = 1.5f;
        [SerializeField] float criticalBlinkHz = 3.5f;

        TextMeshPro text;
        float unitHeight = 1f;                 // высота строки при масштабе 1
        int shownO2 = -1, shownDepth = int.MinValue;
        float oxygen = 1f, damage;
        bool dead;

        void Awake()
        {
            text = GetComponent<TextMeshPro>();
            if (viewCamera == null) viewCamera = GetComponentInParent<Camera>();
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.BottomRight;
            text.rectTransform.pivot = new Vector2(1f, 0f);

            // Свой экземпляр материала шрифта: тёмная подложка для читаемости на ярком и порядок после стекла.
            Material m = text.fontMaterial;
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0.02f, 0.03f, 0.8f));
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.6f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.4f);
            m.SetColor(ShaderUtilities.ID_FaceColor, new Color(glow, glow, glow, 1f));   // оттенок задаёт цвет вершин
            m.renderQueue = TextQueue;

            text.SetText(Format, 100f, 0f);
            text.ForceMeshUpdate();
            unitHeight = Mathf.Max(text.preferredHeight, 1e-4f);
        }

        /// <summary>Обновить показания. Текст перестраивается, только когда меняются целые проценты или метры.</summary>
        public void Show(float oxygen01, float depthMeters, float damage01, bool isDead)
        {
            oxygen = Mathf.Clamp01(oxygen01);
            damage = damage01;
            dead = isDead;
            int o2 = isDead ? 0 : Mathf.CeilToInt(oxygen * 100f - 0.01f);   // 0% только когда воздуха нет совсем
            int depth = Mathf.Max(0, Mathf.RoundToInt(depthMeters));
            if (o2 == shownO2 && depth == shownDepth) return;
            shownO2 = o2;
            shownDepth = depth;
            text.SetText(Format, o2, depth);
        }

        void LateUpdate()
        {
            if (viewCamera == null) return;
            float halfH = distance * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * viewCamera.aspect;
            transform.localPosition = new Vector3(halfW * (1f - margin.x), -halfH * (1f - margin.y), distance);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * (2f * halfH * lineHeight / unitHeight);
            text.color = CurrentColor();
        }

        Color CurrentColor()
        {
            if (dead) return criticalColor;
            Color c = normalColor;
            float hz = 0f;
            if (oxygen <= criticalOxygen) { c = criticalColor; hz = criticalBlinkHz; }
            else if (oxygen <= warningOxygen) { c = warningColor; hz = warningBlinkHz; }

            float k = 1f;
            if (hz > 0f) k = Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * hz * Mathf.PI * 2f)));
            if (damage > 0.6f && Random.value < 0.04f) k *= 0.25f;   // разбитое стекло: проекция подрагивает
            c.a *= k;
            return c;
        }
    }
}
