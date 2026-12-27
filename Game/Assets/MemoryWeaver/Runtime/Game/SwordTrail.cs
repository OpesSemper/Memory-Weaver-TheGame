using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Ribbon between the blade's base and tip over the last moments of a swing.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [DefaultExecutionOrder(200)]
    public sealed class SwordTrail : MonoBehaviour
    {
        const int Samples = 18;
        const float Life = 0.16f;

        [SerializeField] PlayerController player;
        [SerializeField] float bladeLength = 0.95f;

        readonly Vector3[] _tips = new Vector3[Samples], _bases = new Vector3[Samples];
        readonly float[] _ages = new float[Samples];
        readonly Vector3[] _vertices = new Vector3[Samples * 2];
        readonly Color[] _colors = new Color[Samples * 2];
        readonly Vector2[] _uvs = new Vector2[Samples * 2];
        Mesh _mesh;
        int _count;

        public void Bind(PlayerController owner) => player = owner;

        void Awake()
        {
            _mesh = new Mesh { name = "Sword trail" };
            _mesh.MarkDynamic();
            var triangles = new int[(Samples - 1) * 6];
            for (int i = 0; i < Samples - 1; i++)
            {
                int v = i * 2, t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2;
                triangles[t + 4] = v + 1;
                triangles[t + 5] = v + 3;
            }
            _mesh.vertices = _vertices;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000);
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        void OnDestroy() => Destroy(_mesh);

        void LateUpdate()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int i = 0; i < _count; i++) _ages[i] += Time.deltaTime;
            while (_count > 0 && _ages[_count - 1] > Life) _count--;

            var snapshot = player.Snapshot;
            bool swinging = snapshot.action == Combat.CombatAction.Attack
                && snapshot.tick + 3 >= player.Config.Attack(snapshot.comboStep).startup
                && snapshot.tick <= player.Config.Attack(snapshot.comboStep).startup + player.Config.Attack(snapshot.comboStep).active + 2;
            if (swinging && !player.Figure.Paused) Push(player.Figure.Blade);
            GetComponent<MeshRenderer>().enabled = _count > 1;
            if (_count > 1) Rebuild();
        }

        void Push(Transform blade)
        {
            _count = Mathf.Min(_count + 1, Samples);
            for (int i = _count - 1; i > 0; i--)
            {
                _tips[i] = _tips[i - 1];
                _bases[i] = _bases[i - 1];
                _ages[i] = _ages[i - 1];
            }
            _tips[0] = blade.position + blade.forward * bladeLength;
            _bases[0] = blade.position + blade.forward * (bladeLength * 0.25f);
            _ages[0] = 0;
        }

        void Rebuild()
        {
            for (int i = 0; i < Samples; i++)
            {
                int k = Mathf.Min(i, _count - 1);
                float fade = i < _count ? 1 - _ages[k] / Life : 0;
                _vertices[i * 2] = _bases[k];
                _vertices[i * 2 + 1] = _tips[k];
                _uvs[i * 2] = new Vector2(0, 0.12f);
                _uvs[i * 2 + 1] = new Vector2(0, 0.55f);
                _colors[i * 2] = _colors[i * 2 + 1] = Color.white.WithAlpha(fade * fade);
            }
            _mesh.vertices = _vertices;
            _mesh.colors = _colors;
            _mesh.uv = _uvs;
        }
    }
}
