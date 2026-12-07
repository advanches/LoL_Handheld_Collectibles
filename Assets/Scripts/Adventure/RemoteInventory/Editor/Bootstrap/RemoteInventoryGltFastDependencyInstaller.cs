namespace LoL.RemoteInventoryAssets.Editor
{
    using System;
    using System.Linq;
    using System.Reflection;
    using UnityEditor;
    using UnityEditor.PackageManager;
    using UnityEditor.PackageManager.Requests;
    using UnityEngine;

    /// <summary>
    /// Ensures <c>com.unity.cloud.gltfast</c> is present. Required for GLB export; a
    /// <c>.unitypackage</c> install does not pull UPM dependencies automatically.
    /// Also hosts menus that must remain visible before the glTFast-gated editor
    /// assembly compiles.
    /// </summary>
    [InitializeOnLoad]
    public static class RemoteInventoryGltFastDependencyInstaller
    {
        private const string PackageName = "com.unity.cloud.gltfast";
        private const string PackageIdWithVersion = "com.unity.cloud.gltfast@6.19.0";
        private const string SessionKey = "LoL.RemoteInventory.GltFastInstallAttempted";
        private const string ImportAssetMenuPath =
            "LoL/Remote Inventory/Import Asset for Local Test…";
        private const string LocalImportTesterTypeName =
            "LoL.RemoteInventoryAssets.Editor.RemoteInventoryLocalImportTester";
        private const string LocalImportTesterAssemblyName =
            "LoL.Adventure.RemoteInventory.Editor";

        private static ListRequest s_listRequest;
        private static AddRequest s_addRequest;

        static RemoteInventoryGltFastDependencyInstaller()
        {
            EditorApplication.delayCall += BeginCheck;
        }

        [MenuItem("LoL/Remote Inventory/Install glTFast Dependency")]
        private static void InstallFromMenu()
        {
            SessionState.SetBool(SessionKey, false);
            BeginCheck(forcePrompt: true);
        }

        [MenuItem(ImportAssetMenuPath)]
        private static void ImportAssetForLocalTestMenu()
        {
            var testerType = FindLocalImportTesterType();
            if (testerType == null)
            {
                EditorUtility.DisplayDialog(
                    "Remote Inventory Local Import",
                    "Local GLB import requires the Unity glTFast package.\n\n" +
                    "Use LoL → Remote Inventory → Install glTFast Dependency, " +
                    "wait for scripts to recompile, then try again.",
                    "OK");
                return;
            }

            var method = testerType.GetMethod(
                "ImportAssetForLocalTestMenu",
                BindingFlags.Public | BindingFlags.Static);
            if (method == null)
            {
                EditorUtility.DisplayDialog(
                    "Remote Inventory Local Import",
                    "Import helper was found but ImportAssetForLocalTestMenu is missing. " +
                    "Re-export/re-import the Remote Inventory SDK package.",
                    "OK");
                return;
            }

            method.Invoke(null, null);
        }

        private static Type FindLocalImportTesterType()
        {
            var qualifiedName = $"{LocalImportTesterTypeName}, {LocalImportTesterAssemblyName}";
            var type = Type.GetType(qualifiedName, throwOnError: false);
            if (type != null)
                return type;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!string.Equals(
                        assembly.GetName().Name,
                        LocalImportTesterAssemblyName,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                type = assembly.GetType(LocalImportTesterTypeName, throwOnError: false);
                if (type != null)
                    return type;
            }

            return null;
        }

        private static void BeginCheck()
        {
            BeginCheck(forcePrompt: false);
        }

        private static void BeginCheck(bool forcePrompt)
        {
            if (!forcePrompt && SessionState.GetBool(SessionKey, false))
                return;

            if (s_listRequest != null || s_addRequest != null)
                return;

            s_listRequest = Client.List(offlineMode: true, includeIndirectDependencies: true);
            EditorApplication.update += PollList;
        }

        private static void PollList()
        {
            if (s_listRequest == null || !s_listRequest.IsCompleted)
                return;

            EditorApplication.update -= PollList;

            if (s_listRequest.Status == StatusCode.Success
                && s_listRequest.Result != null
                && s_listRequest.Result.Any(package => package.name == PackageName))
            {
                SessionState.SetBool(SessionKey, true);
                s_listRequest = null;
                return;
            }

            s_listRequest = null;
            SessionState.SetBool(SessionKey, true);

            var shouldInstall = EditorUtility.DisplayDialog(
                "Remote Inventory Assets SDK",
                "This SDK requires the Unity glTFast package for GLB export and local import preview.\n\n" +
                $"Missing dependency: {PackageName}\n\n" +
                "Install it from the Unity registry now?\n\n" +
                "After install, LoL → Remote Inventory menus " +
                "(Export Wizard, Import Asset for Local Test, etc.) will appear.",
                "Install glTFast",
                "Not Now");

            if (!shouldInstall)
            {
                Debug.LogWarning(
                    "[RemoteInventoryAssets] glTFast is required. Install via Package Manager: " +
                    $"{PackageName} (or LoL → Remote Inventory → Install glTFast Dependency).");
                return;
            }

            s_addRequest = Client.Add(PackageIdWithVersion);
            EditorApplication.update += PollAdd;
        }

        private static void PollAdd()
        {
            if (s_addRequest == null || !s_addRequest.IsCompleted)
                return;

            EditorApplication.update -= PollAdd;

            if (s_addRequest.Status == StatusCode.Success)
            {
                Debug.Log(
                    $"[RemoteInventoryAssets] Installed {PackageIdWithVersion}. " +
                    "Remote Inventory menus (including Import Asset for Local Test) " +
                    "will appear after the package finishes importing.");
            }
            else
            {
                var error = s_addRequest.Error != null ? s_addRequest.Error.message : "Unknown error";
                Debug.LogError(
                    $"[RemoteInventoryAssets] Failed to install {PackageIdWithVersion}: {error}\n" +
                    "Add it manually in Package Manager (Unity Registry → glTFast).");
                EditorUtility.DisplayDialog(
                    "Remote Inventory Assets SDK",
                    $"Failed to install {PackageName}.\n\n{error}\n\n" +
                    "Add it manually via Window → Package Manager → Unity Registry → glTFast.",
                    "OK");
            }

            s_addRequest = null;
        }
    }
}
