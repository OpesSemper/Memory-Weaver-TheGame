using System.IO;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    public sealed class CharacterOptionsTests
    {
        CharacterOptions _options;

        [SetUp]
        public void SetUp() =>
            _options = CharacterOptions.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "MemoryWeaver/Data/character_options.json")));

        [Test]
        public void EveryCategoryHasOptionsWithDifferentIds()
        {
            foreach (string category in CharacterOptions.Categories)
            {
                Assert.That(_options[category], Is.Not.Empty, category);
                Assert.That(System.Array.ConvertAll(_options[category], option => option.id), Is.Unique, category);
            }
        }

        [TestCase("  Nim  ", "Nim")]
        [TestCase("a\nb\tc", "abc")]
        [TestCase("a\u200Bb\u202Ec", "abc")]
        [TestCase("ABCDEFGHIJKLMNOP", "ABCDEFGHIJKL")]
        [TestCase("กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่", "กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่กี่")]
        public void NameIsCleaned(string raw, string expected) => Assert.That(_options.CleanName(raw), Is.EqualTo(expected));

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\u200B\u200B")]
        public void EmptyNameBecomesTheDefault(string raw) => Assert.That(_options.CleanName(raw), Is.EqualTo(_options.name.@default));

        [Test]
        public void SavedCharacterReadsBackTheSame()
        {
            var picked = CharacterChoices.Random(_options, "Nim");
            var read = CharacterChoices.FromJson(picked.ToJson(), _options);
            Assert.That(read.name, Is.EqualTo("Nim"));
            foreach (string category in CharacterOptions.Categories) Assert.That(read[category], Is.EqualTo(picked[category]), category);
        }

        [Test]
        public void UnknownOrMissingPickBecomesTheFirstOption()
        {
            var read = CharacterChoices.FromJson("{\"version\":1,\"name\":\"Nim\",\"picks\":[{\"category\":\"hair\",\"id\":\"gone\"}]}", _options);
            foreach (string category in CharacterOptions.Categories) Assert.That(read[category], Is.EqualTo(_options[category][0].id), category);
        }

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{}")]
        public void DamagedSaveIsIgnored(string json) => Assert.That(CharacterChoices.FromJson(json, _options), Is.Null);

        [Test]
        public void TypedTagsAreShownAsText() => Assert.That(Hud.Plain("<b>x</b>"), Does.Not.Contain("<b>").And.Not.Contain("</b>"));
    }
}
