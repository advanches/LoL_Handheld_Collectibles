namespace LoL.RemoteInventoryAssets.Editor
{
    /// <summary>
    /// Shared constants for remote inventory asset export and harness testing.
    /// </summary>
    public static class RemoteInventoryAssetExportConstants
    {
        public const string PackageAssetPath = "Assets/Scripts/Adventure/RemoteInventory/Editor";
        public const string SdkContentAssetPath = "Assets/Scripts/Adventure/RemoteInventory/SdkContent";
        public const string DefaultExportMaterialPath =
            "Assets/Scripts/Adventure/RemoteInventory/SdkContent/Materials/Handheld.mat";
        public const string AwakeningSharedMaterialPath =
            "Assets/Art/Test/AvatarTests/AvatarParts/Misc/Handhelds/Materials/Handheld.mat";
        public const string ExpectedSharedMaterialName = "Handheld";
        public const string ExpectedSharedShaderName = "LoL/CharacterRimShader";
        public const string ExpectedSharedAlbedoTextureName = "Handheld_ColorAtlas_01";
        public const string ProxyDefaultMaterialPath =
            "Assets/Scripts/Adventure/RemoteInventory/SdkContent/Materials/ProxyDefault.mat";
        public const string AvatarHandheldsProxyModelPath =
            "Assets/Scripts/Adventure/RemoteInventory/SdkContent/Model/AvatarHandheldsProxy.fbx";
        public const string LocalTestScenePath =
            "Assets/Scripts/Adventure/RemoteInventory/SdkContent/Scene/RemoteInventoryLocalTest.unity";
        public const string LocalTestSceneName = "RemoteInventoryLocalTest";
        public const string SdkVersion = "1.0.0";
        public const string WindowTitle = "Remote Inventory Asset";
        public const string MenuPath = "LoL/Remote Inventory/Asset Wizard";
        public const string HandheldUvMapperMenuPath = "LoL/Remote Inventory/Open Handheld UV Mapper";
        public const string DevelopersUploadUrl = "https://developers.legendsoflearning.com/remote-assets";
        public const string HandheldUvMapperUrl =
            "https://game-cdn.legendsoflearning.com/awakening/handheld_uv_tool/index.html";
        public const string DiscordUvAtlasTutorialUrl =
            "https://discord.com/channels/778331164653912145/1532027539516690673/1536806466374213674";
        public const string ProductionAwakeningClientUrl = "https://awakening.legendsoflearning.com";
        public const string LocalHttpsServerScriptPath =
            "Assets/Scripts/Adventure/RemoteInventory/SdkContent/Tools/local_glb_https_server.py";
        public const string LocalHttpsServerBind = "127.0.0.1";
        public const int LocalHttpsServerPort = 8765;

        public const int TitleMaxLength = 60;
        public const int DescriptionMaxLength = 200;

        public const int IconWidth = 256;
        public const int IconHeight = 256;

        public const int MaxTriangleCount = 1000;
        public const float RequiredScale = 1f;

        public const string MetadataFileName = "metadata.json";
        public const string IconFileName = "icon.png";
        public const string GlbFileName = "model.glb";
        public const string SourceFbxFileName = "source.fbx";
        public const string SourceObjFileName = "source.obj";

        public const string HandheldTypeHandheld = "handheld";
        public const string HandheldTypeArmAligned = "arm_aligned";
        public const string HandheldTypeFlying = "flying";
        public const string DefaultHandheldType = HandheldTypeArmAligned;
        public const string AttachmentPointChildName = "Attachment Point";

        public const string HandheldTypeExamplesFolder =
            "Assets/Scripts/Adventure/RemoteInventory/SdkContent/HandheldTypeExamples";

        public const string HandheldTypeHandheldExamplePath =
            HandheldTypeExamplesFolder + "/handheld.png";

        public const string HandheldTypeArmAlignedExamplePath =
            HandheldTypeExamplesFolder + "/arm_aligned.png";

        public const string HandheldTypeFlyingExamplePath =
            HandheldTypeExamplesFolder + "/flying.png";

        public const string HarnessSceneName = "RemoteInventoryHarness";

        public const string AvatarProxyRootName = "AvatarHandheldsProxy";
        public const string BalloonProxyChildName = "BalloonProxy";
        public const string HandheldProxyChildName = "HandheldProxy";
        public const string LocalImportRootName = "RemoteInventoryLocalImport";

        public const string ImportAssetForLocalTestMenuPath =
            "LoL/Remote Inventory/Import Asset for Local Test…";

        /// <summary>
        /// EditorPrefs key written by the export wizard and read by the Awakening
        /// <c>RemoteInventoryHarnessController</c> to load a local GLB via <c>remote_asset_url</c>.
        /// </summary>
        public const string PendingTestGlbUrlPrefsKey = "LoL.RemoteInventory.PendingTestGlbUrl";

        public const string LastExportParentPrefsKey = "LoL.RemoteInventory.LastExportParent";
        public const string LastLocalImportGlbPrefsKey = "LoL.RemoteInventory.LastLocalImportGlb";
        public const string LastExportPackagePrefsKey = "LoL.RemoteInventory.LastExportPackage";
    }
}
