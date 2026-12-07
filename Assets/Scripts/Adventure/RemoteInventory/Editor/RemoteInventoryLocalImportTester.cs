namespace LoL.RemoteInventoryAssets.Editor
{
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using GLTFast;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Imports a local GLB into <c>RemoteInventoryLocalTest</c> after the user picks a
    /// handheld type, parenting it at the BalloonProxy or HandheldProxy slot.
    /// </summary>
    public static class RemoteInventoryLocalImportTester
    {
        [Serializable]
        private sealed class MetadataHandheldTypeDto
        {
            public string handheld_type;
        }

        /// <summary>
        /// Opens a file picker, then imports the selected GLB into the local test scene.
        /// Menu entry lives in Bootstrap so it remains visible before glTFast compiles.
        /// </summary>
        public static void ImportAssetForLocalTestMenu()
        {
            var initialDirectory = EditorPrefs.GetString(
                RemoteInventoryAssetExportConstants.LastLocalImportGlbPrefsKey,
                string.Empty);
            if (!string.IsNullOrEmpty(initialDirectory) && File.Exists(initialDirectory))
                initialDirectory = Path.GetDirectoryName(initialDirectory) ?? string.Empty;

            var glbPath = EditorUtility.OpenFilePanel(
                "Select Remote Inventory GLB",
                initialDirectory,
                "glb");

            if (string.IsNullOrEmpty(glbPath))
                return;

            _ = ImportAsync(glbPath);
        }

        /// <summary>
        /// Opens the local test scene and instantiates <paramref name="glbPath"/> on the
        /// matching proxy slot. Returns false when setup fails before the async load.
        /// </summary>
        public static bool TryImport(string glbPath, out string errorMessage)
        {
            errorMessage = null;

            if (string.IsNullOrEmpty(glbPath) || !File.Exists(glbPath))
            {
                errorMessage = "GLB file not found.";
                return false;
            }

            _ = ImportAsync(glbPath);
            return true;
        }

        private static async Task ImportAsync(string glbPath)
        {
            try
            {
                EditorUtility.DisplayProgressBar(
                    "Remote Inventory Local Import",
                    "Opening local test scene…",
                    0.1f);

                if (!TryOpenLocalTestScene(out var openError))
                {
                    EditorUtility.DisplayDialog(
                        "Remote Inventory Local Import",
                        openError,
                        "OK");
                    return;
                }

                if (!TryFindAvatarProxyRoot(out var avatarRoot))
                {
                    EditorUtility.DisplayDialog(
                        "Remote Inventory Local Import",
                        $"Could not find '{RemoteInventoryAssetExportConstants.AvatarProxyRootName}' " +
                        "in the local test scene.",
                        "OK");
                    return;
                }

                if (!TryFindProxyChildren(
                        avatarRoot.transform,
                        out var balloonProxy,
                        out var handheldProxy,
                        out var proxyError))
                {
                    EditorUtility.DisplayDialog(
                        "Remote Inventory Local Import",
                        proxyError,
                        "OK");
                    return;
                }

                EditorUtility.ClearProgressBar();

                var defaultType = ReadHandheldTypeFromSiblingMetadata(glbPath);
                if (!TryPromptHandheldType(defaultType, out var handheldType))
                    return;

                EditorUtility.DisplayProgressBar(
                    "Remote Inventory Local Import",
                    "Preparing preview…",
                    0.3f);

                ClearPreviousImport(avatarRoot.transform);
                DeactivateProxyPlaceholders(balloonProxy, handheldProxy);

                var attachProxy = ResolveAttachProxy(handheldType, balloonProxy, handheldProxy);

                EditorUtility.DisplayProgressBar(
                    "Remote Inventory Local Import",
                    "Loading GLB…",
                    0.45f);

                var importRoot = CreateImportRoot(attachProxy);
                var loaded = await LoadGlbUnderParentAsync(glbPath, importRoot.transform);
                if (!loaded)
                {
                    UnityEngine.Object.DestroyImmediate(importRoot);
                    EditorUtility.DisplayDialog(
                        "Remote Inventory Local Import",
                        $"Failed to load GLB:\n{glbPath}",
                        "OK");
                    return;
                }

                ApplySharedMaterial(importRoot);
                ReportMaterialValidation(importRoot);

                EditorPrefs.SetString(
                    RemoteInventoryAssetExportConstants.LastLocalImportGlbPrefsKey,
                    glbPath);

                Selection.activeGameObject = importRoot;
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.FrameSelected();

                Debug.Log(
                    $"[RemoteInventoryLocalImport] Instantiated '{Path.GetFileName(glbPath)}' " +
                    $"at {attachProxy.name} (handheld_type={handheldType}).");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog(
                    "Remote Inventory Local Import",
                    $"Import failed:\n{ex.Message}",
                    "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static bool TryPromptHandheldType(string defaultType, out string handheldType)
        {
            handheldType = null;
            var selected = HandheldTypePromptWindow.ShowModal(NormalizeHandheldType(defaultType));
            if (string.IsNullOrEmpty(selected))
                return false;

            handheldType = selected;
            return true;
        }
        private static bool TryOpenLocalTestScene(out string errorMessage)
        {
            errorMessage = null;
            var scenePath = RemoteInventoryAssetExportConstants.LocalTestScenePath;
            var absolute = ToAbsoluteProjectPath(scenePath);
            if (!File.Exists(absolute))
            {
                errorMessage = $"Local test scene not found at '{scenePath}'.";
                return false;
            }

            var active = SceneManager.GetActiveScene();
            if (active.IsValid() &&
                string.Equals(active.path, scenePath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                errorMessage = "Save was cancelled.";
                return false;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return true;
        }

        private static bool TryFindAvatarProxyRoot(out GameObject avatarRoot)
        {
            avatarRoot = null;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
                return false;

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null)
                    continue;

                if (string.Equals(
                        root.name,
                        RemoteInventoryAssetExportConstants.AvatarProxyRootName,
                        StringComparison.Ordinal))
                {
                    avatarRoot = root;
                    return true;
                }

                var nested = FindChildByName(
                    root.transform,
                    RemoteInventoryAssetExportConstants.AvatarProxyRootName);
                if (nested != null)
                {
                    avatarRoot = nested.gameObject;
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindProxyChildren(
            Transform avatarRoot,
            out Transform balloonProxy,
            out Transform handheldProxy,
            out string errorMessage)
        {
            balloonProxy = FindChildByName(
                avatarRoot,
                RemoteInventoryAssetExportConstants.BalloonProxyChildName);
            handheldProxy = FindChildByName(
                avatarRoot,
                RemoteInventoryAssetExportConstants.HandheldProxyChildName);

            if (balloonProxy == null || handheldProxy == null)
            {
                errorMessage =
                    $"Expected children '{RemoteInventoryAssetExportConstants.BalloonProxyChildName}' " +
                    $"and '{RemoteInventoryAssetExportConstants.HandheldProxyChildName}' under " +
                    $"'{RemoteInventoryAssetExportConstants.AvatarProxyRootName}'.";
                return false;
            }

            errorMessage = null;
            return true;
        }

        private static Transform FindChildByName(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name))
                return null;

            if (string.Equals(root.name, name, StringComparison.Ordinal))
                return root;

            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindChildByName(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static string ReadHandheldTypeFromSiblingMetadata(string glbPath)
        {
            var directory = Path.GetDirectoryName(glbPath);
            if (string.IsNullOrEmpty(directory))
                return RemoteInventoryAssetExportConstants.DefaultHandheldType;

            var metadataPath = Path.Combine(
                directory,
                RemoteInventoryAssetExportConstants.MetadataFileName);
            if (!File.Exists(metadataPath))
                return RemoteInventoryAssetExportConstants.DefaultHandheldType;

            try
            {
                var json = File.ReadAllText(metadataPath);
                var dto = JsonUtility.FromJson<MetadataHandheldTypeDto>(json);
                return NormalizeHandheldType(dto != null ? dto.handheld_type : null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning(
                    $"[RemoteInventoryLocalImport] Could not read {metadataPath}: {ex.Message}. " +
                    $"Falling back to {RemoteInventoryAssetExportConstants.DefaultHandheldType}.");
                return RemoteInventoryAssetExportConstants.DefaultHandheldType;
            }
        }

        private static string NormalizeHandheldType(string handheldType)
        {
            if (string.IsNullOrWhiteSpace(handheldType))
                return RemoteInventoryAssetExportConstants.DefaultHandheldType;

            var trimmed = handheldType.Trim();
            if (trimmed == RemoteInventoryAssetExportConstants.HandheldTypeHandheld
                || trimmed == RemoteInventoryAssetExportConstants.HandheldTypeArmAligned
                || trimmed == RemoteInventoryAssetExportConstants.HandheldTypeFlying)
            {
                return trimmed;
            }

            return RemoteInventoryAssetExportConstants.DefaultHandheldType;
        }

        private static Transform ResolveAttachProxy(
            string handheldType,
            Transform balloonProxy,
            Transform handheldProxy)
        {
            return handheldType == RemoteInventoryAssetExportConstants.HandheldTypeFlying
                ? balloonProxy
                : handheldProxy;
        }

        private static void ClearPreviousImport(Transform avatarRoot)
        {
            var existing = FindChildByName(
                avatarRoot,
                RemoteInventoryAssetExportConstants.LocalImportRootName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        private static void DeactivateProxyPlaceholders(Transform balloonProxy, Transform handheldProxy)
        {
            if (balloonProxy != null)
                balloonProxy.gameObject.SetActive(false);
            if (handheldProxy != null)
                handheldProxy.gameObject.SetActive(false);
        }

        private static GameObject CreateImportRoot(Transform attachProxy)
        {
            var importRoot = new GameObject(RemoteInventoryAssetExportConstants.LocalImportRootName);
            importRoot.hideFlags = HideFlags.DontSave;
            importRoot.transform.SetParent(attachProxy.parent, false);
            importRoot.transform.localPosition = attachProxy.localPosition;
            importRoot.transform.localRotation = attachProxy.localRotation;
            importRoot.transform.localScale = attachProxy.localScale;
            return importRoot;
        }

        private static void ApplySharedMaterial(GameObject importRoot)
        {
            var material = LoadSharedMaterialAsset();
            if (material == null || importRoot == null)
                return;

            var renderers = importRoot.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                if (renderer == null)
                    continue;

                var slotCount = renderer.sharedMaterials != null && renderer.sharedMaterials.Length > 0
                    ? renderer.sharedMaterials.Length
                    : 1;
                var materials = new Material[slotCount];
                for (var i = 0; i < slotCount; i++)
                    materials[i] = material;

                renderer.sharedMaterials = materials;
            }
        }

        private static Material LoadSharedMaterialAsset()
        {
            var awakening = AssetDatabase.LoadAssetAtPath<Material>(
                RemoteInventoryAssetExportConstants.AwakeningSharedMaterialPath);
            if (awakening != null)
                return awakening;

            return AssetDatabase.LoadAssetAtPath<Material>(
                RemoteInventoryAssetExportConstants.DefaultExportMaterialPath);
        }

        private static void ReportMaterialValidation(GameObject importRoot)
        {
            var report = ValidateSharedMaterialApplied(importRoot);
            if (report == null)
                return;

            if (report.AllPassed)
            {
                Debug.Log(
                    "[RemoteInventoryLocalImport] Material check passed — " +
                    "imported mesh renderers use the shared Handheld material instance.");
                return;
            }

            Debug.LogWarning("[RemoteInventoryLocalImport] Material check failed:\n" + report.Summary);
            EditorUtility.DisplayDialog(
                "Remote Inventory Local Import — Material Check",
                "Imported mesh renderers are not using the shared remote inventory material.\n\n" +
                report.Summary +
                "\n\nExpected material:\n" +
                RemoteInventoryAssetExportConstants.AwakeningSharedMaterialPath,
                "OK");
        }

        private static MaterialValidationReport ValidateSharedMaterialApplied(GameObject importRoot)
        {
            var expectedMaterial = LoadSharedMaterialAsset();
            if (expectedMaterial == null)
            {
                Debug.LogWarning(
                    "[RemoteInventoryLocalImport] Shared material asset is missing; " +
                    "skipped material validation.");
                return null;
            }

            var renderers = importRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                return new MaterialValidationReport
                {
                    AllPassed = false,
                    Summary = "No MeshRenderer / SkinnedMeshRenderer found on the imported GLB.",
                };
            }

            var failures = new System.Text.StringBuilder();
            var checkedSlots = 0;

            foreach (var renderer in renderers)
            {
                if (renderer == null)
                    continue;

                var materials = renderer.sharedMaterials;
                if (materials == null || materials.Length == 0)
                {
                    failures.AppendLine($"• {renderer.name}: no shared materials.");
                    continue;
                }

                for (var i = 0; i < materials.Length; i++)
                {
                    checkedSlots++;
                    var material = materials[i];
                    if (material == expectedMaterial)
                        continue;

                    failures.AppendLine(
                        $"• {renderer.name}[{i}]: expected shared instance " +
                        $"'{expectedMaterial.name}', got " +
                        $"'{(material != null ? material.name : "null")}'.");
                }
            }

            if (checkedSlots == 0)
            {
                return new MaterialValidationReport
                {
                    AllPassed = false,
                    Summary = "No material slots found on imported renderers.",
                };
            }

            if (failures.Length == 0)
            {
                return new MaterialValidationReport
                {
                    AllPassed = true,
                    Summary = $"Checked {checkedSlots} material slot(s); all use the shared instance.",
                };
            }

            return new MaterialValidationReport
            {
                AllPassed = false,
                Summary = failures.ToString().TrimEnd(),
            };
        }

        private static async Task<bool> LoadGlbUnderParentAsync(string glbPath, Transform parent)
        {
            // UninterruptedDeferAgent avoids the default TimeBudgetPerFrameDeferAgent, which
            // creates a DontDestroyOnLoad GameObject and only works in Play Mode.
            var gltf = new GltfImport(deferAgent: new UninterruptedDeferAgent());
            var loaded = await gltf.LoadFile(glbPath);
            if (!loaded)
                return false;

            var instantiated = await gltf.InstantiateMainSceneAsync(parent);
            if (!instantiated || parent.childCount == 0)
            {
                // Some exporters omit the root scene index; fall back to scene 0.
                instantiated = await gltf.InstantiateSceneAsync(parent, 0);
            }

            if (instantiated)
                SetDontSaveRecursively(parent.gameObject);

            return instantiated;
        }

        private static void SetDontSaveRecursively(GameObject root)
        {
            if (root == null)
                return;

            root.hideFlags |= HideFlags.DontSave;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (var transform in transforms)
            {
                if (transform != null && transform.gameObject != null)
                    transform.gameObject.hideFlags |= HideFlags.DontSave;
            }
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.GetFullPath(Path.Combine(projectRoot ?? string.Empty, assetPath));
        }

        private sealed class MaterialValidationReport
        {
            public bool AllPassed { get; set; }

            public string Summary { get; set; }
        }
    }

    /// <summary>
    /// Modal prompt for choosing a handheld type before local GLB preview instantiation.
    /// </summary>
    internal sealed class HandheldTypePromptWindow : EditorWindow
    {
        private string _selectedType = RemoteInventoryAssetExportConstants.DefaultHandheldType;
        private bool _confirmed;

        public static string ShowModal(string defaultType)
        {
            var window = CreateInstance<HandheldTypePromptWindow>();
            window.titleContent = new GUIContent("Select Handheld Type");
            window._selectedType = string.IsNullOrEmpty(defaultType)
                ? RemoteInventoryAssetExportConstants.DefaultHandheldType
                : defaultType;
            window.minSize = new Vector2(360f, 220f);
            window.maxSize = new Vector2(420f, 280f);
            window.ShowModalUtility();
            return window._confirmed ? window._selectedType : null;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Preview Handheld Type", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Flying attaches at BalloonProxy. Handheld and Arm Aligned attach at HandheldProxy.",
                MessageType.Info);

            EditorGUILayout.Space(8f);
            DrawOption(
                RemoteInventoryAssetExportConstants.HandheldTypeHandheld,
                "Handheld");
            DrawOption(
                RemoteInventoryAssetExportConstants.HandheldTypeArmAligned,
                "Arm Aligned");
            DrawOption(
                RemoteInventoryAssetExportConstants.HandheldTypeFlying,
                "Flying");

            EditorGUILayout.Space(16f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Cancel", GUILayout.Width(90f), GUILayout.Height(28f)))
            {
                _confirmed = false;
                Close();
            }

            if (GUILayout.Button("Preview", GUILayout.Width(90f), GUILayout.Height(28f)))
            {
                _confirmed = true;
                Close();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawOption(string value, string label)
        {
            var selected = string.Equals(_selectedType, value, StringComparison.Ordinal);
            if (GUILayout.Toggle(selected, label, EditorStyles.radioButton) && !selected)
                _selectedType = value;
        }
    }
}
