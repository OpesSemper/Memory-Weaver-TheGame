using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    public sealed class GameSettingsTests
    {
        static string Defaults => new GameSettings().ToIni();

        [Test]
        public void EverySettingReadsBackTheSame()
        {
            var settings = new GameSettings
            {
                Resolution = new Vector2Int(1600, 900), Mode = DisplayMode.Window, VSync = false, FrameLimit = 120, RenderScale = 75,
                Shadows = Detail.High, AntiAliasing = Smoothing.Low, Bloom = false, MouseSpeed = 140,
                [Bus.Music] = 10, [Bus.Sfx] = 20, [Bus.Ambience] = 30, [Bus.Voice] = 40, [Bus.Ui] = 50,
            };
            var read = GameSettings.Parse(settings.ToIni());
            Assert.That(read.ToIni(), Is.EqualTo(settings.ToIni()));
            Assert.That(read.Resolution, Is.EqualTo(new Vector2Int(1600, 900)));
            Assert.That(read[Bus.Voice], Is.EqualTo(40));
            Assert.That(read.VSync || read.Bloom, Is.False);
        }

        [TestCase("")]
        [TestCase("not a settings file")]
        [TestCase("=\n==\n[Graphics\nShadows\n=High")]
        [TestCase("Resolution=0x0\nDisplayMode=7\nVSync=maybe\nFrameLimit=-5\nRenderScale=NaN\nShadows=1\nAntiAliasing=\nBloom=2\nMusic=loud\nMouseSpeed=1e9")]
        [TestCase("Resolution=99999999999x1080")]
        [TestCase("Resolution=1920")]
        [TestCase("; Shadows=High\n# Bloom=Off")]
        public void WrongTextFallsBackToTheDefaults(string text) => Assert.That(GameSettings.Parse(text).ToIni(), Is.EqualTo(Defaults));

        [Test]
        public void OneWrongValueDoesNotLoseTheOthers()
        {
            var read = GameSettings.Parse("\uFEFF[Graphics]\r\nshadows = high \r\nBloom=???\r\nResolution= 1280 X 720\r\nUnknown=1\r\n");
            Assert.That(read.Shadows, Is.EqualTo(Detail.High));
            Assert.That(read.Bloom, Is.True);
            Assert.That(read.Resolution, Is.EqualTo(new Vector2Int(1280, 720)));
        }

        [Test]
        public void NumbersStayInRange()
        {
            var read = GameSettings.Parse("RenderScale=5\nFrameLimit=3\nMusic=900\nSfx=-4\nMouseSpeed=0");
            Assert.That(read.RenderScale, Is.EqualTo(GameSettings.LeastScale));
            Assert.That(read.FrameLimit, Is.EqualTo(GameSettings.LeastFrames));
            Assert.That(read[Bus.Music], Is.EqualTo(100));
            Assert.That(read[Bus.Sfx], Is.Zero);
            Assert.That(read.MouseSpeed, Is.EqualTo(GameSettings.LeastMouse));
        }
    }
}
