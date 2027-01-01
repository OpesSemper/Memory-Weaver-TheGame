using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MemoryWeaver.Game
{
    public enum Bone
    {
        Hips, Spine, Chest, Neck, Head,
        UpperArmR, ForearmR, HandR, UpperArmL, ForearmL, HandL,
        ThighR, ShinR, FootR, ThighL, ShinL, FootL,
        // Only in bodies with shoulders and muscles.
        ClavicleR, ScapulaR, DeltoidR, UpperArmRollR, ClavicleL, ScapulaL, DeltoidL, UpperArmRollL,
        PectoralR, LatissimusR, TrapeziusR, DeltoidMuscleR, BicepsR, TricepsR, ForearmOutR, ForearmInR, AbdominalR, GluteR, QuadR, HamstringR, CalfR,
        PectoralL, LatissimusL, TrapeziusL, DeltoidMuscleL, BicepsL, TricepsL, ForearmOutL, ForearmInL, AbdominalL, GluteL, QuadL, HamstringL, CalfL,
        // Only in bodies whose elbows and knees keep their thickness when they bend.
        ElbowR, KneeR, ElbowL, KneeL,
    }

    /// <summary>
    /// The skeleton of a Blender character. Turns the thirteen joints of a <see cref="Pose"/> into its bones: the spine and
    /// neck share the bend of their neighbours, each leg reaches for the place of its foot, <see cref="Flesh"/> adds
    /// the shoulders and muscles, and each <see cref="Hinge"/> takes half the bend of its elbow or knee.
    /// </summary>
    public sealed class Body : MonoBehaviour
    {
        public static readonly int BoneCount = Enum.GetValues(typeof(Bone)).Length;
        /// <summary>The bones that every body has are the first ones.</summary>
        public const int CoreBones = (int)Bone.FootL + 1;

        [Tooltip("In the order of Bone.")]
        [SerializeField] Transform[] bones;
        [Tooltip("Rotation of each bone when every joint of the pose is zero, relative to this object.")]
        [SerializeField] Quaternion[] rest;
        [SerializeField] Vector3 hipsHome;
        [Tooltip("Height of the ankle and of the kneeling knee above the floor.")]
        [SerializeField] float footHeight = 0.10f, kneeHeight = 0.065f;
        [SerializeField] Renderer[] renderers;
        [SerializeField] GameObject weapon, mark;
        [SerializeField] Flesh flesh = new();
        [SerializeField] Hinge[] hinges = Array.Empty<Hinge>();

        /// <summary>A bone at an elbow or a knee that turns half as far as the limb below it, so the skin does not fold flat.</summary>
        [Serializable]
        public struct Hinge
        {
            public Bone bone, upper, lower;
            [Tooltip("Rotation of the bone in the model at rest, in the axes of its neighbours.")]
            public Quaternion fromUpper, fromLower;
        }

        public Transform this[Bone bone] => bones[(int)bone];
        /// <summary>How a bone is turned from its place in the resting body, in the world.</summary>
        public Quaternion Facing(Bone bone) => this[bone].rotation * Quaternion.Inverse(rest[(int)bone]);
        public float LegLength => hipsHome.y;
        public Renderer[] Renderers => renderers;
        /// <summary>Hair and cloth. Only their meshes say how far each point may move; the graphics card would read other numbers for the rest.</summary>
        public SkinnedMeshRenderer[] Swaying => _swaying ??= GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(part => part.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord3)).ToArray();
        SkinnedMeshRenderer[] _swaying;
        public GameObject Weapon => weapon;
        public Flesh Flesh => flesh;
        /// <summary>A part that a wound or a cut adds. Most bodies have none.</summary>
        public GameObject Mark => mark;

        public void Bind(Transform[] skeleton, Quaternion[] restRotations, Vector3 hips, float foot, float knee, Renderer[] parts, GameObject heldWeapon,
            GameObject lastingMark, Flesh shouldersAndMuscles, Hinge[] elbowsAndKnees)
        {
            bones = skeleton;
            rest = restRotations;
            hipsHome = hips;
            footHeight = foot;
            kneeHeight = knee;
            renderers = parts;
            weapon = heldWeapon;
            mark = lastingMark;
            flesh = shouldersAndMuscles;
            hinges = elbowsAndKnees;
        }

        /// <summary>One leg at rest: from the hips to its joint, the thigh and the shin, relative to this object.</summary>
        struct Leg
        {
            public Vector3 joint, thigh, shin;
        }

        /// <summary>Where a foot goes. Knee is the way the knee points.</summary>
        public struct FootTarget
        {
            public Vector3 ankle, knee;
            public Quaternion facing;
        }

        Leg[] _legs;

        public float AnkleHeight => footHeight;
        public Vector3 HipsHome => hipsHome;

        /// <summary>Half the distance between the hip joints.</summary>
        public float HalfWidth => Mathf.Abs(Legs[0].joint.x);

        Leg[] Legs
        {
            get
            {
                if (_legs != null) return _legs;
                for (int i = 0; i < CoreBones; i++) bones[i].rotation = transform.rotation * rest[i];
                Vector3 At(Bone bone) => transform.InverseTransformPoint(this[bone].position);
                Leg Measure(Bone thigh, Bone shin, Bone foot) =>
                    new() { joint = At(thigh) - At(Bone.Hips), thigh = At(shin) - At(thigh), shin = At(foot) - At(shin) };
                return _legs = new[] { Measure(Bone.ThighR, Bone.ShinR, Bone.FootR), Measure(Bone.ThighL, Bone.ShinL, Bone.FootL) };
            }
        }

        /// <summary>Where a pose, given by joint angles, puts its ankle. Side 0 is the right leg.</summary>
        public (Vector3 ankle, Vector3 knee) Trace(int side, Quaternion[] facing, Vector3 hips)
        {
            var leg = Legs[side];
            Quaternion thigh = facing[(int)(side == 0 ? Joint.LegR : Joint.LegL)], shin = facing[(int)(side == 0 ? Joint.ShinR : Joint.ShinL)];
            Vector3 knee = hips + facing[(int)Joint.Hips] * leg.joint + thigh * leg.thigh;
            return (knee + shin * leg.shin, knee);
        }

        /// <summary>The lowest point of both legs above the floor, when the hips are at a given place.</summary>
        public float Clearance(Quaternion[] facing, Vector3 hips)
        {
            float low = float.MaxValue;
            for (int side = 0; side < 2; side++)
            {
                var (ankle, knee) = Trace(side, facing, hips);
                low = Mathf.Min(low, Mathf.Min(ankle.y - footHeight, knee.y - kneeHeight));
            }
            return low;
        }

        /// <summary>How high the hips can be before a leg is too short for its foot.</summary>
        public float HighestHips(int side, Quaternion hipsFacing, Vector3 hips, Vector3 ankle)
        {
            var leg = Legs[side];
            Vector3 joint = hips + hipsFacing * leg.joint;
            float reach = (leg.thigh.magnitude + leg.shin.magnitude) * 0.995f;
            float flat = new Vector2(ankle.x - joint.x, ankle.z - joint.z).magnitude;
            return ankle.y + Mathf.Sqrt(Mathf.Max(0.01f, reach * reach - flat * flat)) - (joint.y - hips.y);
        }

        /// <param name="facing">Rotation of every <see cref="Joint"/> relative to this object. The legs only use it for the hips.</param>
        /// <param name="hips">Position of the hips relative to this object.</param>
        /// <param name="tip">Degrees that the pelvis tips forward under the spine: see <see cref="PelvisTip"/>.</param>
        public void Apply(Quaternion[] facing, Vector3 hips, in FootTarget right, in FootTarget left, float tip = 0)
        {
            var legs = Legs;
            Quaternion F(Joint joint) => facing[(int)joint];
            this[Bone.Hips].position = transform.TransformPoint(hips);
            Quaternion pelvis = F(Joint.Hips) * Quaternion.AngleAxis(tip, Vector3.right);
            Turn(Bone.Hips, pelvis);
            Turn(Bone.Spine, Quaternion.Slerp(pelvis, F(Joint.Chest), 0.5f));
            Turn(Bone.Chest, F(Joint.Chest));
            Turn(Bone.Neck, Quaternion.Slerp(F(Joint.Chest), F(Joint.Head), 0.5f));
            Turn(Bone.Head, F(Joint.Head));
            if (flesh.HasShoulders)
            {
                Shoulder(0, Bone.ClavicleR, F(Joint.Chest), F(Joint.ArmR));
                Shoulder(1, Bone.ClavicleL, F(Joint.Chest), F(Joint.ArmL));
            }
            Turn(Bone.UpperArmR, F(Joint.ArmR));
            Turn(Bone.ForearmR, F(Joint.ForeR));
            Turn(Bone.HandR, F(Joint.HandR));
            Turn(Bone.UpperArmL, F(Joint.ArmL));
            Turn(Bone.ForearmL, F(Joint.ForeL));
            Turn(Bone.HandL, F(Joint.HandL));
            Reach(Bone.ThighR, Bone.ShinR, Bone.FootR, legs[0], hips + pelvis * legs[0].joint, right);
            Reach(Bone.ThighL, Bone.ShinL, Bone.FootL, legs[1], hips + pelvis * legs[1].joint, left);
            foreach (var hinge in hinges)
                this[hinge.bone].rotation = Quaternion.Slerp(this[hinge.upper].rotation * hinge.fromUpper, this[hinge.lower].rotation * hinge.fromLower, 0.5f);
            flesh.Move(bones);
        }

        /// <summary>Turns the collar bone, the shoulder blade and the flesh around the joint, which follow each other in <see cref="Bone"/>.</summary>
        void Shoulder(int side, Bone first, Quaternion chest, Quaternion arm)
        {
            var (collar, blade, over, along) = flesh.Follow(side, chest, arm);
            Turn(first, collar);
            Turn(first + 1, blade);
            Turn(first + 2, over);
            Turn(first + 3, along);
        }

        /// <summary>A hip lets the thigh go only a little way back. For the rest of a long step the pelvis tips forward.</summary>
        public float PelvisTip(Quaternion[] facing, Vector3 hips, in FootTarget right, in FootTarget left)
        {
            if (!flesh.HasShoulders) return 0;
            Quaternion pelvis = facing[(int)Joint.Hips];
            float Back(in Leg leg, in FootTarget target)
            {
                Vector3 thigh = Quaternion.Inverse(pelvis) * Bend(leg, hips + pelvis * leg.joint, target).upper;
                return Mathf.Atan2(-thigh.z, -thigh.y) * Mathf.Rad2Deg;
            }
            return Mathf.Clamp(Mathf.Max(Back(Legs[0], right), Back(Legs[1], left)) - Girdle.HipExtension, 0, Girdle.PelvisTip);
        }

        void Reach(Bone thigh, Bone shin, Bone foot, in Leg leg, Vector3 joint, in FootTarget target)
        {
            var (upper, lower, ahead) = Bend(leg, joint, target);
            Turn(thigh, Along(leg.thigh, upper, ahead));
            Turn(shin, Along(leg.shin, lower, ahead));
            Turn(foot, target.facing);
        }

        /// <summary>Directions of the thigh and the shin of a leg that reaches its foot.</summary>
        static (Vector3 upper, Vector3 lower, Vector3 ahead) Bend(in Leg leg, Vector3 joint, in FootTarget target)
        {
            float a = leg.thigh.magnitude, b = leg.shin.magnitude;
            Vector3 way = target.ankle - joint;
            float far = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.05f, (a + b) * 0.999f);
            way.Normalize();
            Vector3 ahead = Vector3.ProjectOnPlane(target.knee, way).normalized;
            float cos = Mathf.Clamp((a * a + far * far - b * b) / (2 * a * far), -1, 1);
            Vector3 upper = way * cos + ahead * Mathf.Sqrt(1 - cos * cos);
            return (upper, (way * far - upper * a) / b, ahead);
        }

        /// <summary>Turns a limb from its direction at rest to a new one, with its front toward the knee.</summary>
        static Quaternion Along(Vector3 rest, Vector3 direction, Vector3 ahead) =>
            Quaternion.LookRotation(direction, ahead) * Quaternion.Inverse(Quaternion.LookRotation(rest, Vector3.forward));

        void Turn(Bone bone, Quaternion facing) => this[bone].rotation = transform.rotation * facing * rest[(int)bone];
    }
}
