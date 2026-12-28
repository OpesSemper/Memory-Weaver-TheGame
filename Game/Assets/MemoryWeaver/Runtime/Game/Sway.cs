using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Lets hair and coat tails trail behind the body. Two points per part, half way and at the tip, follow their place
    /// on the skeleton on loose springs; the toon shader bends the mesh through them. How far a vertex can move is
    /// stored in the mesh when the model is imported.
    /// </summary>
    public sealed class Sway
    {
        struct Strand
        {
            public Bone bone;
            public float length, most;
            Vector3 _middle, _middleSpeed, _tip, _tipSpeed;

            /// <summary>Returns how far the middle and the tip are from where a stiff part would have them.</summary>
            public (Vector3 middle, Vector3 tip) Step(Body body, float deltaTime, bool snap)
            {
                var root = body[bone];
                Vector3 down = body.Facing(bone) * Vector3.down;
                Vector3 middle = root.position + down * (length * 0.5f), tip = root.position + down * length;
                if (snap) (_middle, _middleSpeed, _tip, _tipSpeed) = (middle, Vector3.zero, tip, Vector3.zero);
                // It hangs: when the body bends, the tip falls toward the ground.
                Vector3 fall = (Vector3.down - down) * (length * 0.45f);
                Spring.Follow(ref _middle, ref _middleSpeed, middle + fall * 0.3f, 3.1f, 0.42f, deltaTime);
                Spring.Follow(ref _tip, ref _tipSpeed, tip + fall, 2.0f, 0.34f, deltaTime);
                return (Limit(_middle - middle, most * 0.55f), Limit(_tip - tip, most));
            }

            /// <summary>Nearly free for small moves, and never past the limit.</summary>
            static Vector3 Limit(Vector3 offset, float most) => offset * (most / (most + offset.magnitude));
        }

        static readonly int HairMiddle = Shader.PropertyToID("_HairMiddle"), HairTip = Shader.PropertyToID("_HairTip");
        static readonly int CoatMiddle = Shader.PropertyToID("_CoatMiddle"), CoatTip = Shader.PropertyToID("_CoatTip");

        Strand _hair = new() { bone = Bone.Head, length = 0.22f, most = 0.13f };
        Strand _coat = new() { bone = Bone.Hips, length = 0.36f, most = 0.20f };

        Vector3 _hairMiddle, _coatMiddle;

        /// <summary>How far the tips are from where a stiff part would have them, in metres.</summary>
        public Vector3 HairOffset { get; private set; }
        public Vector3 CoatOffset { get; private set; }

        public void Step(Body body, float deltaTime, bool snap)
        {
            (_hairMiddle, HairOffset) = _hair.Step(body, deltaTime, snap);
            (_coatMiddle, CoatOffset) = _coat.Step(body, deltaTime, snap);
        }

        public void Write(MaterialPropertyBlock block)
        {
            block.SetVector(HairMiddle, _hairMiddle);
            block.SetVector(HairTip, HairOffset);
            block.SetVector(CoatMiddle, _coatMiddle);
            block.SetVector(CoatTip, CoatOffset);
        }
    }
}
