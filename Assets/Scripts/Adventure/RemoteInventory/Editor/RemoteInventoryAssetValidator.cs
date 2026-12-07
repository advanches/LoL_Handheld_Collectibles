namespace LoL.RemoteInventoryAssets.Editor
{
    using System;
    using System.Text;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Validates remote inventory asset inputs (title, description, icon, model prefab).
    /// </summary>
    public static class RemoteInventoryAssetValidator
    {
        public sealed class ValidationResult
        {
            public bool IsValid { get; set; }

            public string TitleMessage { get; set; }

            public string DescriptionMessage { get; set; }

            public string IconMessage { get; set; }

            public string ModelMessage { get; set; }

            public string MaterialMessage { get; set; }

            public string AttachmentPointMessage { get; set; }

            public int TriangleCount { get; set; }

            public float Scale { get; set; }

            public bool HasTitleError { get; set; }

            public bool HasDescriptionError { get; set; }

            public bool HasIconError { get; set; }

            public bool HasModelError { get; set; }

            public bool HasMaterialError { get; set; }

            public bool HasAttachmentPointError { get; set; }
        }

        public static ValidationResult Validate(
            string title,
            string description,
            Texture2D icon,
            GameObject modelPrefab,
            string handheldType)
        {
            var result = new ValidationResult
            {
                IsValid = true,
                Scale = RemoteInventoryAssetExportConstants.RequiredScale,
            };

            ValidateTitle(title, result);
            ValidateDescription(description, result);
            ValidateIcon(icon, result);
            ValidateModelPrefab(modelPrefab, result);
            ValidatePrefabMaterials(modelPrefab, result);
            ValidateFlyingAttachmentPoint(modelPrefab, handheldType, result);

            result.IsValid = !result.HasTitleError
                && !result.HasDescriptionError
                && !result.HasIconError
                && !result.HasModelError
                && !result.HasMaterialError
                && !result.HasAttachmentPointError;

            return result;
        }

        public static int CountTriangles(GameObject root)
        {
            if (root == null)
                return 0;

            var total = 0;
            var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var meshFilter in meshFilters)
            {
                if (meshFilter.sharedMesh != null)
                    total += meshFilter.sharedMesh.triangles.Length / 3;
            }

            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var renderer in skinned)
            {
                if (renderer.sharedMesh != null)
                    total += renderer.sharedMesh.triangles.Length / 3;
            }

            return total;
        }

        public static bool TryGetModelImporter(GameObject model, out ModelImporter importer, out string assetPath)
        {
            importer = null;
            assetPath = null;

            if (model == null)
                return false;

            assetPath = AssetDatabase.GetAssetPath(model);
            if (string.IsNullOrEmpty(assetPath))
                return false;

            importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            return importer != null;
        }

        private static void ValidateTitle(string title, ValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                result.HasTitleError = true;
                result.TitleMessage = "Title is required.";
                return;
            }

            if (title.Length > RemoteInventoryAssetExportConstants.TitleMaxLength)
            {
                result.HasTitleError = true;
                result.TitleMessage =
                    $"Title must be ≤{RemoteInventoryAssetExportConstants.TitleMaxLength} characters " +
                    $"(got {title.Length}).";
                return;
            }

            result.TitleMessage =
                $"Title OK ({title.Length}/{RemoteInventoryAssetExportConstants.TitleMaxLength}).";
        }

        private static void ValidateDescription(string description, ValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                result.HasDescriptionError = true;
                result.DescriptionMessage = "Description is required.";
                return;
            }

            if (description.Length > RemoteInventoryAssetExportConstants.DescriptionMaxLength)
            {
                result.HasDescriptionError = true;
                result.DescriptionMessage =
                    $"Description must be ≤{RemoteInventoryAssetExportConstants.DescriptionMaxLength} " +
                    $"characters (got {description.Length}).";
                return;
            }

            result.DescriptionMessage =
                $"Description OK ({description.Length}/" +
                $"{RemoteInventoryAssetExportConstants.DescriptionMaxLength}).";
        }

        private static void ValidateIcon(Texture2D icon, ValidationResult result)
        {
            if (icon == null)
            {
                result.HasIconError = true;
                result.IconMessage = "Icon is required.";
                return;
            }

            var path = AssetDatabase.GetAssetPath(icon);
            if (string.IsNullOrEmpty(path)
                || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                result.HasIconError = true;
                result.IconMessage = "Icon must be a PNG asset.";
                return;
            }

            if (icon.width != RemoteInventoryAssetExportConstants.IconWidth
                || icon.height != RemoteInventoryAssetExportConstants.IconHeight)
            {
                result.HasIconError = true;
                result.IconMessage =
                    $"Icon must be {RemoteInventoryAssetExportConstants.IconWidth}×" +
                    $"{RemoteInventoryAssetExportConstants.IconHeight} " +
                    $"(got {icon.width}×{icon.height}).";
                return;
            }

            result.IconMessage =
                $"Icon OK ({icon.width}×{icon.height} PNG).";
        }

        private static void ValidateModelPrefab(GameObject modelPrefab, ValidationResult result)
        {
            if (modelPrefab == null)
            {
                result.HasModelError = true;
                result.ModelMessage = "Model prefab is required.";
                return;
            }

            if (!PrefabUtility.IsPartOfPrefabAsset(modelPrefab))
            {
                result.HasModelError = true;
                result.ModelMessage = "Selected object must be a prefab asset in the Project.";
                return;
            }

            var assetPath = AssetDatabase.GetAssetPath(modelPrefab);
            if (string.IsNullOrEmpty(assetPath))
            {
                result.HasModelError = true;
                result.ModelMessage = "Could not resolve the prefab asset path.";
                return;
            }

            var hasModelImporter = TryGetModelImporter(modelPrefab, out var importer, out _);
            if (hasModelImporter)
            {
                result.Scale = importer.globalScale;
            }
            else
            {
                var localScale = modelPrefab.transform.localScale;
                result.Scale = localScale.x;
                if (!Mathf.Approximately(localScale.x, localScale.y)
                    || !Mathf.Approximately(localScale.x, localScale.z))
                {
                    result.HasModelError = true;
                    result.ModelMessage =
                        $"Prefab root scale must be uniform " +
                        $"({localScale.x}, {localScale.y}, {localScale.z}).";
                    return;
                }
            }

            result.TriangleCount = CountTriangles(modelPrefab);

            var scaleOk = Mathf.Approximately(result.Scale, RemoteInventoryAssetExportConstants.RequiredScale);
            var trianglesOk = result.TriangleCount <= RemoteInventoryAssetExportConstants.MaxTriangleCount;

            result.HasModelError = !scaleOk || !trianglesOk;

            var scaleSource = hasModelImporter
                ? "ModelImporter globalScale"
                : "prefab root localScale";

            var messages = new StringBuilder();
            messages.AppendLine(
                $"Triangles — required: ≤{RemoteInventoryAssetExportConstants.MaxTriangleCount}, " +
                $"prefab: {result.TriangleCount} " +
                $"({(trianglesOk ? "OK" : "FAIL")})");
            messages.Append(
                $"Scale — required: {RemoteInventoryAssetExportConstants.RequiredScale}, " +
                $"{scaleSource}: {result.Scale} " +
                $"({(scaleOk ? "OK" : "FAIL")})");

            result.ModelMessage = messages.ToString();
        }

        private static void ValidatePrefabMaterials(GameObject modelPrefab, ValidationResult result)
        {
            if (modelPrefab == null)
                return;

            if (!TryLoadExpectedMaterial(out var expectedMaterial))
            {
                result.HasMaterialError = true;
                result.MaterialMessage =
                    "Expected material was not found. Looked for:\n" +
                    RemoteInventoryAssetExportConstants.AwakeningSharedMaterialPath + "\n" +
                    RemoteInventoryAssetExportConstants.DefaultExportMaterialPath;
                return;
            }

            var expectedMaterialName = RemoteInventoryAssetExportConstants.ExpectedSharedMaterialName;
            var expectedShaderName = RemoteInventoryAssetExportConstants.ExpectedSharedShaderName;
            var expectedAlbedoName = RemoteInventoryAssetExportConstants.ExpectedSharedAlbedoTextureName;
            var expectedShader = expectedMaterial.shader;

            // Prefer names from the loaded SDK/shared material when present.
            // Texture name stays on the SDK atlas constant so Awakening runtime material
            // differences do not change wizard validation.
            if (!string.IsNullOrEmpty(expectedMaterial.name))
                expectedMaterialName = expectedMaterial.name;
            if (expectedShader != null && !string.IsNullOrEmpty(expectedShader.name))
                expectedShaderName = expectedShader.name;

            var renderers = modelPrefab.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                result.HasMaterialError = true;
                result.MaterialMessage = "Prefab has no renderers to validate materials on.";
                return;
            }

            var failures = new StringBuilder();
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
                    if (material == null)
                    {
                        failures.AppendLine($"• {renderer.name}[{i}]: material slot is null.");
                        continue;
                    }

                    var albedo = GetAlbedoTexture(material);
                    var nameOk = MaterialNamesMatch(material.name, expectedMaterialName);
                    var shaderOk = ShaderNamesMatch(material.shader, expectedShaderName);
                    var albedoOk = TextureNamesMatch(albedo, expectedAlbedoName);

                    if (nameOk && shaderOk && albedoOk)
                        continue;

                    failures.AppendLine($"• {renderer.name}[{i}] ({material.name}):");
                    failures.AppendLine(
                        $"    material name: {(nameOk ? "OK" : "FAIL")} " +
                        $"(got '{NormalizeAssetName(material.name)}', expected '{expectedMaterialName}')");
                    failures.AppendLine(
                        $"    shader name: {(shaderOk ? "OK" : "FAIL")} " +
                        $"(got '{DescribeShader(material.shader)}', expected '{expectedShaderName}')");
                    failures.AppendLine(
                        $"    texture name: {(albedoOk ? "OK" : "FAIL")} " +
                        $"(got '{DescribeTextureName(albedo)}', expected '{expectedAlbedoName}')");
                }
            }

            if (checkedSlots == 0)
            {
                result.HasMaterialError = true;
                result.MaterialMessage = "No material slots found on prefab renderers.";
                return;
            }

            if (failures.Length == 0)
            {
                result.HasMaterialError = false;
                result.MaterialMessage =
                    $"Material OK — {checkedSlots} slot(s) use '{expectedMaterialName}' " +
                    $"(shader '{expectedShaderName}', texture '{expectedAlbedoName}'). " +
                    "Not embedded in the GLB; Awakening applies the shared material at load.";
                return;
            }

            result.HasMaterialError = true;
            result.MaterialMessage =
                $"Prefab materials must match '{expectedMaterialName}' " +
                $"(material name, shader '{expectedShaderName}', texture '{expectedAlbedoName}').\n" +
                failures.ToString().TrimEnd();
        }

        private static void ValidateFlyingAttachmentPoint(
            GameObject modelPrefab,
            string handheldType,
            ValidationResult result)
        {
            if (!string.Equals(
                    handheldType,
                    RemoteInventoryAssetExportConstants.HandheldTypeFlying,
                    StringComparison.OrdinalIgnoreCase))
            {
                result.HasAttachmentPointError = false;
                result.AttachmentPointMessage = null;
                return;
            }

            if (modelPrefab == null)
            {
                result.HasAttachmentPointError = true;
                result.AttachmentPointMessage =
                    $"Flying handhelds require a child named " +
                    $"'{RemoteInventoryAssetExportConstants.AttachmentPointChildName}'.";
                return;
            }

            var attachmentPoint = FindChildByName(
                modelPrefab.transform,
                RemoteInventoryAssetExportConstants.AttachmentPointChildName);
            if (attachmentPoint == null)
            {
                result.HasAttachmentPointError = true;
                result.AttachmentPointMessage =
                    $"Flying handhelds require a child named " +
                    $"'{RemoteInventoryAssetExportConstants.AttachmentPointChildName}' " +
                    "under the prefab (used as the kite rope attach point).";
                return;
            }

            result.HasAttachmentPointError = false;
            result.AttachmentPointMessage =
                $"Attachment Point OK ('{RemoteInventoryAssetExportConstants.AttachmentPointChildName}').";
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

        private static bool TryLoadExpectedMaterial(out Material material)
        {
            // Prefer the SDK material so third-party packages validate against bundled assets.
            material = AssetDatabase.LoadAssetAtPath<Material>(
                RemoteInventoryAssetExportConstants.DefaultExportMaterialPath);
            if (material != null)
                return true;

            material = AssetDatabase.LoadAssetAtPath<Material>(
                RemoteInventoryAssetExportConstants.AwakeningSharedMaterialPath);
            return material != null;
        }

        private static Texture GetAlbedoTexture(Material material)
        {
            if (material == null)
                return null;

            if (material.HasProperty("_Albedo"))
            {
                var albedo = material.GetTexture("_Albedo");
                if (albedo != null)
                    return albedo;
            }

            if (material.HasProperty("_BaseMap"))
            {
                var baseMap = material.GetTexture("_BaseMap");
                if (baseMap != null)
                    return baseMap;
            }

            if (material.HasProperty("_MainTex"))
                return material.GetTexture("_MainTex");

            return null;
        }

        private static bool MaterialNamesMatch(string actual, string expected)
        {
            if (string.IsNullOrEmpty(actual) || string.IsNullOrEmpty(expected))
                return false;

            return string.Equals(
                NormalizeAssetName(actual),
                expected,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool ShaderNamesMatch(Shader actual, string expectedShaderName)
        {
            if (actual == null || string.IsNullOrEmpty(expectedShaderName))
                return false;

            return string.Equals(actual.name, expectedShaderName, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TextureNamesMatch(Texture actual, string expectedTextureName)
        {
            if (string.IsNullOrEmpty(expectedTextureName))
                return actual == null;

            if (actual == null || string.IsNullOrEmpty(actual.name))
                return false;

            return string.Equals(
                NormalizeAssetName(actual.name),
                expectedTextureName,
                StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeAssetName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return string.Empty;

            // Unity often appends " (Instance)" to runtime copies.
            return name.Replace(" (Instance)", string.Empty).Trim();
        }

        private static string DescribeShader(Shader shader)
        {
            return shader != null ? shader.name : "null";
        }

        private static string DescribeTextureName(Texture texture)
        {
            return texture != null ? NormalizeAssetName(texture.name) : "null";
        }
    }
}
