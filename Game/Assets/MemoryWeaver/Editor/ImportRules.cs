using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Import settings by folder, so every machine gets the same result.</summary>
    sealed class ImportRules : AssetPostprocessor
    {
        const string Art = "Assets/MemoryWeaver/Art/", LocalArt = "Assets/Local/Art/";
        const string Audio = "Assets/Local/Resources/DemoAudio/";

        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art) && !assetPath.StartsWith(LocalArt)) return;
            var importer = (ModelImporter)assetImporter;
            // The Blender export already applies its axes; a model facing -Y there faces +Z here.
            importer.bakeAxisConversion = false;
            // Only the names are used, to pick the game's own materials.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            importer.importAnimation = false;
            // A skeleton is kept only with a rig. The game poses it in code, so the clips stay out.
            bool isCharacter = System.IO.Path.GetFileName(assetPath) is { } file && (file.StartsWith("CH_") || file.StartsWith("PC_"));
            importer.animationType = isCharacter ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importCameras = importer.importLights = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art)) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (file.EndsWith("_N")) importer.textureType = TextureImporterType.NormalMap;
            if (file.EndsWith("_M")) importer.sRGBTexture = false;
            if (file is not ("T_PC_Fixed" or "T_PC_Skin")) return;
            // Swatches: every texel is one flat colour.
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Audio)) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            bool isLoop = assetPath.Contains("_loop_");
            settings.loadType = isLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = isLoop ? AudioCompressionFormat.Vorbis
                : assetPath.Contains("_foot_") || assetPath.Contains("_hit_") ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.PCM;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
        }
    }
}
