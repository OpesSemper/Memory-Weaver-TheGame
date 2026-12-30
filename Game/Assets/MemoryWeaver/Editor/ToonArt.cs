using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Makes and updates the toon materials of one folder.</summary>
    sealed class ToonArt
    {
        readonly string _folder;
        readonly Dictionary<string, Material> _materials = new();

        public ToonArt(string folder)
        {
            _folder = folder;
            EnsureFolder(folder);
        }

        /// <param name="shade">For characters: a softer tint of the shadow side, with light that keeps faces readable everywhere.</param>
        public Material Toon(string name, Color color, float outline = 2f, Texture2D map = null, Color? emission = null, Color? shade = null)
        {
            if (_materials.TryGetValue(name, out var material)) return material;
            string path = $"{_folder}/M_{name}.mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("MemoryWeaver/Toon"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_OutlineWidth", outline);
            material.SetTexture("_BaseMap", map);
            if (emission.HasValue) material.SetColor("_EmissionColor", emission.Value);
            if (shade is { } tint)
            {
                material.SetColor("_ShadeColor", tint);
                material.SetColor("_DeepShadeColor", tint * new Color(0.88f, 0.86f, 0.92f));
                material.SetFloat("_Ambient", 2.9f);
                material.SetFloat("_LightLimit", 1.05f);
                material.SetFloat("_RimStrength", 0.12f);
                // Contact shade is made for walls and ground; on a painted face it looks like dirt.
                material.SetFloat("_Contact", 0);
            }
            // Without a line, its pass would still be drawn.
            material.SetShaderPassEnabled("SRPDefaultUnlit", outline > 0);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return _materials[name] = material;
        }

        /// <summary>Creates the folder and its parents if they are missing.</summary>
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            EnsureFolder(path[..cut]);
            AssetDatabase.CreateFolder(path[..cut], path[(cut + 1)..]);
        }
    }
}
