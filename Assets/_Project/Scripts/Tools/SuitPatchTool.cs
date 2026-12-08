using System;
using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    public enum PatchState { Idle, Applying, NoDamage, NoPatches }

    /// <summary>
    /// Ремкомплект скафандра. Выбирается клавишей 3. Зажатая ЛКМ (RT) 3 секунды накладывает герметичную заплатку: снимает течь и
    /// трещины визора запросом <see cref="PlayerVitalsEvents.RequestSuitPatch"/> (сами повреждения хранит PlayerVitals Dev 1).
    /// Отпустил раньше — прогресс сбрасывается. Без повреждений или без заплаток накладывать нечего. Работает тихо.
    /// Пока PlayerVitals не подписан на запрос, повреждения обнуляются прямыми событиями, чтобы визор и звук в песочнице отреагировали.
    /// </summary>
    public class SuitPatchTool : MonoBehaviour
    {
        [SerializeField] float holdSeconds = 3f;
        [SerializeField] int patches = 3;
        [SerializeField, Tooltip("Модель в руках: видна, пока заплатка выбрана.")] GameObject viewModel;
        [SerializeField, Tooltip("Сдвиг модели к камере при наложении (м).")] float pressDepth = 0.06f;
        [SerializeField] AudioSource loopSource;   // необязательно: шипение герметика на время удержания

        InputAction fire;
        float leak, visor, progress;
        Vector3 modelRest;
        bool modelRestSet;

        public PatchState State { get; private set; }
        public float Progress => progress;
        public int PatchesLeft => patches;
        public bool IsSelected => ToolSelector.IsActive(ToolSlot.Patch);
        public float HoldSeconds => holdSeconds;
        bool NeedsRepair => leak > 0.001f || visor > 0.001f;

        public event Action Applied;

        /// <summary>Пополнение запаса (лут, станция ремонта).</summary>
        public void AddPatches(int count) => patches = Mathf.Max(0, patches + count);

        void Awake()
        {
            fire = new InputAction("PatchApply", InputActionType.Button, "<Mouse>/leftButton");
            fire.AddBinding("<Gamepad>/rightTrigger");
        }

        void OnEnable()
        {
            fire.Enable();
            PlayerVitalsEvents.OnSuitLeakChanged += OnLeak;
            PlayerVitalsEvents.OnVisorDamageChanged += OnVisor;
        }

        void OnDisable()
        {
            fire.Disable();
            PlayerVitalsEvents.OnSuitLeakChanged -= OnLeak;
            PlayerVitalsEvents.OnVisorDamageChanged -= OnVisor;
            Cancel();
        }

        void OnDestroy() => fire?.Dispose();

        void OnLeak(bool hasLeak) => leak = hasLeak ? 1f : 0f;
        void OnVisor(int stage) => visor = Mathf.Clamp01(stage / 3f);

        void Update()
        {
            bool selected = IsSelected;
            if (viewModel != null)
            {
                if (viewModel.activeSelf != selected) viewModel.SetActive(selected);
                AnimateModel();
            }

            if (!selected || !ToolSelector.CanAct) { Cancel(); State = PatchState.Idle; return; }

            if (patches <= 0) State = PatchState.NoPatches;
            else if (!NeedsRepair) State = PatchState.NoDamage;
            else State = fire.IsPressed() ? PatchState.Applying : PatchState.Idle;

            if (State != PatchState.Applying) { Cancel(); return; }

            if (progress <= 0f && loopSource != null) loopSource.Play();
            progress += Time.deltaTime / Mathf.Max(0.1f, holdSeconds);
            if (progress >= 1f) Apply();
        }

        void Apply()
        {
            patches--;
            Cancel();
            if (PlayerVitalsEvents.HasSuitPatchListener) PlayerVitalsEvents.RequestSuitPatch();
            else
            {
                PlayerVitalsEvents.RaiseSuitLeakChanged(false);
                PlayerVitalsEvents.RaiseVisorDamageChanged(0);
            }
            Applied?.Invoke();
        }

        void Cancel()
        {
            progress = 0f;
            if (loopSource != null && loopSource.isPlaying) loopSource.Stop();
        }

        // Пока идёт наложение, модель плавно прижимается к стеклу.
        void AnimateModel()
        {
            if (!modelRestSet) { modelRest = viewModel.transform.localPosition; modelRestSet = true; }
            Vector3 target = modelRest + Vector3.forward * (pressDepth * Mathf.SmoothStep(0f, 1f, progress));
            viewModel.transform.localPosition = Vector3.MoveTowards(viewModel.transform.localPosition, target, 0.6f * Time.deltaTime);
        }
    }
}
