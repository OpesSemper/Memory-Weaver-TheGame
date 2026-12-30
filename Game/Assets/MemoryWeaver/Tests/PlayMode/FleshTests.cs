using System.Collections;
using System.Collections.Generic;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Joint = MemoryWeaver.Game.Joint;
using Pose = MemoryWeaver.Game.Pose;

namespace MemoryWeaver.Tests
{
    /// <summary>Shoulders and muscles on the real models. Needs no story file.</summary>
    public sealed class FleshTests
    {
        static IEnumerator Take(Figure figure, params (Joint, float, float, float)[] angles)
        {
            figure.Stance = new Pose(Vector3.zero, angles).AsStance();
            figure.Snap(true);
            yield return null;
            yield return null;
        }

        static float Stretch(Body body, Bone muscle) => body.Flesh.Stretch(System.Array.FindIndex(body.Flesh.Groups, group => group.bone == muscle));

        [UnityTest]
        public IEnumerator ShouldersRiseAndMusclesWork()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
                if (behaviour is PlayerController or EnemyController or Companion or GameDirector) behaviour.enabled = false;
            var faults = new List<string>();
            foreach (var mover in Object.FindObjectsByType<Mover>())
            {
                var figure = mover.Figure;
                var body = figure.Body;
                void Check(bool isRight, string what) { if (!isRight) faults.Add($"{mover.name}: {what}"); }
                float Rise() => body.transform.InverseTransformPoint(body[Bone.UpperArmR].position).y;

                Check(body.Flesh.HasShoulders, "no shoulders");
                yield return Take(figure);
                float low = Rise();
                yield return Take(figure, (Joint.ArmR, 0, 0, 165), (Joint.ArmL, 0, 0, -165));
                Check(Rise() - low is > 0.015f and < 0.10f, $"the shoulder rises {(Rise() - low) * 100:0.0} cm with the arm");

                yield return Take(figure, (Joint.ForeR, -10, 0, 0));
                float straight = Stretch(body, Bone.BicepsR), behind = Stretch(body, Bone.TricepsR);
                yield return Take(figure, (Joint.ForeR, -120, 0, 0));
                Check(Stretch(body, Bone.BicepsR) < straight - 0.15f, $"the biceps goes from {straight:0.00} to {Stretch(body, Bone.BicepsR):0.00} when the elbow bends");
                Check(Stretch(body, Bone.TricepsR) > behind + 0.05f, $"the triceps goes from {behind:0.00} to {Stretch(body, Bone.TricepsR):0.00} when the elbow bends");
                Vector3 size = body[Bone.BicepsR].localScale;
                Check(size.y < 0.9f && size.z > 1.1f, $"the bent biceps is {size.y:0.00} long and {size.z:0.00} thick");
            }
            Assert.That(faults, Is.Empty);
        }
    }
}
