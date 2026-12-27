using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Shows the player's character from swappable parts. Every mesh option is already in the scene on one
    /// skeleton; this turns the picked ones on and colours their material slots.
    /// </summary>
    public sealed class PartnerLook : MonoBehaviour
    {
        /// <summary>The objects of one mesh option, such as PC_Hair_02.</summary>
        [Serializable]
        public struct Part
        {
            public string category, mesh;
            public GameObject[] objects;
        }

        public enum Slot { Skin, Hair, Eye, ClothMain, ClothTrim, Fixed }

        /// <summary>The renderers that take one colour.</summary>
        [Serializable]
        public struct Tint
        {
            public Slot slot;
            public Renderer[] renderers;
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] Part[] parts = Array.Empty<Part>();
        [SerializeField] Tint[] tints = Array.Empty<Tint>();

        MaterialPropertyBlock _block;

        public void Bind(List<Part> allParts, List<Tint> allTints)
        {
            parts = allParts.ToArray();
            tints = allTints.ToArray();
        }

        /// <summary>Categories in hollow are not decided yet: their parts stay away and their colours stay dark.</summary>
        public void Apply(CharacterChoices choices, CharacterOptions options, ICollection<string> hollow)
        {
            foreach (var part in parts)
            {
                bool picked = options.Find(part.category, choices[part.category]).mesh == part.mesh
                    && (part.category == CharacterOptions.Body || !hollow.Contains(part.category));
                foreach (var item in part.objects) item.SetActive(picked);
            }
            var outfit = options.Find(CharacterOptions.OutfitColor, choices[CharacterOptions.OutfitColor]);
            foreach (var tint in tints)
            {
                if (tint.slot == Slot.Fixed)
                {
                    // Trousers and boots keep their own colour once the outfit is known.
                    foreach (var item in tint.renderers)
                        SetColor(item, hollow.Contains(CharacterOptions.OutfitColor) ? Palette.Night : item.sharedMaterial.GetColor(BaseColorId));
                    continue;
                }
                var (category, html) = tint.slot switch
                {
                    Slot.Skin => (CharacterOptions.Skin, options.Find(CharacterOptions.Skin, choices[CharacterOptions.Skin]).color),
                    Slot.Hair => (CharacterOptions.HairColor, options.Find(CharacterOptions.HairColor, choices[CharacterOptions.HairColor]).color),
                    Slot.Eye => (CharacterOptions.Eyes, options.Find(CharacterOptions.Eyes, choices[CharacterOptions.Eyes]).color),
                    Slot.ClothMain => (CharacterOptions.OutfitColor, outfit.main),
                    _ => (CharacterOptions.OutfitColor, outfit.trim),
                };
                if (!ColorUtility.TryParseHtmlString(html, out var color)) continue;
                foreach (var item in tint.renderers) SetColor(item, hollow.Contains(category) ? Palette.Night : color);
            }
        }

        void SetColor(Renderer item, Color color)
        {
            _block ??= new MaterialPropertyBlock();
            // Keeps what the figure already set, such as how far it has vanished.
            item.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            item.SetPropertyBlock(_block);
        }
    }
}
