namespace LoL.RemoteInventoryAssets.Editor
{
    using System.Threading.Tasks;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Focused editor wizard that validates and exports a remote inventory asset package.
    /// </summary>
    public sealed class RemoteInventoryAssetExportWizard : EditorWindow
    {
        private string _title = string.Empty;
        private string _description = string.Empty;
        private string _handheldType = RemoteInventoryAssetExportConstants.DefaultHandheldType;
        private Texture2D _icon;
        private GameObject _modelPrefab;
        private Vector2 _scroll;

        private Texture2D _handheldTypeExampleHandheld;
        private Texture2D _handheldTypeExampleArmAligned;
        private Texture2D _handheldTypeExampleFlying;

        private RemoteInventoryAssetValidator.ValidationResult _validation;
        private bool _isExporting;
        private string _statusMessage;
        private MessageType _statusType = MessageType.None;

        private string _lastZipPath;
        private string _lastGlbPath;
        private string _lastOutputDirectory;
        private bool _exportSucceeded;

        [MenuItem(RemoteInventoryAssetExportConstants.MenuPath)]
        public static void ShowWindow()
        {
            var window = GetWindow<RemoteInventoryAssetExportWizard>(
                utility: true,
                title: RemoteInventoryAssetExportConstants.WindowTitle,
                focus: true);
            window.minSize = new Vector2(520f, 720f);
            window.ShowUtility();
            window.Focus();
        }

        private void OnEnable()
        {
            LoadHandheldTypeExamples();
            Revalidate();
        }

        private void OnDestroy()
        {
            RemoteInventoryHarnessTestLauncher.StopLocalHttpsServer();
        }

        private void LoadHandheldTypeExamples()
        {
            _handheldTypeExampleHandheld = AssetDatabase.LoadAssetAtPath<Texture2D>(
                RemoteInventoryAssetExportConstants.HandheldTypeHandheldExamplePath);
            _handheldTypeExampleArmAligned = AssetDatabase.LoadAssetAtPath<Texture2D>(
                RemoteInventoryAssetExportConstants.HandheldTypeArmAlignedExamplePath);
            _handheldTypeExampleFlying = AssetDatabase.LoadAssetAtPath<Texture2D>(
                RemoteInventoryAssetExportConstants.HandheldTypeFlyingExamplePath);
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Remote Inventory Asset", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                $"SDK Version {RemoteInventoryAssetExportConstants.SdkVersion}",
                EditorStyles.miniLabel);

            EditorGUILayout.Space(8f);
            DrawImportPanel();

            EditorGUILayout.Space(16f);
            DrawExportPanel();

            EditorGUILayout.EndScrollView();
        }

        private void DrawImportPanel()
        {
            EditorGUILayout.LabelField("Import", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Upload a package to the developer portal, preview a local GLB on the proxy avatar, " +
                "or serve local files over HTTPS and open the production Awakening WebGL client " +
                "(GLB-only, or full export package with icon + metadata).",
                MessageType.Info);

            if (!string.IsNullOrEmpty(_lastGlbPath))
                EditorGUILayout.LabelField("Last exported GLB", _lastGlbPath, EditorStyles.wordWrappedMiniLabel);

            if (!string.IsNullOrEmpty(_lastOutputDirectory))
            {
                EditorGUILayout.LabelField(
                    "Last export package",
                    _lastOutputDirectory,
                    EditorStyles.wordWrappedMiniLabel);
            }

            if (GUILayout.Button("Open Developer Upload Page", GUILayout.Height(28f)))
            {
                Application.OpenURL(RemoteInventoryAssetExportConstants.DevelopersUploadUrl);
            }

            if (GUILayout.Button("Open Handheld UV Mapper", GUILayout.Height(28f)))
            {
                Application.OpenURL(RemoteInventoryAssetExportConstants.HandheldUvMapperUrl);
            }

            if (GUILayout.Button("Discord UV Atlas Tutorial (Patrick Maher Games)", GUILayout.Height(28f)))
            {
                Application.OpenURL(RemoteInventoryAssetExportConstants.DiscordUvAtlasTutorialUrl);
            }

            if (GUILayout.Button("Preview in Local Test Scene", GUILayout.Height(28f)))
            {
                if (!TryResolveGlbPath(out var glbPath, out var resolveError))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        resolveError,
                        "OK");
                }
                else if (!RemoteInventoryLocalImportTester.TryImport(glbPath, out var importError))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        importError,
                        "OK");
                }
            }

            if (GUILayout.Button("Test Local GLB in Production WebGL", GUILayout.Height(28f)))
            {
                if (!TryResolveGlbPath(out var glbPath, out var resolveError))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        resolveError,
                        "OK");
                }
                else if (!RemoteInventoryHarnessTestLauncher.TryLaunch(glbPath, out var error))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        error,
                        "OK");
                }
            }

            if (GUILayout.Button("Test Full Export Package in Production WebGL", GUILayout.Height(28f)))
            {
                if (!TryResolvePackageDirectory(out var packageDir, out var resolveError))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        resolveError,
                        "OK");
                }
                else if (!RemoteInventoryHarnessTestLauncher.TryLaunchPackage(packageDir, out var error))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        error,
                        "OK");
                }
            }
        }

        private void DrawExportPanel()
        {
            EditorGUILayout.LabelField("Export", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Export writes a mesh-only GLB (no embedded materials/textures). " +
                "Awakening applies the shared Handheld material at load. " +
                "Use the Handheld UV Mapper to lay out UVs on the shared atlas, " +
                "then fill in metadata, assign a 256×256 PNG icon and a prefab (≤1000 triangles, scale 1) " +
                "using Handheld.mat, and export a folder + zip.",
                MessageType.Info);

            EditorGUI.BeginChangeCheck();

            DrawMetadataFields();
            EditorGUILayout.Space(8f);
            DrawAssetFields();

            if (EditorGUI.EndChangeCheck())
                Revalidate();

            EditorGUILayout.Space(12f);
            DrawValidationOutput();

            EditorGUILayout.Space(12f);
            DrawExportSection();

            if (_exportSucceeded)
            {
                EditorGUILayout.Space(8f);
                if (!string.IsNullOrEmpty(_lastOutputDirectory))
                    EditorGUILayout.LabelField("Folder", _lastOutputDirectory, EditorStyles.wordWrappedLabel);

                if (!string.IsNullOrEmpty(_lastZipPath))
                    EditorGUILayout.LabelField("Zip", _lastZipPath, EditorStyles.wordWrappedLabel);
            }
        }

        private bool TryResolveGlbPath(out string glbPath, out string errorMessage)
        {
            errorMessage = null;
            glbPath = null;

            var initialDirectory = string.Empty;
            if (!string.IsNullOrEmpty(_lastGlbPath) && System.IO.File.Exists(_lastGlbPath))
            {
                initialDirectory = System.IO.Path.GetDirectoryName(_lastGlbPath) ?? string.Empty;
            }
            else
            {
                var rememberedGlb = EditorPrefs.GetString(
                    RemoteInventoryAssetExportConstants.LastLocalImportGlbPrefsKey,
                    string.Empty);
                if (!string.IsNullOrEmpty(rememberedGlb) && System.IO.File.Exists(rememberedGlb))
                    initialDirectory = System.IO.Path.GetDirectoryName(rememberedGlb) ?? string.Empty;
                else if (!string.IsNullOrEmpty(_lastOutputDirectory))
                    initialDirectory = _lastOutputDirectory;
            }

            var selected = EditorUtility.OpenFilePanel(
                "Select Remote Inventory GLB",
                initialDirectory,
                "glb");

            if (string.IsNullOrEmpty(selected))
            {
                errorMessage = "No GLB selected.";
                return false;
            }

            _lastGlbPath = selected;
            glbPath = selected;
            EditorPrefs.SetString(
                RemoteInventoryAssetExportConstants.LastLocalImportGlbPrefsKey,
                selected);
            return true;
        }

        private bool TryResolvePackageDirectory(out string packageDirectory, out string errorMessage)
        {
            errorMessage = null;
            packageDirectory = null;

            var initialDirectory = !string.IsNullOrEmpty(_lastOutputDirectory)
                ? _lastOutputDirectory
                : EditorPrefs.GetString(
                    RemoteInventoryAssetExportConstants.LastExportPackagePrefsKey,
                    string.Empty);
            if (string.IsNullOrEmpty(initialDirectory))
            {
                initialDirectory = EditorPrefs.GetString(
                    RemoteInventoryAssetExportConstants.LastExportParentPrefsKey,
                    string.Empty);
            }

            var selected = EditorUtility.OpenFolderPanel(
                "Select Remote Inventory Export Package Folder",
                initialDirectory,
                string.Empty);

            if (string.IsNullOrEmpty(selected))
            {
                errorMessage = "No package folder selected.";
                return false;
            }

            if (!RemoteInventoryHarnessTestLauncher.TryValidatePackageDirectory(
                    selected,
                    out errorMessage))
            {
                return false;
            }

            _lastOutputDirectory = selected;
            packageDirectory = selected;
            EditorPrefs.SetString(
                RemoteInventoryAssetExportConstants.LastExportPackagePrefsKey,
                selected);
            return true;
        }

        private const string TitleControlName = "RemoteInventoryExport.Title";
        private const string DescriptionControlName = "RemoteInventoryExport.Description";

        private void DrawMetadataFields()
        {
            EditorGUILayout.LabelField("Metadata", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Title");
            _title = DrawLimitedTextField(
                TitleControlName,
                _title,
                RemoteInventoryAssetExportConstants.TitleMaxLength,
                multiline: false);
            EditorGUILayout.LabelField(
                $"{_title.Length}/{RemoteInventoryAssetExportConstants.TitleMaxLength}",
                GUILayout.Width(52f));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("Description");
            _description = DrawLimitedTextField(
                DescriptionControlName,
                _description,
                RemoteInventoryAssetExportConstants.DescriptionMaxLength,
                multiline: true,
                GUILayout.MinHeight(64f));
            EditorGUILayout.LabelField(
                $"{_description.Length}/{RemoteInventoryAssetExportConstants.DescriptionMaxLength}",
                EditorStyles.miniLabel);

            EditorGUILayout.Space(8f);
            DrawHandheldTypeSelector();
        }

        private void DrawHandheldTypeSelector()
        {
            EditorGUILayout.LabelField("Handheld Type", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Controls how the asset attaches to the avatar when equipped in Awakening.",
                MessageType.None);

            EditorGUILayout.BeginHorizontal();
            DrawHandheldTypeOption(
                RemoteInventoryAssetExportConstants.HandheldTypeHandheld,
                "Handheld",
                "Follows hand position only — no arm rotation applied.",
                _handheldTypeExampleHandheld);
            DrawHandheldTypeOption(
                RemoteInventoryAssetExportConstants.HandheldTypeArmAligned,
                "Arm Aligned",
                "Rotates with the arm (default). Best for sticks, tools, and gripped props.",
                _handheldTypeExampleArmAligned);
            DrawHandheldTypeOption(
                RemoteInventoryAssetExportConstants.HandheldTypeFlying,
                "Flying",
                "Floats above the player and follows them (kite-style).",
                _handheldTypeExampleFlying);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawHandheldTypeOption(
            string value,
            string label,
            string description,
            Texture2D preview)
        {
            var selected = _handheldType == value;
            var style = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(8, 8, 8, 8),
                margin = new RectOffset(2, 2, 2, 2),
            };

            EditorGUILayout.BeginVertical(style, GUILayout.MinWidth(140f));

            var previousColor = GUI.backgroundColor;
            if (selected)
                GUI.backgroundColor = new Color(0.55f, 0.78f, 1f);

            if (GUILayout.Button(label, selected ? EditorStyles.boldLabel : EditorStyles.label))
                _handheldType = value;

            GUI.backgroundColor = previousColor;

            var previewRect = GUILayoutUtility.GetRect(120f, 120f, GUILayout.ExpandWidth(true));
            if (preview != null)
            {
                EditorGUI.DrawPreviewTexture(previewRect, preview, null, ScaleMode.ScaleToFit);
            }
            else
            {
                EditorGUI.HelpBox(previewRect, "Missing preview", MessageType.Warning);
            }

            if (GUILayout.Toggle(selected, "Select", EditorStyles.miniButton))
                _handheldType = value;

            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        private static string DrawLimitedTextField(
            string controlName,
            string value,
            int maxLength,
            bool multiline,
            params GUILayoutOption[] options)
        {
            value ??= string.Empty;

            GUI.SetNextControlName(controlName);
            BlockInsertWhenAtMax(controlName, value, maxLength);

            var edited = multiline
                ? EditorGUILayout.TextArea(value, options)
                : EditorGUILayout.TextField(value, options);

            edited = ClampText(edited, maxLength);
            SyncFocusedTextEditor(controlName, edited, maxLength);
            return edited;
        }

        private static void BlockInsertWhenAtMax(string controlName, string value, int maxLength)
        {
            if (GUI.GetNameOfFocusedControl() != controlName)
                return;

            if (value.Length < maxLength)
                return;

            var currentEvent = Event.current;
            if (currentEvent == null)
                return;

            var textEditor = GetFocusedTextEditor();
            if (textEditor != null && textEditor.hasSelection)
                return; // replacement is allowed; result is clamped after edit

            if (IsInsertEvent(currentEvent))
                currentEvent.Use();
        }

        private static bool IsInsertEvent(Event currentEvent)
        {
            if (currentEvent.type == EventType.ValidateCommand || currentEvent.type == EventType.ExecuteCommand)
                return currentEvent.commandName == "Paste";

            if (currentEvent.type != EventType.KeyDown)
                return false;

            var isOsModifier = (currentEvent.modifiers & (EventModifiers.Control | EventModifiers.Command)) != 0;
            if (isOsModifier)
            {
                // Block paste when at max; other shortcuts (copy/cut/select-all/undo) stay allowed.
                return currentEvent.keyCode == KeyCode.V;
            }

            switch (currentEvent.keyCode)
            {
                case KeyCode.Backspace:
                case KeyCode.Delete:
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                case KeyCode.UpArrow:
                case KeyCode.DownArrow:
                case KeyCode.Home:
                case KeyCode.End:
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                case KeyCode.Escape:
                case KeyCode.Tab:
                    return false;
            }

            // Printable character insert (Unity often reports KeyCode.None with a character).
            if (currentEvent.character != 0 && !char.IsControl(currentEvent.character))
                return true;

            // Return inserts a newline in text areas.
            return currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter;
        }

        private static void SyncFocusedTextEditor(string controlName, string value, int maxLength)
        {
            if (GUI.GetNameOfFocusedControl() != controlName)
                return;

            var textEditor = GetFocusedTextEditor();
            if (textEditor == null)
                return;

            if (textEditor.text == value)
                return;

            textEditor.text = value;
            textEditor.cursorIndex = Mathf.Min(textEditor.cursorIndex, maxLength);
            textEditor.selectIndex = Mathf.Min(textEditor.selectIndex, maxLength);
        }

        private static TextEditor GetFocusedTextEditor()
        {
            return GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
        }

        private static string ClampText(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }

        private void DrawAssetFields()
        {
            EditorGUILayout.LabelField("Assets", EditorStyles.boldLabel);

            _icon = (Texture2D)EditorGUILayout.ObjectField(
                "Icon (PNG 256×256)",
                _icon,
                typeof(Texture2D),
                allowSceneObjects: false);

            var selected = (GameObject)EditorGUILayout.ObjectField(
                "Model Prefab",
                _modelPrefab,
                typeof(GameObject),
                allowSceneObjects: false);

            if (selected != _modelPrefab)
            {
                if (selected != null && !PrefabUtility.IsPartOfPrefabAsset(selected))
                {
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        "Select a prefab asset from the Project window (scene objects are not allowed).",
                        "OK");
                    selected = null;
                }

                _modelPrefab = selected;
            }
        }

        private void DrawValidationOutput()
        {
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

            if (_validation == null)
            {
                EditorGUILayout.HelpBox("Waiting for input…", MessageType.None);
                return;
            }

            DrawValidationLine(_validation.TitleMessage, _validation.HasTitleError);
            DrawValidationLine(_validation.DescriptionMessage, _validation.HasDescriptionError);
            DrawValidationLine(_validation.IconMessage, _validation.HasIconError);
            DrawValidationLine(_validation.ModelMessage, _validation.HasModelError);
            DrawValidationLine(_validation.MaterialMessage, _validation.HasMaterialError);
            DrawValidationLine(_validation.AttachmentPointMessage, _validation.HasAttachmentPointError);

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                _validation.IsValid
                    ? "All checks passed. Ready to export."
                    : "Fix the errors above before exporting.",
                _validation.IsValid ? MessageType.Info : MessageType.Warning);
        }

        private static void DrawValidationLine(string message, bool isError)
        {
            if (string.IsNullOrEmpty(message))
                return;

            EditorGUILayout.HelpBox(message, isError ? MessageType.Error : MessageType.Info);
        }

        private void DrawExportSection()
        {
            if (!string.IsNullOrEmpty(_statusMessage))
                EditorGUILayout.HelpBox(_statusMessage, _statusType);

            EditorGUI.BeginDisabledGroup(_isExporting || _validation == null || !_validation.IsValid);
            if (GUILayout.Button(_isExporting ? "Exporting…" : "Export Asset Package", GUILayout.Height(32f)))
            {
                _ = RunExportAsync();
            }

            EditorGUI.EndDisabledGroup();
        }

        private void Revalidate()
        {
            _validation = RemoteInventoryAssetValidator.Validate(
                _title,
                _description,
                _icon,
                _modelPrefab,
                _handheldType);
            Repaint();
        }

        private async Task RunExportAsync()
        {
            Revalidate();
            if (_validation == null || !_validation.IsValid)
                return;

            var lastParent = EditorPrefs.GetString(
                RemoteInventoryAssetExportConstants.LastExportParentPrefsKey,
                string.Empty);
            var parentDirectory = EditorUtility.OpenFolderPanel(
                "Choose Parent Folder for Export",
                lastParent,
                string.Empty);

            if (string.IsNullOrEmpty(parentDirectory))
                return;

            EditorPrefs.SetString(
                RemoteInventoryAssetExportConstants.LastExportParentPrefsKey,
                parentDirectory);

            _isExporting = true;
            _exportSucceeded = false;
            _statusMessage = "Exporting…";
            _statusType = MessageType.Info;
            Repaint();

            try
            {
                var result = await RemoteInventoryAssetExporter.ExportAsync(
                    parentDirectory,
                    _title,
                    _description,
                    _handheldType,
                    _icon,
                    _modelPrefab);

                if (!result.Success)
                {
                    _statusMessage = result.ErrorMessage;
                    _statusType = MessageType.Error;
                    EditorUtility.DisplayDialog(
                        RemoteInventoryAssetExportConstants.WindowTitle,
                        result.ErrorMessage,
                        "OK");
                    return;
                }

                _lastOutputDirectory = result.OutputDirectory;
                _lastZipPath = result.ZipPath;
                _lastGlbPath = result.GlbPath;
                _exportSucceeded = true;
                _statusMessage = $"Export succeeded.\nZip: {result.ZipPath}";
                _statusType = MessageType.Info;

                if (!string.IsNullOrEmpty(result.OutputDirectory))
                {
                    EditorPrefs.SetString(
                        RemoteInventoryAssetExportConstants.LastExportPackagePrefsKey,
                        result.OutputDirectory);
                }

                EditorUtility.RevealInFinder(result.ZipPath);
            }
            finally
            {
                _isExporting = false;
                Repaint();
            }
        }
    }
}
