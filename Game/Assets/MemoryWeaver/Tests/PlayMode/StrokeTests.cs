using System;
using System.Collections;
using System.Collections.Generic;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MemoryWeaver.Tests
{
    /// <summary>Measures how a slash runs through the body, and when the blade arrives. Needs no story file.</summary>
    public sealed class StrokeTests
    {
        const int Rate = 480;

        /// <summary>Notes the turn of each part against the one before it, after the pose of every frame is final.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class Recorder : MonoBehaviour
        {
            static readonly Bone[] Parts = { Bone.Hips, Bone.Chest, Bone.UpperArmR, Bone.ForearmR, Bone.HandR };
            public Figure figure;
            public readonly List<Quaternion[]> Turns = new();
            public readonly List<Vector3> Blade = new();

            void LateUpdate()
            {
                var turns = new Quaternion[Parts.Length];
                for (int i = 0; i < turns.Length; i++)
                    turns[i] = Quaternion.Inverse(i == 0 ? figure.transform.rotation : figure.Body.Facing(Parts[i - 1])) * figure.Body.Facing(Parts[i]);
                Turns.Add(turns);
                Blade.Add(figure.transform.InverseTransformDirection(figure.Blade.forward));
            }

            /// <summary>Seconds at which a part turns fastest, between two times.</summary>
            public float Fastest(int part, float from, float to)
            {
                float best = 0, at = 0;
                for (int i = Mathf.Max(1, (int)(from * Rate)); i < Mathf.Min(Turns.Count, to * Rate); i++)
                {
                    float speed = Quaternion.Angle(Turns[i - 1][part], Turns[i][part]);
                    if (speed > best) (best, at) = (speed, i);
                }
                return at / Rate;
            }

            /// <summary>Seconds at which the blade passes in front of the body: from side to side, or from above to level.</summary>
            public float PassesTheFront(Func<Vector3, float> across, float from)
            {
                for (int i = Mathf.Max(1, (int)(from * Rate)); i < Blade.Count; i++)
                    if (across(Blade[i - 1]) * across(Blade[i]) <= 0) return i / (float)Rate;
                return -1;
            }
        }

        [UnityTest]
        public IEnumerator TheHipsLeadAndTheBladeArrivesInTime()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            var player = Object.FindAnyObjectByType<PlayerController>();
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
                if (behaviour is PlayerController or EnemyController or Companion or GameDirector) behaviour.enabled = false;
            var figure = player.GetComponent<Mover>().Figure;
            figure.Stance = Poses.Guard;
            var faults = new List<string>();
            for (uint step = 0; step < 3; step++)
            {
                yield return new WaitForSeconds(1);
                var timing = player.Config.Attack(step);
                float start = timing.startup / 60f, end = (timing.startup + timing.active) / 60f;
                Time.captureDeltaTime = 1f / Rate;
                yield return null;
                var recorder = figure.gameObject.AddComponent<Recorder>();
                recorder.figure = figure;
                figure.Play(Poses.Attack(step, timing));
                while (recorder.Turns.Count < (end + 0.15f) * Rate) yield return null;
                var fastest = new float[5];
                for (int part = 0; part < 5; part++) fastest[part] = recorder.Fastest(part, start * 0.5f, end + 0.1f);
                float front = step == 2 ? recorder.PassesTheFront(blade => blade.y, start * 0.8f) : recorder.PassesTheFront(blade => blade.x, start * 0.8f);
                Debug.Log($"Stroke {step + 1}: hits from {start * 1000:0} to {end * 1000:0} ms; hips, chest, arm, forearm, hand fastest at "
                    + $"{string.Join(", ", Array.ConvertAll(fastest, x => (x * 1000).ToString("0")))} ms; blade in front at {front * 1000:0} ms");
                if (fastest[4] - fastest[0] < 0.05f) faults.Add($"Attack {step + 1}: the hips lead the hand by {(fastest[4] - fastest[0]) * 1000:0} ms");
                if (front < start - 1 / 60f || front > end + 1 / 60f) faults.Add($"Attack {step + 1}: the blade is in front at {front * 1000:0} ms, and hits from {start * 1000:0} to {end * 1000:0}");
                Object.Destroy(recorder);
                Time.captureDeltaTime = 0;
            }
            Assert.That(faults, Is.Empty);
        }

        [TearDown]
        public void RunNormally() => Time.captureDeltaTime = 0;
    }
}
