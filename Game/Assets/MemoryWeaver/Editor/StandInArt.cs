using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Builds the village from simple shapes until its Blender art arrives.</summary>
    sealed class StandInArt
    {
        const string Folder = "Assets/MemoryWeaver/Art/StandIn";

        readonly ToonArt _toon = new(Folder);
        readonly Dictionary<string, Mesh> _meshes = new();

        public Material Toon(string name, Color color, float outline = 2f, Color? emission = null) => _toon.Toon(name, color, outline, emission: emission);

        /// <summary>Tapered cylinder standing on its base. A zero top radius makes a cone.</summary>
        public Mesh Frustum(string name, float bottom, float top, float height, int sides = 16)
        {
            if (_meshes.TryGetValue(name, out var mesh)) return mesh;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            float slope = (bottom - top) / height;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var around = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var normal = new Vector3(around.x, slope, around.z).normalized;
                vertices.Add(around * bottom);
                vertices.Add(around * top + Vector3.up * height);
                normals.Add(normal);
                normals.Add(normal);
                if (i == sides) break;
                int v = i * 2;
                triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
            }
            AddCap(vertices, normals, triangles, bottom, 0, Vector3.down, sides);
            if (top > 0.001f) AddCap(vertices, normals, triangles, top, height, Vector3.up, sides);
            mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            string path = $"{Folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return _meshes[name] = mesh;
        }

        static void AddCap(List<Vector3> vertices, List<Vector3> normals, List<int> triangles, float radius, float y, Vector3 normal, int sides)
        {
            int centre = vertices.Count;
            vertices.Add(Vector3.up * y);
            normals.Add(normal);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                normals.Add(normal);
                if (i == sides) break;
                if (normal.y > 0) triangles.AddRange(new[] { centre, centre + i + 2, centre + i + 1 });
                else triangles.AddRange(new[] { centre, centre + i + 1, centre + i + 2 });
            }
        }

        public GameObject Part(PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 angles = default)
        {
            var part = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return Place(part, parent, position, scale, material, angles);
        }

        public GameObject Part(Mesh mesh, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 angles = default)
        {
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            return Place(part, parent, position, scale, material, angles);
        }

        GameObject Place(GameObject part, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 angles)
        {
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(angles);
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }
    }
}
