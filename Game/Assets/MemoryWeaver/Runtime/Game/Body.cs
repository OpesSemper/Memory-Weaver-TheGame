using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum Bone
    {
        Hips, Spine, Chest, Neck, Head,
        UpperArmR, ForearmR, HandR, UpperArmL, ForearmL, HandL,
        ThighR, ShinR, FootR, ThighL, ShinL, FootL,
    }

    /// <summary>
    /// The skeleton of a Blender character. Turns the thirteen joints of a <see cref="Pose"/> into seventeen bones:
    /// the spine and neck share the bend of their neighbours, and the feet stay flat and on the floor.
    /// The same steps are in Tools/Blender/anime/motion.py, so a pose looks alike in both places.
    /// </summary>
    public sealed class Body : MonoBehaviour
    {
        public static readonly int BoneCount = Enum.GetValues(typeof(Bone)).Length;

        const float ToesDown = 62, FullLift = 0.40f;

        [Tooltip("In the order of Bone.")]
        [SerializeField] Transform[] bones;
        [Tooltip("Rotation of each bone when every joint of the pose is zero, relative to this object.")]
        [SerializeField] Quaternion[] rest;
        [SerializeField] Vector3 hipsHome;
        [Tooltip("Height of the ankle and of the kneeling knee above the floor.")]
        [SerializeField] float footHeight = 0.10f, kneeHeight = 0.065f;
        [SerializeField] Renderer[] renderers;
        [SerializeField] GameObject weapon, mark;

        public Transform this[Bone bone] => bones[(int)bone];
        public float LegLength => hipsHome.y;
        public Renderer[] Renderers => renderers;
        public GameObject Weapon => weapon;
        /// <summary>A part that a wound or a cut adds. Most bodies have none.</summary>
        public GameObject Mark => mark;

        public void Bind(Transform[] skeleton, Quaternion[] restRotations, Vector3 hips, float foot, float knee, Renderer[] parts, GameObject heldWeapon,
            GameObject lastingMark)
        {
            bones = skeleton;
            rest = restRotations;
            hipsHome = hips;
            footHeight = foot;
            kneeHeight = knee;
            renderers = parts;
            weapon = heldWeapon;
            mark = lastingMark;
        }

        /// <param name="facing">Rotation of every <see cref="Joint"/> relative to this object.</param>
        /// <param name="hipOffset">In leg lengths.</param>
        /// <param name="sink">How far, in leg lengths, the hips may sink to reach the floor. Past it both feet leave
        /// the ground, which is the airborne part of a run.</param>
        public void Apply(Quaternion[] facing, Vector3 hipOffset, float sink)
        {
            Quaternion F(Joint joint) => facing[(int)joint];
            this[Bone.Hips].position = transform.TransformPoint(hipsHome + hipOffset * LegLength);
            Turn(Bone.Hips, F(Joint.Hips));
            Turn(Bone.Spine, Quaternion.Slerp(F(Joint.Hips), F(Joint.Chest), 0.5f));
            Turn(Bone.Chest, F(Joint.Chest));
            Turn(Bone.Neck, Quaternion.Slerp(F(Joint.Chest), F(Joint.Head), 0.5f));
            Turn(Bone.Head, F(Joint.Head));
            Turn(Bone.UpperArmR, F(Joint.ArmR));
            Turn(Bone.ForearmR, F(Joint.ForeR));
            Turn(Bone.HandR, F(Joint.HandR));
            Turn(Bone.UpperArmL, F(Joint.ArmL));
            Turn(Bone.ForearmL, F(Joint.ForeL));
            Turn(Bone.HandL, F(Joint.HandL));
            Turn(Bone.ThighR, F(Joint.LegR));
            Turn(Bone.ShinR, F(Joint.ShinR));
            Turn(Bone.ThighL, F(Joint.LegL));
            Turn(Bone.ShinL, F(Joint.ShinL));

            float low = Mathf.Min(
                Mathf.Min(Height(Bone.FootR) - footHeight, Height(Bone.FootL) - footHeight),
                Mathf.Min(Height(Bone.ShinR) - kneeHeight, Height(Bone.ShinL) - kneeHeight));
            low = Mathf.Min(low, (hipOffset.y + sink) * LegLength);
            this[Bone.Hips].position -= transform.up * low;
            Plant(Bone.FootR, F(Joint.ShinR));
            Plant(Bone.FootL, F(Joint.ShinL));
        }

        void Turn(Bone bone, Quaternion facing) => this[bone].rotation = transform.rotation * facing * rest[(int)bone];

        float Height(Bone bone) => transform.InverseTransformPoint(this[bone].position).y;

        /// <summary>A foot on the floor is flat; the toes trail when it is lifted.</summary>
        void Plant(Bone foot, Quaternion shin)
        {
            Vector3 ahead = shin * Vector3.forward;
            float yaw = new Vector2(ahead.x, ahead.z).magnitude > 0.25f ? Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg : 0;
            float down = ToesDown * Mathf.SmoothStep(0, 1, (Height(foot) - footHeight) / FullLift);
            Turn(foot, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(down, 0, 0));
        }
    }
}
