using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Grows grass at the places that Tools/Blender/village/export_village.py chose. The blades of one square of land
    /// are one mesh, made when the scene starts, so a square behind the camera costs nothing. The toon shader bends them.
    /// </summary>
    public sealed class Grass : MonoBehaviour
    {
        const int Blades = 7, FloatsPerTuft = 5;
        const float Square = 8;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 position;
            public Color32 shade; // red: how light, green: from root to tip
            public Vector3 root;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0),
        };
        static readonly int Walkers = Shader.PropertyToID("_Walkers");

        [SerializeField] TextAsset places;
        [SerializeField] Material material;
        [SerializeField] Mover[] people;

        readonly Vector4[] _walkers = new Vector4[4];
        readonly List<Mesh> _meshes = new();

        public void Bind(TextAsset grassPlaces, Material blades, Mover[] walkers)
        {
            places = grassPlaces;
            material = blades;
            people = walkers;
        }

        void Awake()
        {
            var tufts = MemoryMarshal.Cast<byte, float>(places.bytes);
            var squares = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < tufts.Length; i += FloatsPerTuft)
            {
                var square = new Vector2Int(Mathf.FloorToInt(tufts[i] / Square), Mathf.FloorToInt(tufts[i + 2] / Square));
                if (!squares.TryGetValue(square, out var list)) squares[square] = list = new List<int>();
                list.Add(i);
            }
            var random = new System.Random(7);
            foreach (var square in squares.Values) Grow(tufts, square, random);
        }

        void OnDestroy()
        {
            foreach (var mesh in _meshes) Destroy(mesh);
        }

        void Grow(System.ReadOnlySpan<float> tufts, List<int> square, System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            int count = square.Count * Blades;
            var vertices = new NativeArray<Vertex>(count * 5, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var indices = new NativeArray<ushort>(count * 9, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            int v = 0, t = 0;
            foreach (int i in square)
            {
                var root = new Vector3(tufts[i], tufts[i + 1], tufts[i + 2]);
                for (int blade = 0; blade < Blades; blade++)
                {
                    float angle = R(0, Mathf.PI * 2), high = tufts[i + 4] * R(0.55f, 1), lean = R(0.05f, 0.5f) * high, tone = R(0.85f, 1.15f);
                    var out_ = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 side = new Vector3(-out_.z, 0, out_.x) * R(0.018f, 0.032f), foot = root + out_ * R(0, 0.13f);
                    Vector3 middle = foot + out_ * (lean * 0.4f) + Vector3.up * (high * 0.6f), tip = foot + out_ * lean + Vector3.up * high;
                    Vertex At(Vector3 position, float light, float along) =>
                        new() { position = position, root = root, shade = new Color(light * tone / 2, along, 0) };
                    foreach (int corner in new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3 }) indices[t++] = (ushort)(v + corner);
                    vertices[v++] = At(foot - side, 0.70f, 0);
                    vertices[v++] = At(foot + side, 0.70f, 0);
                    vertices[v++] = At(middle - side * 0.8f, 1.0f, 0.6f);
                    vertices[v++] = At(middle + side * 0.8f, 1.0f, 0.6f);
                    vertices[v++] = At(tip, 1.36f, 1);
                }
            }
            var mesh = new Mesh { name = "Grass" };
            _meshes.Add(mesh);
            mesh.SetVertexBufferParams(vertices.Length, Layout);
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length));
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);

            var land = new GameObject("Grass Square", typeof(MeshFilter), typeof(MeshRenderer));
            land.transform.SetParent(transform, false);
            land.GetComponent<MeshFilter>().sharedMesh = mesh;
            var part = land.GetComponent<MeshRenderer>();
            part.sharedMaterial = material;
            part.shadowCastingMode = ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            for (int i = 0; i < _walkers.Length; i++)
            {
                bool isHere = i < people.Length && people[i] && people[i].isActiveAndEnabled;
                _walkers[i] = isHere ? people[i].VisualPosition : Vector3.zero;
                _walkers[i].w = isHere ? 1 : 0;
            }
            Shader.SetGlobalVectorArray(Walkers, _walkers);
        }
    }
}
