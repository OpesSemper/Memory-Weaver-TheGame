using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Import settings by folder, so every machine gets the same result.</summary>
    sealed class ImportRules : AssetPostprocessor
    {
        const string Art = "Assets/MemoryWeaver/Art/";
        const string Audio = "Assets/Local/Resources/DemoAudio/";

        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art)) return;
            var importer = (ModelImporter)assetImporter;
            // The Blender export already applies its axes; a model facing -Y there faces +Z here.
            importer.bakeAxisConversion = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art) || !assetPath.EndsWith("T_Palette.png")) return;
            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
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
