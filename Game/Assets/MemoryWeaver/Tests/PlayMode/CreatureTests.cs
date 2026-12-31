using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MemoryWeaver.Tests
{
    /// <summary>The creature in its trial scene, with its own body if that is on this machine and with the stand-in if not.</summary>
    public sealed class CreatureTests
    {
        PlayerController _player;
        CreatureController _creature;
        Encounter _encounter;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("CreatureTrial");
            _player = Object.FindAnyObjectByType<PlayerController>();
            _creature = Object.FindAnyObjectByType<CreatureController>();
            _encounter = Object.FindAnyObjectByType<Encounter>();
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator ItAttacksAPlayerWhoStandsStill()
        {
            var blows = new List<CreatureClip>();
            _creature.StrikeStarted += () => blows.Add(_creature.Body.Clip);
            float full = _encounter.PlayerShare;
            for (float t = 0; t < 25 && _encounter.PlayerShare >= full; t += Time.deltaTime) yield return null;
            Assert.That(blows, Is.Not.Empty, "it never attacked");
            Assert.That(_encounter.PlayerShare, Is.LessThan(full), "none of its blows arrived");
        }

        [UnityTest]
        public IEnumerator APounceCoversTheGroundAndThenLandsOnce()
        {
            int hits = 0;
            _encounter.PlayerWasHit += _ => hits++;
            for (float t = 0; t < 40; t += Time.deltaTime)
            {
                if (_creature.State == EnemyState.Strike && _creature.Body.Clip == CreatureClip.Pounce) break;
                yield return null;
            }
            Assert.That(_creature.Body.Clip, Is.EqualTo(CreatureClip.Pounce), "it never pounced");
            hits = 0;
            Vector3 from = _creature.Mover.Position;
            while (_creature.State is EnemyState.Strike or EnemyState.Recover) yield return null;
            Assert.That(Vector3.Distance(from, _creature.Mover.Position), Is.GreaterThan(0.6f));
            Assert.That(hits, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ItStaggersAndThenHuntsAgain()
        {
            _creature.Open(90);
            Assert.That(_creature.IsOpen, Is.True);
            yield return new WaitForSeconds(1);
            Assert.That(_creature.State, Is.EqualTo(EnemyState.Stagger));
            yield return new WaitForSeconds(1);
            Assert.That(_creature.IsOpen, Is.False);
            Assert.That(_creature.State, Is.Not.EqualTo(EnemyState.Stagger));
        }

        /// <summary>Reads the paws at the end of every frame, when the pose is final.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class PawMeter : MonoBehaviour
        {
            public Transform[] paws;
            public float floor;
            public float Lowest { get; private set; } = 9;
            public float Slid { get; private set; }
            Vector3[] _last;

            void LateUpdate()
            {
                var now = paws.Select(paw => paw.position).ToArray();
                float ground = now.Min(at => at.y);
                Lowest = Mathf.Min(Lowest, ground - floor);
                // The paw nearest to the ground bears weight, so it must not move.
                int down = System.Array.FindIndex(now, at => at.y == ground);
                if (_last != null) Slid += new Vector2(now[down].x - _last[down].x, now[down].z - _last[down].z).magnitude;
                _last = now;
            }
        }

        [UnityTest]
        public IEnumerator ThePawsHoldTheGroundOnAStraightWalk()
        {
            if (!_creature.Body.HasClips) Assert.Ignore("The creature's own body is not on this machine.");
            _creature.enabled = false;
            _creature.Mover.Warp(new Vector3(0, -0.36f, 24), 180);
            var body = _creature.Body;
            var meter = body.gameObject.AddComponent<PawMeter>();
            meter.paws = body.GetComponentsInChildren<Transform>().Where(bone => bone.name.Contains("Paw_")).ToArray();
            Assert.That(meter.paws.Length, Is.EqualTo(4));
            meter.floor = -0.36f;
            body.Play(CreatureClip.Walk, 0);
            for (int i = 0; i < 180; i++)
            {
                _creature.Mover.Step(_creature.Mover.Forward * CreatureMoves.WalkPace);
                body.Step(1);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(meter.Lowest, Is.GreaterThan(-0.03f));
            // Of 2.7 m of way. A paw rolls a little over its toes.
            Assert.That(meter.Slid, Is.LessThan(0.5f));
        }
    }
}
