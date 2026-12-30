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
