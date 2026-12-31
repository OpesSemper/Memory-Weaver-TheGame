using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Import settings by folder, so every machine gets the same result.</summary>
    sealed class ImportRules : AssetPostprocessor
    {
        const string Art = "Assets/MemoryWeaver/Art/", LocalArt = "Assets/Local/Art/";
        const string Audio = "Assets/Local/Resources/DemoAudio/";

        public override uint GetVersion() => 6;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art) && !assetPath.StartsWith(LocalArt)) return;
            var importer = (ModelImporter)assetImporter;
            // The Blender export already applies its axes; a model facing -Y there faces +Z here.
            importer.bakeAxisConversion = false;
            // Only the names are used, to pick the game's own materials.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            // A skeleton is kept only with a rig. The game poses it in code, so the clips stay out.
            string file = System.IO.Path.GetFileName(assetPath);
            bool isCreature = file.StartsWith("CR_"), isCharacter = file.StartsWith("CH_") || file.StartsWith("PC_");
            // Creatures are the exception: they move by their clips. Rounded curves would let the paws slide.
            importer.importAnimation = isCreature;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.animationType = isCharacter || isCreature ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importCameras = importer.importLights = false;
        }

        /// <summary>Names the clips of a creature without the name of its skeleton, and lets its gaits run in a circle.</summary>
        void OnPreprocessAnimation()
        {
            var importer = (ModelImporter)assetImporter;
            if (!importer.importAnimation || !System.IO.Path.GetFileName(assetPath).StartsWith("CR_")) return;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clip.takeName[(clip.takeName.LastIndexOf('|') + 1)..];
                clip.loopTime = clip.name is "Idle" or "Walk" or "Run";
            }
            importer.clipAnimations = clips;
        }

        /// <summary>Stores in the fourth UV set how far each vertex is from the root of its hair (x) or coat tail (y), for <see cref="Game.Sway"/>.</summary>
        void OnPostprocessModel(GameObject root)
        {
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool isThread = skin.name.EndsWith("_Threads"), isHair = isThread || (skin.name.Contains("Hair") && !skin.name.Contains("_Face_"));
                bool isCoat = skin.name.Contains("_Outfit_") && skin.name.Contains("_Cloth");
                if (!isHair && !isCoat) continue;
                var mesh = skin.sharedMesh;
                var toRoot = root.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var bones = System.Array.ConvertAll(mesh.bindposes, bind => (Vector3)(toRoot * bind.inverse).GetColumn(3));
                var weights = mesh.boneWeights;
                var vertices = mesh.vertices;
                var along = new Vector2[vertices.Length];
                for (int i = 0; i < along.Length; i++)
                {
                    Vector3 at = toRoot.MultiplyPoint3x4(vertices[i]);
                    int bone = weights[i].boneIndex0;
                    if (isThread) along[i].x = Mathf.InverseLerp(0.10f, 0.40f, Vector3.Distance(at, bones[bone]));
                    // The middle of the skull is a hand above the joint of the head.
                    else if (isHair) along[i].x = Mathf.InverseLerp(0.10f, 0.25f, Vector3.Distance(at, bones[bone] + Vector3.up * 0.10f));
                    else if (IsBelowTheBelt(skin.bones[bone].name)) along[i].y = Mathf.InverseLerp(0.92f, 0.60f, at.y);
                }
                mesh.SetUVs(3, along);
            }
        }

        /// <summary>The hands hang beside the coat, so the height alone does not tell them apart.</summary>
        static bool IsBelowTheBelt(string bone) =>
            System.Array.Exists(new[] { "Hips", "Spine", "Thigh", "Abdominal", "Glute", "Quad", "Hamstring" }, name => bone.StartsWith(name));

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
