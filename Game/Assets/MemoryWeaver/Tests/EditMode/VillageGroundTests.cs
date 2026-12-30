using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    /// <summary>People walk on plain boxes, so the land that is drawn has to lie where those boxes are.</summary>
    public sealed class VillageGroundTests
    {
        const float Floor = -0.36f;

        /// <summary>Corners of a model in the part of the village where people walk.</summary>
        static Vector3[] Walked(string model)
        {
            var part = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/MemoryWeaver/Art/Village/{model}.fbx").GetComponentInChildren<MeshFilter>();
            return part.sharedMesh.vertices.Select(part.transform.TransformPoint).Where(at => Mathf.Abs(at.x) < 8.2f && at.z is > 11.5f and < 25.3f).ToArray();
        }

        [Test]
        public void TheEarthNeitherCoversFeetNorLeavesThemInTheAir()
        {
            var land = Walked("SM_Island");
            Assert.That(land.Length, Is.GreaterThan(500));
            Assert.That(land.Max(at => at.y), Is.LessThan(Floor + 0.01f));
            Assert.That(land.Where(at => Mathf.Abs(at.x) > 1.6f).Min(at => at.y), Is.GreaterThan(Floor - 0.03f));
        }

        [Test]
        public void TheStonesOfThePathEndAtTheFeet() =>
            Assert.That(Walked("SM_Flagstones").Max(at => at.y), Is.EqualTo(Floor + 0.01f).Within(0.02f));
    }
}
