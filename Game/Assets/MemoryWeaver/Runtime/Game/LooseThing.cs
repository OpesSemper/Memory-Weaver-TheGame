using System.Collections.Generic;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// A rigid body that hangs or lies around, and answers to blades, landings and people who run into it.
    /// It never decides a fight: the rules do not read it, and a new phase puts it back.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LooseThing : MonoBehaviour
    {
        static readonly List<LooseThing> All = new();

        [Tooltip("Metres per second that a full blow gives it.")]
        [SerializeField] float kick = 2.4f;
        [Tooltip("Hanging things are moved a little by the draught, always.")]
        [SerializeField] bool hangs;

        Rigidbody _body;
        Vector3 _home;
        Quaternion _homeTurn;
        float _seed;

        public Rigidbody Body => _body;
        public bool Hangs => hangs;

        public void Bind(float blowSpeed, bool isHanging)
        {
            kick = blowSpeed;
            hangs = isHanging;
        }

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _home = transform.position;
            _homeTurn = transform.rotation;
            _seed = _home.x * 3.1f + _home.z * 1.7f;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void FixedUpdate()
        {
            if (!hangs) return;
            float gust = Mathf.PerlinNoise(Time.fixedTime * 0.35f, _seed) - 0.5f;
            _body.AddForce(new Vector3(gust, 0, Mathf.PerlinNoise(_seed, Time.fixedTime * 0.3f) - 0.5f) * 0.9f, ForceMode.Acceleration);
        }

        /// <summary>Hits everything loose in front of a blade or a claw.</summary>
        /// <param name="twist">Degrees to the side that the cut carries things, from the way the attacker faces.</param>
        public static void Strike(Vector3 from, Vector3 direction, float reach, float halfAngle, float force, float twist = 0)
        {
            Vector3 cut = Quaternion.Euler(0, twist, 0) * direction;
            foreach (var thing in All)
            {
                Vector3 to = thing._body.worldCenterOfMass - from;
                to.y = 0;
                // What hangs is above the blade, and only feels the air of it.
                if (to.magnitude > reach + 0.35f || Vector3.Angle(direction, to) > halfAngle) continue;
                thing.Hit((cut + 0.5f * to.normalized + Vector3.up * 0.25f).normalized, thing.hangs ? force * 0.35f : force);
            }
        }

        /// <summary>A heavy landing or a burst: everything near is thrown a little away from it.</summary>
        public static void Shake(Vector3 centre, float radius, float force)
        {
            foreach (var thing in All)
            {
                Vector3 to = thing._body.worldCenterOfMass - centre;
                to.y = 0;
                float near = 1 - to.magnitude / radius;
                if (near > 0) thing.Hit((to.normalized + Vector3.up * 0.3f).normalized, force * near);
            }
        }

        /// <summary>Puts everything back where the scene had it.</summary>
        public static void ResetAll()
        {
            foreach (var thing in All)
            {
                thing._body.position = thing.transform.position = thing._home;
                thing._body.rotation = thing.transform.rotation = thing._homeTurn;
                thing._body.linearVelocity = thing._body.angularVelocity = Vector3.zero;
            }
        }

        void Hit(Vector3 way, float force) =>
            // Below the middle of a hanging thing, above the middle of a lying one, so both also turn.
            // An impulse, because VelocityChange at a point leaves out the inertia and hardly turns anything.
            _body.AddForceAtPosition(way * (kick * force * _body.mass), _body.worldCenterOfMass + Vector3.up * (hangs ? -0.08f : 0.12f), ForceMode.Impulse);
    }
}
