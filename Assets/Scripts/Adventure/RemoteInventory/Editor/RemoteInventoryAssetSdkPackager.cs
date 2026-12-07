namespace LoL.RemoteInventoryAssets.Editor
{
    using System.IO;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;

    /// <summary>
    /// Third-party SDK menus (handheld UV mapper, open local test scene).
    /// The unitypackage export menu lives under <c>RemoteInventory/Internal</c>
    /// and is not shipped to developers.
    /// </summary>
    public static class RemoteInventoryAssetSdkPackager
    {
        private const string OpenLocalTestSceneMenuPath =
            "LoL/Remote Inventory/Open Local Test Scene";

        [MenuItem(RemoteInventoryAssetExportConstants.HandheldUvMapperMenuPath)]
        public static void OpenHandheldUvMapper()
        {
            Application.OpenURL(RemoteInventoryAssetExportConstants.HandheldUvMapperUrl);
        }

        [MenuItem(OpenLocalTestSceneMenuPath)]
        public static void OpenLocalTestScene()
        {
            var scenePath = RemoteInventoryAssetExportConstants.LocalTestScenePath;
            if (!File.Exists(ToAbsoluteProjectPath(scenePath)))
            {
                EditorUtility.DisplayDialog(
                    "Remote Inventory SDK",
                    $"Local test scene not found at '{scenePath}'.",
                    "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.GetFullPath(Path.Combine(projectRoot ?? string.Empty, assetPath));
        }
    }
}
