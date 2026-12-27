using System.Collections;
using System.IO;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MemoryWeaver.Tests
{
    /// <summary>Plays the whole demo at high speed. Needs the local story file, which is not in the repository.</summary>
    public sealed class DemoPlaythroughTests
    {
        const float Speed = 6;

        DemoPilot _pilot;
        GameDirector _director;

        [UnitySetUp]
        public IEnumerator Load()
        {
            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "Local/story.json"))) Assert.Ignore("The local story file is missing.");
            yield return SceneManager.LoadSceneAsync("Demo");
            _director = Object.FindAnyObjectByType<GameDirector>();
            _pilot = new GameObject("Pilot").AddComponent<DemoPilot>();
            yield return null;
        }

        [TearDown]
        public void Reset() => Time.timeScale = 1;

        [UnityTest, Timeout(90000)]
        public IEnumerator CallingForHelpReachesItsEnding() => PlayTo(0, "end_called");

        [UnityTest, Timeout(90000)]
        public IEnumerator BurningTheMemoryReachesItsEnding() => PlayTo(1, "end_lost");

        [UnityTest, Timeout(90000)]
        public IEnumerator EnduringReachesItsEnding() => PlayTo(2, "end_lost");

        [UnityTest, Timeout(60000)]
        public IEnumerator LosingIsBeingForgottenAndCanBeRetried()
        {
            _pilot.Fights = false;
            _director.Hud.RequestStart(StartMode.Fight);
            Time.timeScale = Speed;
            yield return WaitUntil(() => _pilot.TimesForgotten > 0, 40);
            _pilot.Fights = true;
            yield return WaitUntil(() => _director.Encounter.ArmourShare <= 0, 40);
            Assert.That(_director.Encounter.PlayerForgotten, Is.False);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator KeyboardAndMouseWork()
        {
            if (Application.isBatchMode) Assert.Ignore("Menu clicks need a focused window. Run the pilot build with -inputcheck.");
            Object.Destroy(_pilot.gameObject);
            var check = new GameObject("Input Check").AddComponent<DemoInputCheck>();
            yield return WaitUntil(() => check.IsDone, 110);
            Assert.That(check.Failures, Is.Empty);
        }

        [UnityTest]
        public IEnumerator PausingDuringSlowMotionReturnsToNormalSpeed()
        {
            _director.Feedback.Slow(0.3f, 5);
            Assert.That(Time.timeScale, Is.EqualTo(0.3f).Within(0.001f));
            _director.Feedback.Slow(0.3f, 5);
            Assert.That(Time.timeScale, Is.EqualTo(0.3f).Within(0.001f), "A second slowdown must not multiply the first.");
            _director.Feedback.EndSlow();
            Assert.That(Time.timeScale, Is.EqualTo(1));
            _director.Feedback.Slow(0.3f, 0.1f);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(Time.timeScale, Is.EqualTo(1));
        }

        [Test]
        public void EffectsRunBeforeTheirFirstBurst()
        {
            // Unity does not draw the first burst of a stopped system.
            foreach (var system in Object.FindAnyObjectByType<Effects>().GetComponentsInChildren<ParticleSystem>())
                Assert.That(system.isPlaying, system.name);
        }

        [UnityTest]
        public IEnumerator FloorsKnowWhatTheyAreMadeOf()
        {
            var stage = Object.FindAnyObjectByType<Stage>();
            yield return new WaitForFixedUpdate();
            Assert.That(Ground.Under(stage.fightPlayer.position), Is.EqualTo(Surface.Wood));
            Assert.That(Ground.Under(new Vector3(0, -0.2f, 10.1f)), Is.EqualTo(Surface.Wood), "ramp");
            Assert.That(Ground.Under(new Vector3(0, -0.35f, 15)), Is.EqualTo(Surface.Stone), "path");
            Assert.That(Ground.Under(new Vector3(4, -0.36f, 15)), Is.EqualTo(Surface.Dirt), "grass");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PickedCharacterIsShownAndKept()
        {
            string saved = File.Exists(CharacterChoices.SavePath) ? File.ReadAllText(CharacterChoices.SavePath) : null;
            try
            {
                _director.Hud.RequestStart(StartMode.NewCharacter);
                Time.timeScale = Speed;
                yield return WaitUntil(() => _director.Runner != null, 40);
                var options = _director.Creation.Panel.Options;
                var player = Object.FindAnyObjectByType<PlayerController>().transform;
                foreach (string category in new[] { CharacterOptions.Body, CharacterOptions.Face, CharacterOptions.Hair })
                    foreach (var option in options[category])
                    {
                        bool isPicked = option == options[category][^1];
                        foreach (var part in player.GetComponentsInChildren<Renderer>(true))
                            if (part.name.StartsWith(option.mesh)) Assert.That(part.gameObject.activeSelf, Is.EqualTo(isPicked), part.name);
                    }
                yield return SceneManager.LoadSceneAsync("Demo");
                yield return null;
                var kept = Object.FindAnyObjectByType<GameDirector>().Creation;
                Assert.That(kept.HasSaved);
                foreach (string category in CharacterOptions.Categories) Assert.That(kept.Choices[category], Is.EqualTo(options[category][^1].id));
            }
            finally
            {
                // The person testing keeps their own character.
                if (saved != null) File.WriteAllText(CharacterChoices.SavePath, saved);
                else File.Delete(CharacterChoices.SavePath);
            }
        }

        IEnumerator PlayTo(int choice, string ending)
        {
            _pilot.LastChoice = choice;
            // One route starts from the very beginning.
            _director.Hud.RequestStart(choice == 0 ? StartMode.Story : StartMode.Fight);
            Time.timeScale = Speed;
            yield return WaitUntil(() => _director.EndingShown != null, 80);
            Assert.That(_director.EndingShown, Is.EqualTo(ending));
            Assert.That(_pilot.LineHits, Is.GreaterThan(0), "The armour should be cut along the white line.");
            Assert.That(_pilot.TimesParried, Is.GreaterThan(0), "A parry should turn a blow aside.");
            Assert.That(Time.timeScale, Is.EqualTo(Speed).Within(0.01f), "Slow motion should always end.");
            Debug.Log($"Playthrough {ending}: {_pilot.Hits} hits, {_pilot.LineHits} on the line, evaded {_pilot.TimesEvaded}, parried {_pilot.TimesParried}, hit {_pilot.TimesHit} times, forgotten {_pilot.TimesForgotten} times.");
        }

        static IEnumerator WaitUntil(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "The demo got stuck.");
                yield return null;
            }
        }
    }
}
