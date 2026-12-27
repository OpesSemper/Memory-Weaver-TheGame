using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>The white line the companion reveals on the enemy. It faces one side, and only hits from there cut it.</summary>
    public sealed class WeakLine : MonoBehaviour
    {
        const float AcceptAngle = 62f;
        const float SurfaceRadius = 0.36f;
        const int Points = 14;

        [SerializeField] LineRenderer slash;
        [SerializeField] LineRenderer glow;

        float _shown, _target, _azimuth;

        public bool IsRevealed => _target > 0;
        public Vector3 WorldDirection => transform.rotation * Quaternion.Euler(0, _azimuth, 0) * Vector3.forward;

        public void Bind(LineRenderer thin, LineRenderer wide)
        {
            slash = thin;
            glow = wide;
        }

        public void Reveal(float azimuth)
        {
            _azimuth = azimuth;
            _target = 1;
            var around = Quaternion.Euler(0, azimuth, 0);
            slash.positionCount = glow.positionCount = Points;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                // A diagonal from hip to opposite shoulder, wrapped around the body.
                var local = Quaternion.Euler(0, Mathf.Lerp(-34, 34, t), 0) * Vector3.forward * SurfaceRadius;
                var point = around * local + Vector3.up * Mathf.Lerp(0.95f, 1.62f, t);
                slash.SetPosition(i, point);
                glow.SetPosition(i, point);
            }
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

        void Update()
        {
            _shown = Mathf.MoveTowards(_shown, _target, Time.deltaTime * 5f);
            Draw();
        }

        void Draw()
        {
            slash.enabled = glow.enabled = _shown > 0.01f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 9f);
            slash.widthMultiplier = 0.13f * _shown;
            glow.widthMultiplier = 0.60f * _shown * pulse;
        }
    }
}
