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
    /// <summary>Measures how the characters move on the real models. Needs no story file.</summary>
    public sealed class MovementTests
    {
        Mover _player;
        Driver _driver;
        readonly List<string> _faults = new();

        /// <summary>Moves one character along a given velocity on every tick, as its controller would.</summary>
        sealed class Driver : MonoBehaviour
        {
            public Mover mover;
            public Func<float, Vector3> velocity = _ => Vector3.zero;
            public float turnRate = 540;
            float _time;
            Vector3 _speed;

            public void Restart(Func<float, Vector3> path)
            {
                velocity = path;
                _time = 0;
            }

            void FixedUpdate()
            {
                _time += Time.fixedDeltaTime;
                Vector3 wish = velocity(_time);
                _speed = Vector3.MoveTowards(_speed, wish, 28 * Time.fixedDeltaTime);
                mover.TurnToward(wish, turnRate);
                mover.Step(_speed);
            }
        }

        // A CharacterController floats a little above the floor.
        static float FloorUnder(Mover mover) =>
            Physics.Raycast(mover.VisualPosition + Vector3.up, Vector3.down, out var hit, 3, Layers.Floor, QueryTriggerInteraction.Ignore) ? hit.point.y : 0;

        /// <summary>The ball of one foot, as a point on the skin.</summary>
        sealed class Ball
        {
            readonly Transform _foot;
            readonly Vector3 _local;
            Vector3 _last;
            bool _wasDown;
            public float Slid { get; private set; }
            public float Lowest { get; private set; } = 9;

            public Ball(Mover mover, Bone bone, in Footwork.Foot planted)
            {
                _foot = mover.Figure.Body[bone];
                _local = _foot.InverseTransformPoint(planted.ground + Quaternion.Euler(0, planted.yaw, 0) * Vector3.forward * 0.13f);
            }

            public Vector3 Position => _foot.TransformPoint(_local);

            public void Measure(float floor)
            {
                Vector3 now = Position;
                float height = now.y - floor;
                Lowest = Mathf.Min(Lowest, height);
                bool isDown = height < 0.02f;
                if (isDown && _wasDown) Slid += new Vector2(now.x - _last.x, now.z - _last.z).magnitude;
                _last = now;
                _wasDown = isDown;
            }
        }

        /// <summary>Reads both feet at the end of every frame, when the pose is final.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class Meter : MonoBehaviour
        {
            public Mover mover;
            public float Distance { get; private set; }
            public Ball Right { get; private set; }
            public Ball Left { get; private set; }
            Vector3 _last;

            void LateUpdate()
            {
                if (Right == null)
                {
                    (Right, Left) = (new Ball(mover, Bone.FootR, mover.Figure.Feet.Right), new Ball(mover, Bone.FootL, mover.Figure.Feet.Left));
                    _last = mover.VisualPosition;
                }
                float floor = FloorUnder(mover);
                Right.Measure(floor);
                Left.Measure(floor);
                Distance += (mover.VisualPosition - _last).magnitude;
                _last = mover.VisualPosition;
            }
        }

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
                if (behaviour is PlayerController or EnemyController or Companion or GameDirector) behaviour.enabled = false;
            _faults.Clear();
            _player = Object.FindAnyObjectByType<PlayerController>().GetComponent<Mover>();
            // Nobody stands on the track.
            int place = 0;
            foreach (var mover in Object.FindObjectsByType<Mover>()) mover.Warp(new Vector3(-3 + 2 * place++, 0.02f, 8.2f), 180);
            _player.Warp(new Vector3(0, 0.02f, 6), 180);
            _driver = new GameObject("Driver").AddComponent<Driver>();
            _driver.mover = _player;
            yield return new WaitForSeconds(0.8f);
        }

        IEnumerator Slide(string label, Func<float, Vector3> path, float seconds, float mostShare)
        {
            var meter = new GameObject("Meter").AddComponent<Meter>();
            meter.mover = _player;
            yield return null;
            _driver.Restart(path);
            yield return new WaitForSeconds(seconds);
            float slid = meter.Right.Slid + meter.Left.Slid, share = slid / Mathf.Max(0.01f, meter.Distance);
            Debug.Log($"Movement {label}: {meter.Distance:0.0} m, feet slid {slid:0.00} m, {share * 100:0}% of the way; lowest {Mathf.Min(meter.Right.Lowest, meter.Left.Lowest) * 100:0.0} cm");
            Object.Destroy(meter.gameObject);
            _driver.Restart(_ => Vector3.zero);
            if (share > mostShare) _faults.Add($"{label}: {share * 100:0}% instead of at most {mostShare * 100:0}%");
        }

        [UnityTest]
        public IEnumerator FeetStayWhereTheyLand()
        {
            yield return Slide("walk", _ => new Vector3(0, 0, -1.5f), 4, 0.05f);
            _player.Warp(new Vector3(0, 0.02f, 6), 180);
            yield return new WaitForSeconds(0.5f);
            yield return Slide("jog", _ => new Vector3(0, 0, -3), 3.5f, 0.05f);
            _player.Warp(new Vector3(0, 0.02f, 6), 180);
            yield return new WaitForSeconds(0.5f);
            yield return Slide("run", _ => new Vector3(0, 0, -5.4f), 2.1f, 0.05f);
            _player.Warp(new Vector3(0, 0.02f, 0), 180);
            yield return new WaitForSeconds(0.5f);
            yield return Slide("circle", t => Quaternion.Euler(0, t * 110, 0) * new Vector3(0, 0, -3), 5, 0.10f);
            _player.Warp(new Vector3(0, 0.02f, 2), 180);
            yield return new WaitForSeconds(0.5f);
            yield return Slide("back and forth", t => new Vector3(0, 0, Mathf.Repeat(t, 2) < 1 ? -5.4f : 5.4f), 6, 0.14f);
            Assert.That(_faults, Is.Empty);
        }
    }
}
