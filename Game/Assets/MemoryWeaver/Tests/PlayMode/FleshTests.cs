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
        public IEnumerator ElbowsAndKneesShareTheBend()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
                if (behaviour is PlayerController or EnemyController or Companion or GameDirector) behaviour.enabled = false;
            var faults = new List<string>();
            foreach (var mover in Object.FindObjectsByType<Mover>())
            {
                var body = mover.Figure.Body;
                // How a bone is turned from the pose in which the skin was made.
                var made = new Dictionary<Transform, Quaternion>();
                foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    for (int i = 0; i < skin.bones.Length; i++) made[skin.bones[i]] = skin.sharedMesh.bindposes[i].rotation * Quaternion.Inverse(skin.transform.rotation);
                yield return Take(mover.Figure, (Joint.ForeR, -100, 0, 0), (Joint.ForeL, -100, 0, 0), (Joint.LegR, -80, 0, 0), (Joint.ShinR, 90, 0, 0));
                foreach (var (joint, upper, lower) in new[]
                {
                    (Bone.ElbowR, Bone.UpperArmR, Bone.ForearmR), (Bone.ElbowL, Bone.UpperArmL, Bone.ForearmL),
                    (Bone.KneeR, Bone.ThighR, Bone.ShinR), (Bone.KneeL, Bone.ThighL, Bone.ShinL),
                })
                {
                    if (!body[joint]) { faults.Add($"{mover.name} has no {joint}"); continue; }
                    Quaternion Turn(Bone bone) => body[bone].rotation * made[body[bone]];
                    float whole = Quaternion.Angle(Turn(upper), Turn(lower)), above = Quaternion.Angle(Turn(upper), Turn(joint)), below = Quaternion.Angle(Turn(joint), Turn(lower));
                    if (Mathf.Abs(above - whole / 2) > 1 || Mathf.Abs(below - whole / 2) > 1) faults.Add($"{mover.name}: of a bend of {whole:0} degrees, {joint} takes {above:0} and leaves {below:0}");
                    if (joint != Bone.KneeL && whole < 60) faults.Add($"{mover.name}: {joint} bends only {whole:0} degrees");
                }
            }
            Assert.That(faults, Is.Empty);
        }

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
