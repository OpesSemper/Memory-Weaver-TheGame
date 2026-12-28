using System.Collections;
using System.Linq;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MemoryWeaver.Tests
{
    /// <summary>Things that swing and slide in the granary, with the real scene and the real physics. Needs no story file.</summary>
    public sealed class LooseThingTests
    {
        LooseThing[] _all;
        Mover _player;

        sealed class Walker : MonoBehaviour
        {
            public Mover mover;
            public Vector3 velocity;
            void FixedUpdate() => mover.Step(velocity);
        }

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
                if (behaviour is PlayerController or EnemyController or Companion or GameDirector) behaviour.enabled = false;
            _all = Object.FindObjectsByType<LooseThing>();
            _player = Object.FindAnyObjectByType<PlayerController>().GetComponent<Mover>();
            // Out of the way of what falls and slides here.
            int place = 0;
            foreach (var mover in Object.FindObjectsByType<Mover>()) mover.Warp(new Vector3(-3 + 2 * place++, 0.02f, 7.5f), 180);
            yield return new WaitForSeconds(1.5f);
        }

        static float Lean(LooseThing thing) => Vector3.Angle(thing.transform.up, Vector3.up);

        [UnityTest]
        public IEnumerator EverythingRestsWhereTheSceneHasIt()
        {
            Assert.That(_all.Count(thing => thing.Hangs), Is.EqualTo(6), "lanterns");
            Assert.That(_all.Count(thing => !thing.Hangs), Is.GreaterThanOrEqualTo(5), "sacks");
            foreach (var thing in _all)
            {
                Assert.That(Lean(thing), Is.LessThan(8), thing.name);
                if (thing.Hangs) continue;
                Assert.That(thing.Body.linearVelocity.magnitude, Is.LessThan(0.05f), thing.name);
                Assert.That(thing.transform.position.y, Is.InRange(-0.03f, 0.05f), thing.name);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LanternsSwingFromTheirHooksAndSettle()
        {
            var lanterns = _all.Where(thing => thing.Hangs).ToArray();
            var hooks = lanterns.Select(thing => thing.transform.TransformPoint(thing.GetComponent<ConfigurableJoint>().anchor)).ToArray();
            LooseThing.Shake(Vector3.zero, 14, 1.5f);
            float most = 0;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                most = Mathf.Max(most, lanterns.Max(Lean));
                for (int i = 0; i < lanterns.Length; i++)
                {
                    Vector3 now = lanterns[i].transform.TransformPoint(lanterns[i].GetComponent<ConfigurableJoint>().anchor);
                    Assert.That(Vector3.Distance(now, hooks[i]), Is.LessThan(0.03f), "off its hook");
                }
                yield return null;
            }
            Debug.Log($"Loose lanterns: swung {most:0} degrees");
            Assert.That(most, Is.InRange(10, 50));
            yield return new WaitForSeconds(10);
            Assert.That(lanterns.Max(Lean), Is.LessThan(8));
        }

        [UnityTest]
        public IEnumerator WalkingIntoASackPushesIt()
        {
            var sack = _all.First(thing => !thing.Hangs);
            Vector3 start = new(0, 0.01f, 1);
            sack.Body.position = sack.transform.position = start;
            _player.Warp(new Vector3(0, 0.02f, 2.6f), 180);
            yield return new WaitForSeconds(0.5f);
            var walker = _player.gameObject.AddComponent<Walker>();
            (walker.mover, walker.velocity) = (_player, new Vector3(0, 0, -1.5f));
            yield return new WaitForSeconds(2.2f);
            walker.velocity = Vector3.zero;
            float pushed = start.z - sack.transform.position.z;
            yield return new WaitForSeconds(2);
            Debug.Log($"Loose sack: pushed {pushed:0.00} m by a walk, rests at {sack.transform.position.y:0.000} m, lean {Lean(sack):0}, player at {_player.Position:0.00}");
            Assert.That(pushed, Is.GreaterThan(0.3f));
            Assert.That(sack.Body.linearVelocity.magnitude, Is.LessThan(0.05f));
            Assert.That(sack.Body.worldCenterOfMass.y, Is.InRange(0.1f, 0.6f));
        }

        [UnityTest]
        public IEnumerator ABladeKnocksASackAwayAndTheNextPhasePutsItBack()
        {
            var sack = _all.First(thing => !thing.Hangs);
            Vector3 home = sack.transform.position, from = home + Vector3.back * 1.2f;
            LooseThing.Strike(from, Vector3.back, 2, 70, 1);
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(home, sack.transform.position), Is.LessThan(0.05f), "a blow the other way");
            LooseThing.Strike(from, Vector3.forward, 2, 70, 1);
            yield return new WaitForSeconds(2.5f);
            float moved = Vector3.Distance(home, sack.transform.position);
            Debug.Log($"Loose sack: a blow moved it {moved:0.00} m, lean {Lean(sack):0}");
            Assert.That(moved, Is.InRange(0.1f, 2.5f));
            Assert.That(sack.Body.linearVelocity.magnitude, Is.LessThan(0.1f));
            LooseThing.ResetAll();
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.Distance(home, sack.transform.position), Is.LessThan(0.05f));
            Assert.That(Lean(sack), Is.LessThan(5));
        }

        [UnityTest]
        public IEnumerator ASackDroppedFromTheRoofStopsOnTheFloor()
        {
            var sack = _all.First(thing => !thing.Hangs);
            sack.Body.position = sack.transform.position = new Vector3(0, 4.5f, 0);
            yield return new WaitForSeconds(4);
            Assert.That(sack.Body.worldCenterOfMass.y, Is.InRange(0.1f, 0.6f));
            Assert.That(sack.Body.linearVelocity.magnitude, Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator OnlyHairAndClothSway()
        {
            var walker = _player.gameObject.AddComponent<Walker>();
            (walker.mover, walker.velocity) = (_player, new Vector3(0, 0, -4.6f));
            yield return new WaitForSeconds(0.5f);
            var block = new MaterialPropertyBlock();
            int swaying = 0;
            foreach (var part in _player.Figure.Body.Renderers)
            {
                part.GetPropertyBlock(block);
                bool isSoft = part.name.Contains("_Hair_") || (part.name.Contains("_Outfit_") && part.name.Contains("_Cloth"));
                bool sways = block.GetVector("_CoatTip") != Vector4.zero;
                Assert.That(sways, Is.EqualTo(isSoft), part.name);
                if (sways) swaying++;
            }
            Assert.That(swaying, Is.GreaterThan(4));
        }

        [UnityTest]
        public IEnumerator HairAndCoatTrailBehindARunAndComeToRest()
        {
            _player.Warp(new Vector3(0, 0.02f, 6), 180);
            yield return new WaitForSeconds(1.5f);
            float still = _player.Figure.Sway.CoatOffset.magnitude;
            var walker = _player.gameObject.AddComponent<Walker>();
            (walker.mover, walker.velocity) = (_player, new Vector3(0, 0, -4.6f));
            yield return new WaitForSeconds(0.5f);
            Vector3 coat = _player.Figure.Sway.CoatOffset, hair = _player.Figure.Sway.HairOffset;
            walker.velocity = Vector3.zero;
            yield return new WaitForSeconds(3);
            float after = _player.Figure.Sway.CoatOffset.magnitude;
            Debug.Log($"Loose cloth: still {still:0.000}, running coat {coat:0.00} hair {hair:0.00}, after {after:0.000}");
            Assert.That(coat.z, Is.InRange(0.04f, 0.20f), "the coat trails behind");
            Assert.That(hair.z, Is.InRange(0.01f, 0.13f), "the hair trails behind");
            Assert.That(after, Is.LessThan(0.04f));
        }
    }
}
