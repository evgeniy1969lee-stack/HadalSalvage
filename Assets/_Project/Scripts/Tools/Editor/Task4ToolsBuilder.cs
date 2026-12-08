#if UNITY_EDITOR
using Hadal.Player;
using Hadal.Tools;
using Hadal.UI;
using Hadal.UI.Debugging;
using UnityEngine;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Собирает инструменты Задачи 4: ремкомплект скафандра (модель в руке + SuitPatchTool), окно рюкзака, подсказку заплатки
    /// и отладочные объекты песочницы. Вызывается из CreatePlayerRig.
    /// </summary>
    public static class Task4ToolsBuilder
    {
        public static SuitPatchTool Add(GameObject root, GameObject camGo, PlayerInputReader input)
        {
            Material body = Task3ToolsBuilder.Lit("M_Dev2_PatchKit", new Color(0.12f, 0.15f, 0.16f), 0.4f);
            Material tip = Task3ToolsBuilder.Lit("M_Dev2_PatchTip", new Color(0.9f, 0.55f, 0.12f), 0.3f);

            var model = new GameObject("PatchKitModel").transform;
            model.SetParent(camGo.transform, false);
            model.localPosition = new Vector3(0.2f, -0.2f, 0.42f);
            model.localRotation = Quaternion.Euler(8f, -12f, 0f);
            Task3ToolsBuilder.Part(model, "Body", PrimitiveType.Cube, Vector3.zero, new Vector3(0.09f, 0.06f, 0.16f), body);
            var nozzle = Task3ToolsBuilder.Part(model, "Nozzle", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.1f), new Vector3(0.05f, 0.03f, 0.05f), tip);
            nozzle.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Task3ToolsBuilder.Part(model, "PatchDisc", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, -0.02f), new Vector3(0.07f, 0.008f, 0.07f), tip);
            model.gameObject.SetActive(false);

            var patch = camGo.AddComponent<SuitPatchTool>();
            Task3ToolsBuilder.Set(patch, "viewModel", model.gameObject);

            var screen = root.AddComponent<InventoryScreenUI>();
            Task3ToolsBuilder.Set(screen, "input", input);
            return patch;
        }

        public static void AddHud(GameObject hudCanvas, SuitPatchTool patch)
        {
            var hud = hudCanvas.AddComponent<SuitPatchHUD>();
            Task3ToolsBuilder.Set(hud, "tool", patch);
        }

        public static void BuildSandbox(Transform parent)
        {
            var go = new GameObject("Debug_Inventory");
            go.transform.SetParent(parent, false);
            go.AddComponent<DebugInventoryHolder>();
            go.AddComponent<DebugSuitDamage>();
        }
    }
}
#endif
