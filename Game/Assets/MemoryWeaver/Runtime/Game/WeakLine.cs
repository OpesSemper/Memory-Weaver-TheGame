using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>The white line the companion reveals on the enemy. It faces one side, and only hits from there cut it.</summary>
    [DefaultExecutionOrder(10)]
    public sealed class WeakLine : MonoBehaviour
    {
        const float AcceptAngle = 62f;
        const int Points = 14;

        [SerializeField] Figure figure;
        [SerializeField] LineRenderer slash, glow;
        [Tooltip("Dark, under the white line. The enemy is nearly white itself.")]
        [SerializeField] LineRenderer edge;
        [Tooltip("Metres from the spine to just above the skin, at the hip and at the shoulder.")]
        [SerializeField] float hipRadius = 0.175f, shoulderRadius = 0.19f;

        float _shown, _target, _azimuth;

        public bool IsRevealed => _target > 0;
        public Vector3 WorldDirection => transform.rotation * Quaternion.Euler(0, _azimuth, 0) * Vector3.forward;

        public void Bind(Figure wounded, LineRenderer thin, LineRenderer wide, LineRenderer dark)
        {
            figure = wounded;
            slash = thin;
            glow = wide;
            edge = dark;
        }

        public void Reveal(float azimuth)
        {
            _azimuth = azimuth;
            _target = 1;
            slash.positionCount = glow.positionCount = edge.positionCount = Points;
        }

        public void Hide() => _target = 0;

        public bool IsHitFrom(Vector3 attackerPosition)
        {
            if (!IsRevealed) return false;
            Vector3 toAttacker = attackerPosition - transform.position;
            toAttacker.y = 0;
            return Vector3.Angle(WorldDirection, toAttacker) < AcceptAngle;
        }

        void Awake() => Draw();

        // After Figure, so that the line stays on the skin when the body leans or staggers.
        void LateUpdate()
        {
            _shown = Mathf.MoveTowards(_shown, _target, Time.deltaTime * 5f);
            Draw();
        }

        void Draw()
        {
            slash.enabled = glow.enabled = edge.enabled = _shown > 0.01f;
            if (!slash.enabled) return;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 9f);
            slash.widthMultiplier = 0.17f * _shown;
            glow.widthMultiplier = 0.60f * _shown * pulse;
            edge.widthMultiplier = 0.115f * _shown;
            Vector3 hip = figure.Body[Bone.Hips].position, neck = figure.Body[Bone.Neck].position;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                // A diagonal from hip to opposite shoulder, wrapped around the body.
                Vector3 outward = transform.rotation * Quaternion.Euler(0, _azimuth + Mathf.Lerp(-40, 40, t), 0) * Vector3.forward;
                Vector3 point = Vector3.Lerp(hip, neck, Mathf.Lerp(0.05f, 0.92f, t)) + outward * Mathf.Lerp(hipRadius, shoulderRadius, t);
                edge.SetPosition(i, point);
                slash.SetPosition(i, point + outward * 0.012f);
                glow.SetPosition(i, point + outward * 0.012f);
            }
        }
    }
}
