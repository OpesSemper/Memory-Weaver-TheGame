using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// The shoulders and muscles of a <see cref="Body"/>. A muscle is a string from bone to bone. When the joints under
    /// it move, its belly gets shorter and thicker or longer and thinner, and its volume stays the same. The strings
    /// come from Tools/Blender/anime/muscles.py through export_muscles.py.
    /// </summary>
    [Serializable]
    public sealed class Flesh
    {
        /// <summary>Past these a belly would fold or tear.</summary>
        public const float Shortest = 0.62f, Longest = 1.45f;

        /// <summary>One arm at rest. Hung is the turn that lets it hang down, which every pose starts from.</summary>
        [Serializable]
        public struct Shoulder
        {
            public Vector3 rest;
            public Quaternion hung;
        }

        /// <summary>A place fixed to a bone, in the axes of that bone.</summary>
        [Serializable]
        public struct Point
        {
            public Bone bone;
            public Vector3 place;
        }

        /// <summary>One muscle. The tendons at its ends keep their length.</summary>
        [Serializable]
        public struct Belly
        {
            public Point[] points;
            public float startTendon, endTendon, volume;
            [Tooltip("Length without the tendons.")]
            public float rest;
        }

        /// <summary>The bellies that move one muscle bone. The bone lies along the first of them.</summary>
        [Serializable]
        public struct Group
        {
            public Bone bone, host;
            public Belly[] bellies;
            [Tooltip("The way it thickens, in the axes of the host.")]
            public Vector3 outward;
            [Tooltip("From the axes of the belly to those of the bone.")]
            public Quaternion fit;
            public float length;
        }

        [Tooltip("Right, then left. Empty for a body whose arms hang straight from the chest.")]
        [SerializeField] Shoulder[] shoulders = Array.Empty<Shoulder>();
        [SerializeField] Group[] groups = Array.Empty<Group>();

        [NonSerialized] readonly Vector3[] _path = new Vector3[8];
        [NonSerialized] readonly Vector3[] _at = new Vector3[Body.BoneCount];
        [NonSerialized] readonly Quaternion[] _turn = new Quaternion[Body.BoneCount];

        public Flesh()
        {
        }

        public Flesh(Shoulder[] arms, Group[] muscles) => (shoulders, groups) = (arms, muscles);

        public bool HasShoulders => shoulders.Length > 0;
        public Group[] Groups => groups;

        /// <summary>Turns, relative to the body, of the four bones between the chest and the arm.</summary>
        /// <param name="side">0 is the right arm.</param>
        /// <param name="arm">The way the upper arm faces in the pose, relative to the body.</param>
        public (Quaternion collar, Quaternion blade, Quaternion over, Quaternion along) Follow(int side, Quaternion chest, Quaternion arm)
        {
            var shoulder = shoulders[side];
            Quaternion turn = Quaternion.Inverse(chest) * arm * shoulder.hung;
            Vector3 rest = shoulder.rest;
            if (side == 0) (turn, rest) = (Girdle.Mirror(turn), Girdle.Mirror(rest));
            var (collar, blade) = Girdle.Follow(turn * rest);
            var (over, along) = Girdle.Carry(rest, blade, turn);
            Quaternion Side(Quaternion q) => chest * (side == 0 ? Girdle.Mirror(q) : q);
            return (Side(collar), Side(blade), Side(over), Side(along));
        }

        /// <summary>Length of the bellies of a group against rest, the bigger ones counting more.</summary>
        public float Stretch(int group)
        {
            float sum = 0, all = 0;
            foreach (var belly in groups[group].bellies)
            {
                sum += Mathf.Clamp(Length(belly) / belly.rest, Shortest, Longest) * belly.volume;
                all += belly.volume;
            }
            return sum / all;
        }

        /// <summary>Places every muscle bone. The other bones must be in the pose already.</summary>
        public void Move(Transform[] bones)
        {
            if (groups.Length == 0) return;
            Read(bones);
            for (int g = 0; g < groups.Length; g++)
            {
                ref var group = ref groups[g];
                float stretch = Stretch(g);
                var (head, tail) = Ends(group.bellies[0]);
                Vector3 along = tail - head;
                float longer = Mathf.Clamp(along.magnitude / group.length, Shortest, Longest);
                along.Normalize();
                Vector3 outward = Vector3.ProjectOnPlane(_turn[(int)group.host] * group.outward, along);
                var bone = bones[(int)group.bone];
                bone.SetPositionAndRotation((head + tail) / 2 - along * (group.length * longer / 2), Quaternion.LookRotation(outward, along) * group.fit);
                bone.localScale = new Vector3(1, longer, 1 / stretch);
            }
        }

        /// <summary>Takes the present pose as the one the muscles rest in. Call it once, on the resting skeleton.</summary>
        public void Rest(Transform[] bones)
        {
            Read(bones);
            for (int g = 0; g < groups.Length; g++)
            {
                ref var group = ref groups[g];
                var (head, tail) = Ends(group.bellies[0]);
                Vector3 along = (tail - head).normalized, outward = Vector3.ProjectOnPlane(_turn[(int)group.host] * group.outward, along);
                group.length = (tail - head).magnitude;
                group.fit = Quaternion.Inverse(Quaternion.LookRotation(outward, along)) * bones[(int)group.bone].rotation;
                for (int b = 0; b < group.bellies.Length; b++) group.bellies[b].rest = Length(group.bellies[b]);
            }
        }

        void Read(Transform[] bones)
        {
            for (int i = 0; i < bones.Length; i++)
                if (bones[i]) bones[i].GetPositionAndRotation(out _at[i], out _turn[i]);
        }

        /// <summary>Fills in the way of the string and returns its whole length.</summary>
        float Trace(in Belly belly)
        {
            float length = 0;
            for (int i = 0; i < belly.points.Length; i++)
            {
                var point = belly.points[i];
                _path[i] = _at[(int)point.bone] + _turn[(int)point.bone] * point.place;
                if (i > 0) length += Vector3.Distance(_path[i - 1], _path[i]);
            }
            return length;
        }

        float Length(in Belly belly) => Trace(belly) - belly.startTendon - belly.endTendon;

        (Vector3 head, Vector3 tail) Ends(in Belly belly)
        {
            float length = Trace(belly);
            return (Along(belly.startTendon, belly.points.Length), Along(length - belly.endTendon, belly.points.Length));
        }

        Vector3 Along(float distance, int count)
        {
            for (int i = 1; ; i++)
            {
                float step = Vector3.Distance(_path[i - 1], _path[i]);
                if (distance <= step || i == count - 1) return Vector3.Lerp(_path[i - 1], _path[i], distance / step);
                distance -= step;
            }
        }
    }
}
