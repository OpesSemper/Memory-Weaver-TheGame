using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>One thing the player can pick. Which fields are set depends on the category.</summary>
    [Serializable]
    public sealed class CharacterOption
    {
        public string id, label, mesh, color, main, trim;
    }

    /// <summary>What the character creator offers. Read from character_options.json.</summary>
    [Serializable]
    public sealed class CharacterOptions
    {
        public const string Body = "body", Face = "face", Hair = "hair", Skin = "skin", Eyes = "eyes",
            HairColor = "hair_color", OutfitColor = "outfit_color", Voice = "voice", Name = "name";

        public static readonly string[] Categories = { Body, Face, Skin, Eyes, Hair, HairColor, OutfitColor, Voice };

        [Serializable]
        public sealed class NameRule
        {
            public int minCharacters = 1, maxCharacters = 12;
            public string @default;
        }

        [Serializable]
        public sealed class Sets
        {
            public CharacterOption[] body, face, hair, skin, eyes, hair_color, outfit_color, voice;
        }

        public int version;
        public NameRule name;
        public Sets options;

        public static CharacterOptions Parse(string json) => JsonUtility.FromJson<CharacterOptions>(json);

        public CharacterOption[] this[string category] => category switch
        {
            Body => options.body,
            Face => options.face,
            Hair => options.hair,
            Skin => options.skin,
            Eyes => options.eyes,
            HairColor => options.hair_color,
            OutfitColor => options.outfit_color,
            Voice => options.voice,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown category"),
        };

        /// <summary>An id that is missing or no longer offered gives the first option.</summary>
        public CharacterOption Find(string category, string id) =>
            this[category].FirstOrDefault(option => option.id == id) ?? this[category][0];

        /// <summary>
        /// Trims the name, drops characters that cannot be seen and cuts it to the allowed length. Length is counted in
        /// written characters, because a Thai consonant with its vowel and tone mark is one of them.
        /// </summary>
        public string CleanName(string raw)
        {
            var clean = new StringBuilder();
            var elements = StringInfo.GetTextElementEnumerator((raw ?? "").Trim());
            int count = 0;
            while (count < name.maxCharacters && elements.MoveNext())
            {
                string element = elements.GetTextElement();
                if (element.All(IsUnseen)) continue;
                clean.Append(element);
                count++;
            }
            string result = clean.ToString().Trim();
            return new StringInfo(result).LengthInTextElements < name.minCharacters ? name.@default : result;
        }

        static bool IsUnseen(char c) => char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
    }

    /// <summary>What the player picked. Stored on this computer as ids, so new colours or meshes apply to old saves.</summary>
    [Serializable]
    public sealed class CharacterChoices
    {
        [Serializable]
        public struct Pick
        {
            public string category, id;
        }

        public int version;
        public string name;
        public List<Pick> picks = new();

        public static string SavePath => Path.Combine(Application.persistentDataPath, "character.json");

        public string this[string category]
        {
            get => picks.Find(pick => pick.category == category).id;
            set
            {
                picks.RemoveAll(pick => pick.category == category);
                picks.Add(new Pick { category = category, id = value });
            }
        }

        public static CharacterChoices Default(CharacterOptions options)
        {
            var choices = new CharacterChoices { version = options.version, name = options.name.@default };
            foreach (string category in CharacterOptions.Categories) choices[category] = options[category][0].id;
            return choices;
        }

        /// <summary>Picks everything at random. The name stays, because the player wrote it.</summary>
        public static CharacterChoices Random(CharacterOptions options, string name)
        {
            var choices = new CharacterChoices { version = options.version, name = name };
            foreach (string category in CharacterOptions.Categories)
                choices[category] = options[category][UnityEngine.Random.Range(0, options[category].Length)].id;
            return choices;
        }

        public CharacterChoices Copy() => new() { version = version, name = name, picks = new List<Pick>(picks) };

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>Returns null when the text is not a saved character.</summary>
        public static CharacterChoices FromJson(string json, CharacterOptions options)
        {
            CharacterChoices read;
            try
            {
                read = JsonUtility.FromJson<CharacterChoices>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (read == null || read.version < 1) return null;
            var choices = new CharacterChoices { version = options.version, name = options.CleanName(read.name) };
            foreach (string category in CharacterOptions.Categories) choices[category] = options.Find(category, read[category]).id;
            return choices;
        }

        /// <summary>Returns null when nothing usable is saved.</summary>
        public static CharacterChoices Load(CharacterOptions options)
        {
            try
            {
                return File.Exists(SavePath) ? FromJson(File.ReadAllText(SavePath), options) : null;
            }
            catch (IOException error)
            {
                Debug.LogWarning("Could not read the saved character: " + error.Message);
                return null;
            }
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(SavePath, ToJson());
            }
            catch (IOException error)
            {
                Debug.LogWarning("Could not save the character: " + error.Message);
            }
        }
    }
}
