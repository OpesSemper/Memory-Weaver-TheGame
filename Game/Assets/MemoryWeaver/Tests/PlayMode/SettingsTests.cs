using System.Collections;
using System.IO;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace MemoryWeaver.Tests
{
    /// <summary>Checks that gamesetting.ini reaches the picture, and that the menu writes it. Needs no story file.</summary>
    public sealed class SettingsTests
    {
        static UniversalRenderPipelineAsset Pipeline => UniversalRenderPipeline.asset;

        [SetUp]
        public void Clear() => File.Delete(GameSettings.FilePath);

        /// <summary>Closes the game, which puts the project settings back and saves, and only then removes the file.</summary>
        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.SetActiveScene(SceneManager.CreateScene("Empty " + System.Guid.NewGuid()));
            yield return SceneManager.UnloadSceneAsync("Demo");
            Clear();
        }

        static IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            yield return null;
            yield return null;
        }

        static void Press(string row, bool next)
        {
            var buttons = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q(row).Query<Button>().ToList();
            var button = buttons[next ? 1 : 0];
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTest]
        public IEnumerator TheFirstStartWritesTheFileAndKeepsTheLook()
        {
            int shadows = Pipeline.mainLightShadowmapResolution;
            float distance = Pipeline.shadowDistance;
            yield return Open();
            Assert.That(File.ReadAllText(GameSettings.FilePath), Is.EqualTo(new GameSettings().ToIni()));
            Assert.That(Pipeline.mainLightShadowmapResolution, Is.EqualTo(shadows));
            Assert.That(Pipeline.shadowDistance, Is.EqualTo(distance));
            Assert.That(Camera.main.GetUniversalAdditionalCameraData().antialiasing, Is.EqualTo(AntialiasingMode.SubpixelMorphologicalAntiAliasing));
        }

        [UnityTest]
        public IEnumerator TheFileSetsThePictureSoundAndMouse()
        {
            int shadows = Pipeline.mainLightShadowmapResolution, vSync = QualitySettings.vSyncCount;
            File.WriteAllText(GameSettings.FilePath, "VSync=Off\nFrameLimit=120\nRenderScale=50\nShadows=High\nAntiAliasing=Off\nBloom=Off\nMusic=25\nMouseSpeed=150");
            yield return Open();
            Assert.That(QualitySettings.vSyncCount, Is.Zero);
            Assert.That(Application.targetFrameRate, Is.EqualTo(120));
            Assert.That(Pipeline.renderScale, Is.LessThanOrEqualTo(0.5f));
            Assert.That(Pipeline.mainLightShadowmapResolution, Is.EqualTo(shadows * 2));
            Assert.That(Camera.main.GetUniversalAdditionalCameraData().antialiasing, Is.EqualTo(AntialiasingMode.None));
            Assert.That(Object.FindAnyObjectByType<Volume>().profile.TryGet(out Bloom bloom) && !bloom.active, Is.True);
            Assert.That(Object.FindAnyObjectByType<AudioDirector>().Volume(Bus.Music), Is.EqualTo(0.25f));
            Assert.That(Object.FindAnyObjectByType<GameDirector>().Input.Sensitivity, Is.EqualTo(1.5f));

            // Loading the scene again must not double the shadows, and leaving it puts the project back.
            yield return Open();
            Assert.That(Pipeline.mainLightShadowmapResolution, Is.EqualTo(shadows * 2));
            Object.Destroy(Camera.main.gameObject);
            yield return null;
            Assert.That(Pipeline.mainLightShadowmapResolution, Is.EqualTo(shadows));
            Assert.That(Pipeline.renderScale, Is.EqualTo(1));
            Assert.That(QualitySettings.vSyncCount, Is.EqualTo(vSync));
        }

        [UnityTest]
        public IEnumerator AStepInTheMenuShowsAtOnceAndIsKept()
        {
            yield return Open();
            var hud = Object.FindAnyObjectByType<GameDirector>().Hud;
            hud.ShowPause(true, fromTitle: true);
            yield return null;
            int medium = Pipeline.mainLightShadowmapResolution;
            Press("shadows", next: false);
            Press("vsync", next: true);
            Press("render-scale", next: false);
            Assert.That(Pipeline.mainLightShadowmapResolution, Is.EqualTo(medium / 2));
            Assert.That(QualitySettings.vSyncCount, Is.Zero);
            yield return Open();
            var kept = GameSettings.Parse(File.ReadAllText(GameSettings.FilePath));
            Assert.That(kept.Shadows, Is.EqualTo(Detail.Low));
            Assert.That(kept.VSync, Is.False);
            Assert.That(kept.RenderScale, Is.EqualTo(90));
        }
    }
}
