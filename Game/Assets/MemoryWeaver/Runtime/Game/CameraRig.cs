using Unity.Cinemachine;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Free-aim third-person camera, plus a fixed camera for conversations.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class CameraRig : MonoBehaviour
    {
        const float FarthestTalk = 6;

        [SerializeField] Transform pivot;
        [SerializeField] CinemachineCamera playCamera;
        [SerializeField] CinemachineCamera talkCamera;
        [SerializeField] CinemachineImpulseSource impulse;
        [SerializeField] float pivotHeight = 1.35f;
        [SerializeField] float minPitch = -28f;
        [SerializeField] float maxPitch = 55f;

        GameInput _input;
        Mover _target;
        float _yaw, _pitch = 10f;

        public bool Enabled { get; set; }
        public Vector3 Forward => Quaternion.Euler(0, _yaw, 0) * Vector3.forward;

        public void Bind(Transform cameraPivot, CinemachineCamera play, CinemachineCamera talk, CinemachineImpulseSource source)
        {
            pivot = cameraPivot;
            playCamera = play;
            talkCamera = talk;
            impulse = source;
        }

        public void Initialise(GameInput input, Mover target)
        {
            _input = input;
            _target = target;
        }

        public void SetAngles(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = pitch;
            Follow();
            playCamera.PreviousStateIsValid = false;
        }

        public Vector3 Flatten(Vector2 move) => Quaternion.Euler(0, _yaw, 0) * new Vector3(move.x, 0, move.y);

        public void Shake(float force)
        {
            if (force > 0) impulse.GenerateImpulseWithVelocity(Random.onUnitSphere * force);
        }

        /// <summary>Frames a speaker over the listener's shoulder, from the side with more room.</summary>
        public void Talk(Vector3 listener, Vector3 speaker, float speakerHeight)
        {
            Vector3 toSpeaker = speaker - listener;
            toSpeaker.y = 0;
            Vector3 forward = toSpeaker.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 head = listener + Vector3.up * 1.62f;
            Vector3 toCamera = right * 0.95f - forward * 0.95f, toOther = -right * 0.95f - forward * 0.95f;
            if (Room(head, toOther) > Room(head, toCamera) + 0.2f) toCamera = toOther;
            float room = Room(head, toCamera);
            // With a wall behind the listener, look from beside them instead.
            Vector3 position = room > 0.9f ? head + toCamera * Mathf.Min(1, room / toCamera.magnitude)
                : head + forward * 0.35f + Vector3.up * 0.1f;
            Vector3 face = speaker + Vector3.up * (speakerHeight * 0.84f);
            Vector3 view = position - face;
            if (view.magnitude > FarthestTalk || Room(face, view) < view.magnitude - 0.1f) position = InFrontOf(face, -forward);
            Shot(position, face);
        }

        /// <summary>For a speaker who is far away or behind a wall: the most open spot around their face.</summary>
        static Vector3 InFrontOf(Vector3 face, Vector3 facing)
        {
            Vector3 best = face + facing;
            float most = 0;
            foreach (float angle in new[] { 25f, -25f, 60f, -60f, 100f, -100f, 150f })
            {
                Vector3 offset = Quaternion.Euler(0, angle, 0) * facing * 2.4f + Vector3.up * 0.15f;
                float room = Room(face, offset);
                if (room <= most + 0.2f) continue;
                most = room;
                best = face + offset * Mathf.Min(1, room / offset.magnitude);
            }
            return best;
        }

        /// <summary>Shows someone from below, far enough to the side that whoever they face is not in the way.</summary>
        public void Reveal(Vector3 feet, Vector3 facing)
        {
            Vector3 middle = feet + Vector3.up * 1.25f, best = facing.normalized;
            float most = 0;
            foreach (float angle in new[] { 55f, -55f, 80f, -80f })
            {
                Vector3 offset = Quaternion.Euler(0, angle, 0) * facing.normalized * 3.4f + Vector3.down * 0.45f;
                float room = Room(middle, offset);
                if (room <= most + 0.2f) continue;
                most = room;
                best = offset * Mathf.Min(1, room / offset.magnitude);
            }
            Shot(middle + best, middle);
        }

        /// <summary>How far the camera can move from a point before it meets a wall or the scenery.</summary>
        static float Room(Vector3 from, Vector3 offset) =>
            Physics.SphereCast(from, 0.15f, offset.normalized, out var hit, offset.magnitude, ~(1 << 2)) ? hit.distance : offset.magnitude;

        public void Shot(Vector3 position, Vector3 focus)
        {
            talkCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
            talkCamera.Priority = 20;
        }

        public void EndTalk() => talkCamera.Priority = 0;

        void LateUpdate()
        {
            if (_target == null) return;
            if (Enabled && Time.timeScale > 0)
            {
                Vector2 look = _input.Look;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
            }
            Follow();
        }

        void Follow() => pivot.SetPositionAndRotation(
            _target.VisualPosition + Vector3.up * pivotHeight, Quaternion.Euler(_pitch, _yaw, 0));
    }
}
