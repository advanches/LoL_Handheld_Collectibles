namespace LoL.RemoteInventoryAssets.Editor
{
    using System;
    using System.IO;
    using System.IO.Compression;
    using System.Text;
    using System.Threading.Tasks;
    using GLTFast.Export;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Builds the remote inventory asset folder (metadata, icon, glb) and zips it.
    /// </summary>
    public static class RemoteInventoryAssetExporter
    {
        [Serializable]
        private sealed class MetadataDto
        {
            public string sdkVersion;
            public string title;
            public string description;
            public string handheld_type;
            public ValidationDto validation;
        }

        [Serializable]
        private sealed class ValidationDto
        {
            public TriangleCountDto triangleCount;
            public float scale;
            public int measuredTriangleCount;
            public float measuredScale;
        }

        [Serializable]
        private sealed class TriangleCountDto
        {
            public int max;
        }

        public sealed class ExportResult
        {
            public bool Success { get; set; }

            public string OutputDirectory { get; set; }

            public string ZipPath { get; set; }

            public string GlbPath { get; set; }

            public string ErrorMessage { get; set; }
        }

        public static async Task<ExportResult> ExportAsync(
            string parentDirectory,
            string title,
            string description,
            string handheldType,
            Texture2D icon,
            GameObject modelPrefab)
        {
            if (string.IsNullOrWhiteSpace(parentDirectory))
            {
                return Fail("Parent output directory is required.");
            }

            if (!Directory.Exists(parentDirectory))
            {
                return Fail($"Parent directory does not exist: {parentDirectory}");
            }

            var folderName = BuildFolderName(title);
            var outputDirectory = Path.Combine(parentDirectory, folderName);
            var zipPath = Path.Combine(parentDirectory, folderName + ".zip");

            try
            {
                if (Directory.Exists(outputDirectory))
                    Directory.Delete(outputDirectory, true);

                if (File.Exists(zipPath))
                    File.Delete(zipPath);

                Directory.CreateDirectory(outputDirectory);

                WriteMetadata(outputDirectory, title, description, handheldType, modelPrefab);
                WriteIcon(outputDirectory, icon);
                WriteSourceAsset(outputDirectory, modelPrefab);

                var glbPath = Path.Combine(outputDirectory, RemoteInventoryAssetExportConstants.GlbFileName);
                var glbOk = await ExportGlbAsync(modelPrefab, title, glbPath);
                if (!glbOk)
                {
                    return Fail("glTFast GLB export failed. Check the Console for details.");
                }

                ZipFile.CreateFromDirectory(
                    outputDirectory,
                    zipPath,
                    System.IO.Compression.CompressionLevel.Optimal,
                    includeBaseDirectory: false);

                return new ExportResult
                {
                    Success = true,
                    OutputDirectory = outputDirectory,
                    ZipPath = zipPath,
                    GlbPath = glbPath,
                };
            }
            catch (Exception ex)
            {
                return Fail($"Export failed: {ex.Message}");
            }
        }

        public static string ToFileUrl(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath))
                return null;

            var fullPath = Path.GetFullPath(absolutePath);
            return new Uri(fullPath).AbsoluteUri;
        }

        private static ExportResult Fail(string message)
        {
            return new ExportResult
            {
                Success = false,
                ErrorMessage = message,
            };
        }

        private static string BuildFolderName(string title)
        {
            var builder = new StringBuilder();
            var lastWasUnderscore = false;

            foreach (var c in title.Trim())
            {
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                    lastWasUnderscore = false;
                }
                else if (c == '_' || c == '-' || char.IsWhiteSpace(c) || c == '.')
                {
                    if (builder.Length == 0 || lastWasUnderscore)
                        continue;

                    builder.Append('_');
                    lastWasUnderscore = true;
                }
            }

            var name = builder.ToString().Trim('_');
            if (string.IsNullOrEmpty(name))
                name = "remote_inventory_asset";

            if (name.Length > 48)
                name = name.Substring(0, 48).TrimEnd('_');

            return name;
        }

        private static void WriteMetadata(
            string outputDirectory,
            string title,
            string description,
            string handheldType,
            GameObject modelPrefab)
        {
            var measuredTriangleCount = RemoteInventoryAssetValidator.CountTriangles(modelPrefab);
            var measuredScale = RemoteInventoryAssetExportConstants.RequiredScale;
            if (RemoteInventoryAssetValidator.TryGetModelImporter(modelPrefab, out var importer, out _))
                measuredScale = importer.globalScale;
            else if (modelPrefab != null)
                measuredScale = modelPrefab.transform.localScale.x;

            var dto = new MetadataDto
            {
                sdkVersion = RemoteInventoryAssetExportConstants.SdkVersion,
                title = title.Trim(),
                description = description.Trim(),
                handheld_type = NormalizeHandheldType(handheldType),
                validation = new ValidationDto
                {
                    triangleCount = new TriangleCountDto
                    {
                        max = RemoteInventoryAssetExportConstants.MaxTriangleCount,
                    },
                    scale = RemoteInventoryAssetExportConstants.RequiredScale,
                    measuredTriangleCount = measuredTriangleCount,
                    measuredScale = measuredScale,
                },
            };

            var json = JsonUtility.ToJson(dto, true);
            var path = Path.Combine(outputDirectory, RemoteInventoryAssetExportConstants.MetadataFileName);
            File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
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

        private static void WriteIcon(string outputDirectory, Texture2D icon)
        {
            var destination = Path.Combine(outputDirectory, RemoteInventoryAssetExportConstants.IconFileName);
            var sourcePath = AssetDatabase.GetAssetPath(icon);

            if (!string.IsNullOrEmpty(sourcePath)
                && sourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                var absoluteSource = ToAbsoluteProjectPath(sourcePath);
                if (File.Exists(absoluteSource))
                {
                    File.Copy(absoluteSource, destination, overwrite: true);
                    return;
                }
            }

            var readable = CreateReadableCopy(icon);
            try
            {
                var bytes = readable.EncodeToPNG();
                File.WriteAllBytes(destination, bytes);
            }
            finally
            {
                if (readable != icon)
                    UnityEngine.Object.DestroyImmediate(readable);
            }
        }

        private static void WriteSourceAsset(string outputDirectory, GameObject modelPrefab)
        {
            if (modelPrefab == null || !PrefabUtility.IsPartOfPrefabAsset(modelPrefab))
            {
                throw new InvalidOperationException(
                    "Cannot copy source model: selected object is not a prefab asset.");
            }

            if (!TryResolveModelSourcePath(modelPrefab, out var sourceAssetPath))
            {
                throw new InvalidOperationException(
                    "Cannot copy source model: no FBX or OBJ mesh source was found on the prefab. " +
                    "Assign meshes imported from an .fbx or .obj file.");
            }

            var absoluteSource = ToAbsoluteProjectPath(sourceAssetPath);
            if (!File.Exists(absoluteSource))
            {
                throw new FileNotFoundException(
                    $"Source model was not found at '{absoluteSource}'.",
                    absoluteSource);
            }

            var extension = Path.GetExtension(sourceAssetPath);
            string destinationName;
            if (extension.Equals(".fbx", StringComparison.OrdinalIgnoreCase))
                destinationName = RemoteInventoryAssetExportConstants.SourceFbxFileName;
            else if (extension.Equals(".obj", StringComparison.OrdinalIgnoreCase))
                destinationName = RemoteInventoryAssetExportConstants.SourceObjFileName;
            else
                destinationName = "source" + extension;

            var destination = Path.Combine(outputDirectory, destinationName);
            File.Copy(absoluteSource, destination, overwrite: true);
        }

        /// <summary>
        /// Resolves the FBX/OBJ asset that backs the selected prefab.
        /// Model prefabs return themselves; regular prefabs resolve via mesh asset paths.
        /// </summary>
        private static bool TryResolveModelSourcePath(GameObject modelPrefab, out string sourceAssetPath)
        {
            sourceAssetPath = null;
            if (modelPrefab == null)
                return false;

            var selectedPath = AssetDatabase.GetAssetPath(modelPrefab);
            if (IsModelSourcePath(selectedPath))
            {
                sourceAssetPath = selectedPath;
                return true;
            }

            // Prefer the first FBX/OBJ mesh path found under MeshFilter / SkinnedMeshRenderer.
            foreach (var meshFilter in modelPrefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (TryGetModelSourcePathFromMesh(meshFilter != null ? meshFilter.sharedMesh : null, out sourceAssetPath))
                    return true;
            }

            foreach (var skinned in modelPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (TryGetModelSourcePathFromMesh(skinned != null ? skinned.sharedMesh : null, out sourceAssetPath))
                    return true;
            }

            return false;
        }

        private static bool TryGetModelSourcePathFromMesh(Mesh mesh, out string sourceAssetPath)
        {
            sourceAssetPath = null;
            if (mesh == null)
                return false;

            var meshPath = AssetDatabase.GetAssetPath(mesh);
            if (!IsModelSourcePath(meshPath))
                return false;

            sourceAssetPath = meshPath;
            return true;
        }

        private static bool IsModelSourcePath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            return assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                || assetPath.EndsWith(".obj", StringComparison.OrdinalIgnoreCase);
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.GetFullPath(Path.Combine(projectRoot ?? string.Empty, assetPath));
        }

        private static Texture2D CreateReadableCopy(Texture2D source)
        {
            if (source.isReadable)
                return source;

            var renderTexture = RenderTexture.GetTemporary(
                source.width,
                source.height,
                0,
                RenderTextureFormat.Default,
                RenderTextureReadWrite.Linear);

            Graphics.Blit(source, renderTexture);
            var previous = RenderTexture.active;
            RenderTexture.active = renderTexture;

            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
            copy.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTexture);
            return copy;
        }

        private static async Task<bool> ExportGlbAsync(GameObject modelPrefab, string sceneName, string destinationPath)
        {
            // Instantiate so transforms resolve like the built-in glTFast export menus.
            // Materials/textures are stripped — clients apply a shared Synty material at load.
            var instance = PrefabUtility.InstantiatePrefab(modelPrefab) as GameObject;
            if (instance == null)
                instance = UnityEngine.Object.Instantiate(modelPrefab);

            try
            {
                instance.hideFlags = HideFlags.HideAndDontSave;
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;

                StripRendererMaterials(instance);

                var settings = new ExportSettings
                {
                    Format = GltfFormat.Binary,
                    // Mesh-only export would otherwise drop UVs/tangents needed by the shared material.
                    PreservedVertexAttributes =
                        VertexAttributeUsage.Position
                        | VertexAttributeUsage.Normal
                        | VertexAttributeUsage.Tangent
                        | VertexAttributeUsage.Color
                        | VertexAttributeUsage.TwoTexCoords,
                };
                var goSettings = new GameObjectExportSettings
                {
                    OnlyActiveInHierarchy = false,
                };
                var export = new GameObjectExport(settings, gameObjectExportSettings: goSettings);
                export.AddScene(new[] { instance }, sceneName);
                return await export.SaveToFileAndDispose(destinationPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void StripRendererMaterials(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                if (renderer == null)
                    continue;

                var slotCount = renderer.sharedMaterials != null && renderer.sharedMaterials.Length > 0
                    ? renderer.sharedMaterials.Length
                    : 1;
                renderer.sharedMaterials = new Material[slotCount];
            }
        }
    }
}
