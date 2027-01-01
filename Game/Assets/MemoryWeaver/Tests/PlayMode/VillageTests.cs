using System.Collections;
using System.Linq;
using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MemoryWeaver.Tests
{
    /// <summary>The village outside the granary. Needs no story file.</summary>
    public sealed class VillageTests
    {
        [UnityTest]
        public IEnumerator TheVillageIsOnlyDrawnWhereItCanBeSeen()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            yield return null;
            Object.FindAnyObjectByType<GameDirector>().enabled = false;
            foreach (var part in Camera.main.GetComponents<MonoBehaviour>())
                if (part.GetType().Name == "CinemachineBrain") part.enabled = false;
            var stage = Object.FindAnyObjectByType<Stage>();
            var house = GameObject.Find("SM_House").GetComponentInChildren<Renderer>();
            var blades = Object.FindAnyObjectByType<Grass>().GetComponentInChildren<Renderer>();
            foreach (var (isClosed, z, isHidden) in new[] { (true, 0f, true), (true, 14f, false), (false, 0f, false), (true, 0f, true), (false, 0f, false) })
            {
                stage.DoorClosed = isClosed;
                Camera.main.transform.position = new Vector3(0, 2, z);
                yield return null;
                yield return null;
                Assert.That(house.forceRenderingOff, Is.EqualTo(isHidden), $"house, door closed {isClosed}, camera at {z}");
                Assert.That(blades.forceRenderingOff, Is.EqualTo(isHidden), $"grass, door closed {isClosed}, camera at {z}");
            }
        }

        [UnityTest]
        public IEnumerator GrassGrowsWithoutShadowsAndOutsideTheGranary()
        {
            yield return SceneManager.LoadSceneAsync("Demo");
            var squares = Object.FindAnyObjectByType<Grass>().GetComponentsInChildren<MeshRenderer>();
            Assert.That(squares.Sum(part => part.GetComponent<MeshFilter>().sharedMesh.vertexCount), Is.EqualTo(7500 * 7 * 5));
            Assert.That(squares.All(part => part.shadowCastingMode == ShadowCastingMode.Off));
            var inside = new Bounds(new Vector3(0, 1, 0), new Vector3(4, 2, 12));
            Assert.That(squares.Any(part => part.bounds.Intersects(inside)), Is.False, "grass in the granary");
        }
    }
}
