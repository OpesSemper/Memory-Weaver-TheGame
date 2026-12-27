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
            _director.Hud.RequestStart(true);
            Time.timeScale = Speed;
            yield return WaitUntil(() => _pilot.TimesForgotten > 0, 40);
            _pilot.Fights = true;
            yield return WaitUntil(() => _director.Encounter.ArmourShare <= 0, 40);
            Assert.That(_director.Encounter.PlayerForgotten, Is.False);
        }

        IEnumerator PlayTo(int choice, string ending)
        {
            _pilot.LastChoice = choice;
            _director.Hud.RequestStart(choice != 0);     // one route starts from the very beginning
            Time.timeScale = Speed;
            yield return WaitUntil(() => _director.EndingShown != null, 80);
            Assert.That(_director.EndingShown, Is.EqualTo(ending));
            Assert.That(_pilot.LineHits, Is.GreaterThan(0), "The armour should be cut along the white line.");
            Debug.Log($"Playthrough {ending}: {_pilot.Hits} hits, {_pilot.LineHits} on the line, hit {_pilot.TimesHit} times, forgotten {_pilot.TimesForgotten} times.");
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
