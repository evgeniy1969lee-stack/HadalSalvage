using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using HadalSalvage.Core;
using HadalSalvage.Generation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("HadalSalvage.Tests.EditMode")]

namespace HadalSalvage.EditorTools
{
    public sealed class RoomValidatorWindow : EditorWindow
    {
        private const string PrefabsFolder = "Assets/_Project/Prefabs";
        private const string RoomsFolder = PrefabsFolder + "/Rooms";
        private const string ArtFolder = PrefabsFolder + "/RoomArt";
        private const string ArtSuffix = "_Art";
        private const string PropPrefix = "Prop_";
        private const string RoomPrefix = "Room_";
        private const float CheckWidth = 64f;
        private const float ActionWidth = 105f;
        private static readonly string[] Columns = { "Metadata", "Bounds", "Sockets", "Floor", "Loot / Hide", "Scripts" };

        private readonly List<RoomRow> _rows = new();
        private Vector2 _scroll;
        private string _message;
        private MessageType _messageType;

        [MenuItem("Hadal/Validate All Rooms")]
        private static void Open()
        {
            var window = GetWindow<RoomValidatorWindow>("Room Validator");
            window.minSize = new Vector2(750f, 240f);
        }

        private void OnEnable() => Refresh();
        private void OnProjectChange() => Refresh();
        private void OnSelectionChange() => Repaint();

        private void Refresh()
        {
            _rows.Clear();
            string[] folders = new[] { RoomsFolder, ArtFolder }.Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0)
            {
                return;
            }

            int floorLayer = LayerMask.NameToLayer("NavMeshWalkable");
            var paths = AssetDatabase.FindAssets("t:Prefab", folders)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && !IsIgnoredRoomArtPrefab(path))
                .OrderBy(path => path, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    _rows.Add(new RoomRow(path, prefab, RoomPrefabValidation.Validate(prefab, floorLayer)));
                }
            }
        }

        private void OnGUI()
        {
            var selected = Selection.activeObject as GameObject;
            string wrapperName = GetWrapperName(selected);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate All Rooms", GUILayout.Width(150f)))
                {
                    Refresh();
                }

                using (new EditorGUI.DisabledScope(wrapperName == null))
                {
                    if (GUILayout.Button(new GUIContent("Auto-Wrap RoomArt", "Select a room prefab (Corridor_*, Room_*, with or without _Art) in Prefabs/RoomArt."), GUILayout.Width(150f)))
                    {
                        WrapSelected(selected, wrapperName);
                    }
                }
            }

            if (!string.IsNullOrEmpty(_message))
            {
                EditorGUILayout.HelpBox(_message, _messageType);
            }

            if (LayerMask.NameToLayer("NavMeshWalkable") < 0)
            {
                EditorGUILayout.HelpBox("The project has no NavMeshWalkable layer.", MessageType.Warning);
            }

            if (_rows.Count == 0)
            {
                EditorGUILayout.HelpBox("No prefabs found in Prefabs/Rooms or Prefabs/RoomArt.", MessageType.Info);
                return;
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Prefab", EditorStyles.boldLabel, GUILayout.ExpandWidth(true));
                    foreach (string column in Columns)
                    {
                        EditorGUILayout.LabelField(column, EditorStyles.boldLabel, GUILayout.Width(CheckWidth));
                    }

                    GUILayout.Space(ActionWidth);
                }

                foreach (RoomRow row in _rows)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(new GUIContent(row.Path.Substring(PrefabsFolder.Length + 1), row.Path),
                            GUILayout.ExpandWidth(true));
                        foreach (string error in row.Errors)
                        {
                            EditorGUILayout.LabelField(new GUIContent(error == null ? "✅" : "❌", error ?? "Passed"),
                                GUILayout.Width(CheckWidth));
                        }

                        if (GUILayout.Button("Select Prefab", GUILayout.Width(ActionWidth)))
                        {
                            Selection.activeObject = row.Prefab;
                            EditorGUIUtility.PingObject(row.Prefab);
                        }
                    }
                }
            }
        }

        internal static bool IsIgnoredRoomArtPrefab(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith(ArtFolder + "/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            return fileName.StartsWith(PropPrefix, StringComparison.OrdinalIgnoreCase);
        }

        internal static string GetWrapperNameForAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path) ||
                !path.StartsWith(ArtFolder + "/", StringComparison.OrdinalIgnoreCase) ||
                !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                IsIgnoredRoomArtPrefab(path))
            {
                return null;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            if (name.EndsWith(ArtSuffix, StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - ArtSuffix.Length);
            }

            if (string.IsNullOrEmpty(name) || string.Equals(name, RoomPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return name.StartsWith(RoomPrefix, StringComparison.Ordinal) ? name : RoomPrefix + name;
        }

        private static string GetWrapperName(GameObject source)
        {
            if (source == null)
            {
                return null;
            }

            string path = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) != source)
            {
                return null;
            }

            return GetWrapperNameForAssetPath(path);
        }

        private void WrapSelected(GameObject source, string wrapperName)
        {
            string path = $"{RoomsFolder}/{wrapperName}.prefab";
            try
            {
                if (!AssetDatabase.IsValidFolder(RoomsFolder))
                {
                    AssetDatabase.CreateFolder(PrefabsFolder, "Rooms");
                }

                Selection.activeObject = RoomArtWrapper.Create(source, path);
                EditorGUIUtility.PingObject(Selection.activeObject);
                _message = $"Created {path}. Review its validation results.";
                _messageType = MessageType.Info;
                Refresh();
            }
            catch (Exception error)
            {
                _message = error.Message;
                _messageType = MessageType.Error;
            }
        }

        private sealed class RoomRow
        {
            public readonly string Path;
            public readonly GameObject Prefab;
            public readonly string[] Errors;

            public RoomRow(string path, GameObject prefab, string[] errors)
            {
                Path = path;
                Prefab = prefab;
                Errors = errors;
            }
        }
    }

    internal static class RoomPrefabValidation
    {
        internal const float Grid = 4f;
        internal const float GridTolerance = 0.01f;
        private const float SocketEdgeTolerance = 0.05f;

        internal static string[] Validate(GameObject prefab, int floorLayer)
        {
            var metadata = prefab.GetComponent<RoomMetadata>();
            Bounds bounds = metadata != null ? metadata.GetLocalBounds() : default;
            bool validFootprint = bounds.size.x > 0f && bounds.size.z > 0f &&
                                  float.IsFinite(bounds.size.x) && float.IsFinite(bounds.size.z);
            return new[]
            {
                metadata != null ? null : "The prefab root needs RoomMetadata.",
                validFootprint && FitsGrid(bounds.size.x) && FitsGrid(bounds.size.z)
                    ? null : "RoomMetadata must define positive X and Z sizes in multiples of 4 m.",
                CheckSockets(prefab, validFootprint ? bounds : (Bounds?)null),
                CheckFloor(prefab, metadata != null ? metadata.BoundsCollider : null, floorLayer),
                CheckGameplay(prefab, metadata),
                CheckScripts(prefab)
            };
        }

        private static bool FitsGrid(float size)
        {
            float cells = Mathf.Round(size / Grid);
            return cells >= 1f && Mathf.Abs(size - cells * Grid) <= GridTolerance;
        }

        private static string CheckSockets(GameObject prefab, Bounds? bounds)
        {
            var sockets = prefab.GetComponentsInChildren<DoorSocket>(true);
            if (sockets.Length == 0)
            {
                return "Add at least one DoorSocket at the room perimeter.";
            }

            if (!bounds.HasValue)
            {
                return "Valid room bounds are required to check socket placement and direction.";
            }

            string[] invalid = sockets.Where(socket => !FacesOutward(prefab.transform, socket.transform, bounds.Value))
                .Select(socket => PathInPrefab(socket.transform, prefab.transform)).ToArray();
            return invalid.Length == 0 ? null : "Place these sockets at the perimeter with +Z pointing out:\n" +
                string.Join("\n", invalid);
        }

        private static bool FacesOutward(Transform room, Transform socket, Bounds bounds)
        {
            Vector3 position = room.InverseTransformPoint(socket.position);
            Vector3 forward = room.InverseTransformDirection(socket.forward);
            Vector3 radial = position - bounds.center;
            radial.y = 0f;
            if (Vector3.Dot(forward, radial.normalized) <= 0.5f ||
                Mathf.Abs(radial.x) > bounds.extents.x + SocketEdgeTolerance ||
                Mathf.Abs(radial.z) > bounds.extents.z + SocketEdgeTolerance)
            {
                return false;
            }

            bool facesXEdge = Mathf.Abs(Mathf.Abs(radial.x) - bounds.extents.x) <= SocketEdgeTolerance &&
                              forward.x * Mathf.Sign(radial.x) > 0.5f;
            bool facesZEdge = Mathf.Abs(Mathf.Abs(radial.z) - bounds.extents.z) <= SocketEdgeTolerance &&
                              forward.z * Mathf.Sign(radial.z) > 0.5f;
            return facesXEdge || facesZEdge;
        }

        private static string CheckFloor(GameObject prefab, BoxCollider footprint, int floorLayer)
        {
            if (floorLayer < 0)
            {
                return "Define the NavMeshWalkable layer in Project Settings.";
            }

            bool hasFloor = prefab.GetComponentsInChildren<Collider>(true).Any(collider =>
                collider != footprint && collider.enabled && !collider.isTrigger &&
                collider.gameObject.layer == floorLayer && IsActiveInPrefab(collider.transform));
            return hasFloor ? null : "Add an active, enabled floor collider on NavMeshWalkable.";
        }

        private static bool IsActiveInPrefab(Transform node)
        {
            for (Transform current = node; current != null; current = current.parent)
            {
                if (!current.gameObject.activeSelf)
                {
                    return false;
                }
            }

            return true;
        }

        private static string CheckGameplay(GameObject prefab, RoomMetadata metadata)
        {
            if (metadata != null &&
                metadata.Role is RoomRole.Connector or RoomRole.StartAirlock or RoomRole.ExtractionPod)
            {
                return null;
            }

            bool hasPoint = prefab.GetComponentInChildren<LootSpawnPoint>(true) != null ||
                prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(component => component is IHidable);
            return hasPoint ? null : "Add a LootSpawnPoint or an IHidable component.";
        }

        private static string CheckScripts(GameObject prefab)
        {
            string[] missing = prefab.GetComponentsInChildren<Transform>(true)
                .Where(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) > 0)
                .Select(node => PathInPrefab(node, prefab.transform)).ToArray();
            return missing.Length == 0 ? null : "Missing Scripts:\n" + string.Join("\n", missing);
        }

        private static string PathInPrefab(Transform node, Transform root) =>
            node == root ? root.name : AnimationUtility.CalculateTransformPath(node, root);
    }

    internal static class RoomArtWrapper
    {
        internal static GameObject Create(GameObject source, string destinationPath)
        {
            if (AssetDatabase.LoadMainAssetAtPath(destinationPath) != null || File.Exists(destinationPath))
            {
                throw new InvalidOperationException($"A prefab already exists at {destinationPath}.");
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                string name = Path.GetFileNameWithoutExtension(destinationPath);
                var root = new GameObject(name);
                SceneManager.MoveGameObjectToScene(root, preview);
                var nestedArt = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                var metadata = root.AddComponent<RoomMetadata>();
                var sourceMetadata = nestedArt.GetComponent<RoomMetadata>();
                Bounds bounds = GetFootprint(root.transform, nestedArt, sourceMetadata, metadata.GetLocalBounds());
                var footprint = root.AddComponent<BoxCollider>();
                footprint.isTrigger = true;
                footprint.center = bounds.center;
                footprint.size = bounds.size;
                metadata.ConfigureForProceduralSetup(name, sourceMetadata != null ? sourceMetadata.Role : RoomRole.Standard,
                    bounds, footprint);

                GameObject wrapper = PrefabUtility.SaveAsPrefabAsset(root, destinationPath);
                return wrapper != null ? wrapper : throw new InvalidOperationException($"Could not save {destinationPath}.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static Bounds GetFootprint(Transform root, GameObject art, RoomMetadata sourceMetadata, Bounds fallback)
        {
            Bounds? combined = null;
            if (sourceMetadata != null)
            {
                IncludeBounds(ref combined, root, sourceMetadata.transform, sourceMetadata.GetLocalBounds());
            }
            else
            {
                foreach (var mesh in art.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mesh.sharedMesh != null)
                    {
                        IncludeBounds(ref combined, root, mesh.transform, mesh.sharedMesh.bounds);
                    }
                }

                foreach (var renderer in art.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    IncludeBounds(ref combined, root, renderer.transform, renderer.localBounds);
                }

                foreach (var box in art.GetComponentsInChildren<BoxCollider>(true))
                {
                    IncludeBounds(ref combined, root, box.transform, new Bounds(box.center, box.size));
                }

                foreach (var mesh in art.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (mesh.sharedMesh != null)
                    {
                        IncludeBounds(ref combined, root, mesh.transform, mesh.sharedMesh.bounds);
                    }
                }
            }

            Bounds bounds = combined ?? fallback;
            Vector3 size = bounds.size;
            size.x = SnapUp(size.x);
            size.z = SnapUp(size.z);
            if (size.y < RoomPrefabValidation.GridTolerance)
            {
                bounds.center += Vector3.up * (fallback.size.y * 0.5f);
                size.y = fallback.size.y;
            }

            bounds.size = size;
            return bounds;
        }

        private static float SnapUp(float size) =>
            Mathf.Max(1f, Mathf.Ceil((size - RoomPrefabValidation.GridTolerance) / RoomPrefabValidation.Grid)) *
            RoomPrefabValidation.Grid;

        private static void IncludeBounds(ref Bounds? combined, Transform root, Transform child, Bounds bounds)
        {
            Matrix4x4 toRoot = root.worldToLocalMatrix * child.localToWorldMatrix;
            Bounds result = combined ?? new Bounds(toRoot.MultiplyPoint3x4(bounds.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var signs = new Vector3((corner & 1) == 0 ? -1f : 1f,
                    (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                result.Encapsulate(toRoot.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, signs)));
            }

            combined = result;
        }
    }
}
