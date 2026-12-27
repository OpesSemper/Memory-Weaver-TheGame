using System.Collections.Generic;
using MemoryWeaver.Game;
using UnityEditor;
using UnityEngine;
using Joint = MemoryWeaver.Game.Joint;
using Pose = MemoryWeaver.Game.Pose;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Builds temporary characters and scenery from simple shapes until the Blender art arrives.</summary>
    sealed class StandInArt
    {
        const string Folder = "Assets/MemoryWeaver/Art/StandIn";

        readonly Dictionary<string, Material> _materials = new();
        readonly Dictionary<string, Mesh> _meshes = new();
        List<GameObject> _recording;

        public sealed class Look
        {
            public float Height = 1.72f, LegShare = 0.525f, ArmShare = 0.31f, Width = 1f, HeadSize = 0.27f, Hunch, Swing = 1f;
            public Color Skin, Hair, Coat, Trim, Legs, Boots;
            public bool Face = true, Coated = true;
            public int HairStyle;
            public bool Sword;
            /// <summary>Builds every body, face and hair option of the character creator, instead of one of each.</summary>
            public bool Modular;
        }

        public Material Toon(string name, Color color, float outline = 2f, Texture2D map = null, Color? emission = null)
        {
            if (_materials.TryGetValue(name, out var material)) return material;
            string path = $"{Folder}/M_{name}.mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("MemoryWeaver/Toon"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_OutlineWidth", outline);
            if (map) material.SetTexture("_BaseMap", map);
            if (emission.HasValue) material.SetColor("_EmissionColor", emission.Value);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return _materials[name] = material;
        }

        /// <summary>Tapered cylinder standing on its base. A zero top radius makes a cone.</summary>
        public Mesh Frustum(string name, float bottom, float top, float height, int sides = 16)
        {
            if (_meshes.TryGetValue(name, out var mesh)) return mesh;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            float slope = (bottom - top) / height;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var around = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var normal = new Vector3(around.x, slope, around.z).normalized;
                vertices.Add(around * bottom);
                vertices.Add(around * top + Vector3.up * height);
                normals.Add(normal);
                normals.Add(normal);
                if (i == sides) break;
                int v = i * 2;
                triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
            }
            AddCap(vertices, normals, triangles, bottom, 0, Vector3.down, sides);
            if (top > 0.001f) AddCap(vertices, normals, triangles, top, height, Vector3.up, sides);
            mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            string path = $"{Folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return _meshes[name] = mesh;
        }

        static void AddCap(List<Vector3> vertices, List<Vector3> normals, List<int> triangles, float radius, float y, Vector3 normal, int sides)
        {
            int centre = vertices.Count;
            vertices.Add(Vector3.up * y);
            normals.Add(normal);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                normals.Add(normal);
                if (i == sides) break;
                if (normal.y > 0) triangles.AddRange(new[] { centre, centre + i + 2, centre + i + 1 });
                else triangles.AddRange(new[] { centre, centre + i + 1, centre + i + 2 });
            }
        }

        public GameObject Part(PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 angles = default)
        {
            var part = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return Place(part, parent, position, scale, material, angles);
        }

        public GameObject Part(Mesh mesh, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 angles = default)
        {
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            return Place(part, parent, position, scale, material, angles);
        }

        GameObject Place(GameObject part, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 angles)
        {
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(angles);
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            _recording?.Add(part);
            return part;
        }

        /// <summary>Creates a character root with a Mover and a posed stand-in body.</summary>
        public Mover Character(string name, Look look)
        {
            var root = new GameObject(name) { layer = 2 };
            var controller = root.AddComponent<CharacterController>();
            controller.height = look.Height;
            controller.center = Vector3.up * (look.Height / 2 + 0.02f);
            controller.radius = 0.30f;
            controller.stepOffset = 0.25f;
            controller.skinWidth = 0.03f;
            var mover = root.AddComponent<Mover>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var figure = visual.gameObject.AddComponent<Figure>();
            float h = look.Height, leg = h * look.LegShare, w = look.Width, k = h / 1.72f;
            float thigh = leg * 0.49f, shin = leg * 0.51f, upper = h * look.ArmShare * 0.52f, fore = h * look.ArmShare * 0.48f;
            float neck = h - look.HeadSize - leg - 0.03f * k;           // neck height above the hips
            var joints = new Transform[Pose.JointCount];

            Transform Bone(Joint joint, Transform parent, Vector3 position)
            {
                var bone = new GameObject(joint.ToString()).transform;
                bone.SetParent(parent, false);
                bone.localPosition = position;
                joints[(int)joint] = bone;
                return bone;
            }

            var hips = Bone(Joint.Hips, visual, Vector3.up * leg);
            var chest = Bone(Joint.Chest, hips, Vector3.up * (neck * 0.35f));
            var head = Bone(Joint.Head, chest, Vector3.up * (neck * 0.65f));
            float shoulderY = neck * 0.65f - 0.075f * k;
            var armR = Bone(Joint.ArmR, chest, new Vector3(0.185f * k * w, shoulderY, 0));
            var foreR = Bone(Joint.ForeR, armR, Vector3.down * upper);
            var handR = Bone(Joint.HandR, foreR, Vector3.down * fore);
            var armL = Bone(Joint.ArmL, chest, new Vector3(-0.185f * k * w, shoulderY, 0));
            var foreL = Bone(Joint.ForeL, armL, Vector3.down * upper);
            var handL = Bone(Joint.HandL, foreL, Vector3.down * fore);
            var legR = Bone(Joint.LegR, hips, new Vector3(0.09f * k * w, 0, 0));
            var shinR = Bone(Joint.ShinR, legR, Vector3.down * thigh);
            var legL = Bone(Joint.LegL, hips, new Vector3(-0.09f * k * w, 0, 0));
            var shinL = Bone(Joint.ShinL, legL, Vector3.down * thigh);

            Material skin = Toon(name + "Skin", look.Skin), coat = Toon(name + "Coat", look.Coat), trim = Toon(name + "Trim", look.Trim);
            Material legs = Toon(name + "Legs", look.Legs), boots = Toon(name + "Boots", look.Boots);

            var skull = BuildSkull(head, look, skin);
            if (look.Modular)
            {
                var parts = new List<PartnerLook.Part>();
                void Option(string category, string mesh, System.Action build)
                {
                    _recording = new List<GameObject>();
                    build();
                    foreach (var item in _recording) item.name = mesh + " " + item.name;
                    parts.Add(new PartnerLook.Part { category = category, mesh = mesh, objects = _recording.ToArray() });
                    _recording = null;
                }
                Option(CharacterOptions.Body, "PC_Body_A", () => BuildBody(0.94f, "A"));
                Option(CharacterOptions.Body, "PC_Body_B", () => BuildBody(1.13f, "B"));
                Option(CharacterOptions.Face, "PC_Face_01", () => BuildFace(name, skull, look, sharp: true));
                Option(CharacterOptions.Face, "PC_Face_02", () => BuildFace(name, skull, look, sharp: false));
                foreach (var (mesh, style) in new[] { ("PC_Hair_01", 1), ("PC_Hair_02", 5), ("PC_Hair_03", 2), ("PC_Hair_04", 4) })
                    Option(CharacterOptions.Hair, mesh, () => BuildHair(name, skull, look, style));
                var tints = new List<PartnerLook.Tint>();
                foreach (var (slot, material) in new[]
                {
                    (PartnerLook.Slot.Skin, skin), (PartnerLook.Slot.Hair, Toon(name + "Hair", look.Hair)), (PartnerLook.Slot.Eye, Toon(name + "Iris", look.Trim)),
                    (PartnerLook.Slot.ClothMain, coat), (PartnerLook.Slot.ClothTrim, trim),
                    (PartnerLook.Slot.Fixed, legs), (PartnerLook.Slot.Fixed, boots),
                })
                    tints.Add(new PartnerLook.Tint { slot = slot, renderers = System.Array.FindAll(visual.GetComponentsInChildren<Renderer>(), r => r.sharedMaterial == material) });
                root.AddComponent<PartnerLook>().Bind(parts, tints);
            }
            else
            {
                BuildBody(w, "");
                if (look.Face)
                {
                    BuildFace(name, skull, look, sharp: false);
                    BuildHair(name, skull, look, look.HairStyle);
                }
            }

            void BuildBody(float girth, string tag)
            {
                // trunk
                Part(PrimitiveType.Sphere, hips, new Vector3(0, 0.02f, 0) * k, new Vector3(0.31f * girth, 0.22f, 0.23f * girth) * k, look.Coated ? coat : legs);
                Part(PrimitiveType.Sphere, hips, new Vector3(0, neck * 0.24f, 0), new Vector3(0.27f * girth * k, neck * 0.62f, 0.20f * girth * k), coat);
                Part(PrimitiveType.Sphere, chest, new Vector3(0, neck * 0.25f, 0), new Vector3(0.38f * girth * k, neck * 0.82f, 0.255f * girth * k), coat);
                Part(PrimitiveType.Capsule, chest, new Vector3(0, neck * 0.62f, 0), new Vector3(0.10f * k, 0.09f * k, 0.10f * k), skin);
                if (look.Coated)
                {
                    var skirt = Frustum(name + tag + "Skirt", 0.235f * girth * k, 0.145f * girth * k, leg * 0.46f, 20);
                    Part(skirt, hips, new Vector3(0, -leg * 0.40f, 0), new Vector3(1, 1, 0.82f), coat);
                    Part(Frustum(name + tag + "Hem", 0.242f * girth * k, 0.236f * girth * k, 0.035f * k, 20), hips, new Vector3(0, -leg * 0.41f, 0), new Vector3(1, 1, 0.82f), trim);
                    Part(Frustum(name + tag + "Belt", 0.158f * girth * k, 0.153f * girth * k, 0.05f * k, 20), hips, new Vector3(0, 0.055f * k, 0), new Vector3(1, 1, 0.80f), trim);
                    Part(Frustum(name + tag + "Collar", 0.10f * k, 0.078f * k, 0.07f * k, 16), chest, new Vector3(0, neck * 0.56f, 0), Vector3.one, trim);
                }

                // limbs
                foreach (var (arm, foreArm, hand) in new[] { (armR, foreR, handR), (armL, foreL, handL) })
                {
                    float side = arm == armR ? 1 : -1;
                    Part(PrimitiveType.Sphere, arm, Vector3.zero, Vector3.one * (0.125f * k * girth), coat);
                    Limb(arm, upper, 0.105f * k * girth, coat);
                    Limb(foreArm, fore, 0.085f * k * girth, coat);
                    if (look.Coated) Part(Frustum(name + tag + "Cuff", 0.052f * k * girth, 0.046f * k * girth, 0.05f * k, 14), foreArm, Vector3.down * (fore * 0.96f), Vector3.one, trim);
                    Part(PrimitiveType.Sphere, hand, new Vector3(0, -0.035f * k, 0), new Vector3(0.062f, 0.095f, 0.075f) * k, skin);
                    if (!look.Face)
                        for (int i = 0; i < 4; i++)
                            Part(Frustum("Claw", 0.013f, 0.002f, 0.17f, 8), hand, new Vector3(0, -0.07f, -0.036f + i * 0.024f), Vector3.one, skin, new Vector3(180 + (i - 1.5f) * 9, 0, side * 6));
                }
                foreach (var (thighBone, shinBone) in new[] { (legR, shinR), (legL, shinL) })
                {
                    Limb(thighBone, thigh, 0.145f * k * girth, legs);
                    Limb(shinBone, shin, 0.105f * k * girth, legs);
                    if (look.Face)
                        Part(Frustum(name + tag + "Boot", 0.060f * k * girth, 0.068f * k * girth, shin * 0.62f, 14), shinBone, Vector3.down * (shin * 0.95f), Vector3.one, boots);
                    Part(PrimitiveType.Sphere, shinBone, new Vector3(0, -shin + 0.04f * k, 0.045f * k), new Vector3(0.105f * girth, 0.085f, 0.25f) * k, boots);
                }
            }

            GameObject sword = null;
            Transform blade = handR;
            if (look.Sword)
            {
                sword = new GameObject("Sword");
                sword.transform.SetParent(handR, false);
                sword.transform.localPosition = new Vector3(0, -0.04f, 0);
                blade = new GameObject("Blade").transform;
                blade.SetParent(sword.transform, false);
                blade.localPosition = new Vector3(0, 0, 0.10f);
                Part(PrimitiveType.Cube, blade, new Vector3(0, 0, 0.44f), new Vector3(0.016f, 0.062f, 0.88f), Toon("Blade", Palette.Steel, 1.5f));
                Part(Frustum("BladeTip", 0.022f, 0.001f, 0.10f, 4), blade, new Vector3(0, 0, 0.88f), new Vector3(0.36f, 1, 1.4f), Toon("Blade", Palette.Steel), new Vector3(90, 0, 0));
                Part(PrimitiveType.Cube, sword.transform, new Vector3(0, 0, 0.09f), new Vector3(0.04f, 0.21f, 0.035f), Toon("Brass", Palette.Brass));
                Part(PrimitiveType.Capsule, sword.transform, new Vector3(0, 0, -0.02f), new Vector3(0.032f, 0.11f, 0.032f), Toon("Grip", Palette.Leather), new Vector3(90, 0, 0));
                Part(PrimitiveType.Sphere, sword.transform, new Vector3(0, 0, -0.14f), Vector3.one * 0.05f, Toon("Brass", Palette.Brass));
            }

            figure.Bind(joints, leg, 2.45f * leg, look.Swing, look.Hunch, visual.GetComponentsInChildren<Renderer>(), sword, blade);
            mover.Bind(visual, figure);
            return mover;

            void Limb(Transform bone, float length, float width, Material material) =>
                Part(PrimitiveType.Capsule, bone, Vector3.down * (length / 2), new Vector3(width, length / 2 + width * 0.28f, width), material);
        }

        Transform BuildSkull(Transform head, Look look, Material skin)
        {
            var skull = new GameObject("Skull").transform;
            skull.SetParent(head, false);
            skull.localPosition = new Vector3(0, look.HeadSize * 0.52f, 0.01f);
            skull.localScale = Vector3.one * look.HeadSize;
            Part(PrimitiveType.Sphere, skull, new Vector3(0, 0.04f, -0.02f), look.Face ? new Vector3(0.80f, 0.90f, 0.86f) : new Vector3(0.66f, 1.08f, 0.72f), skin);
            if (look.Face) Part(PrimitiveType.Sphere, skull, new Vector3(0, -0.20f, 0.07f), new Vector3(0.52f, 0.52f, 0.58f), skin);
            return skull;
        }

        /// <summary>Sharp eyes are lower and slanted; soft ones are round with raised brows.</summary>
        void BuildFace(string name, Transform skull, Look look, bool sharp)
        {
            Material ink = Toon("Ink", Palette.Ink, 0), white = Toon("EyeWhite", Palette.Cloud, 0), iris = Toon(name + "Iris", look.Trim, 0);
            float tall = sharp ? 0.76f : 1.04f, slant = sharp ? 11 : 2;
            foreach (float side in new[] { -1f, 1f })
            {
                var eye = new GameObject("Eye").transform;
                eye.SetParent(skull, false);
                eye.localPosition = new Vector3(side * 0.165f, -0.02f, 0.355f);
                eye.localRotation = Quaternion.Euler(0, side * 21, side * slant * 0.5f);
                Part(PrimitiveType.Sphere, eye, Vector3.zero, new Vector3(0.155f, 0.165f * tall, 0.05f), white);
                Part(PrimitiveType.Sphere, eye, new Vector3(0, -0.004f, 0.012f), new Vector3(0.095f, 0.150f * tall, 0.05f), iris);
                Part(PrimitiveType.Sphere, eye, new Vector3(0, -0.008f, 0.020f), new Vector3(0.048f, 0.080f * tall, 0.045f), ink);
                Part(PrimitiveType.Sphere, eye, new Vector3(-0.018f, 0.034f * tall, 0.040f), Vector3.one * 0.026f, white);
                Part(PrimitiveType.Capsule, eye, new Vector3(0, 0.082f * tall, 0.006f), new Vector3(0.026f, 0.092f, 0.045f), ink, new Vector3(0, 0, 90 - side * 7));
                Part(PrimitiveType.Capsule, eye, new Vector3(0, sharp ? 0.118f : 0.156f, 0.004f), new Vector3(sharp ? 0.022f : 0.016f, 0.072f, 0.03f), Toon(name + "Hair", look.Hair), new Vector3(0, 0, 90 + side * (sharp ? 7 : -7)));
            }
            Part(PrimitiveType.Capsule, skull, new Vector3(0, -0.285f, 0.345f), new Vector3(0.012f, 0.042f, 0.012f), ink, new Vector3(0, 0, 90));
        }

        /// <summary>1 short and messy, 2 long and tied back, 3 short with a beard, 4 short waves, 5 bob to the shoulder.</summary>
        void BuildHair(string name, Transform skull, Look look, int style)
        {
            Material hair = Toon(name + "Hair", look.Hair);
            Part(PrimitiveType.Sphere, skull, new Vector3(0, 0.13f, -0.075f), new Vector3(0.93f, 0.90f, 0.93f), hair);
            var lockMesh = Frustum("Lock", 0.5f, 0.02f, 1f, 7);
            var random = new System.Random(style);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            void Lock(float azimuth, float elevation, float length, float width, float droop)
            {
                var outward = Quaternion.Euler(0, azimuth, 0) * Quaternion.Euler(-elevation, 0, 0) * Vector3.forward;
                var from = new Vector3(0, 0.12f, -0.05f) + Vector3.Scale(outward, new Vector3(0.40f, 0.40f, 0.41f));
                var direction = (outward + Vector3.down * droop).normalized;
                var piece = Part(lockMesh, skull, from, new Vector3(width, length, width * 0.55f), hair);
                piece.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(direction, Quaternion.Euler(0, azimuth, 0) * Vector3.right), direction);
            }
            bool isBob = style == 5;
            for (int i = 0; i < 11; i++) Lock(30 + i * 30 + R(-8, 8), R(-22, -5), isBob ? R(0.74f, 0.84f) : R(0.30f, 0.44f), isBob ? 0.32f : 0.26f, isBob ? 5f : style == 1 ? 0.7f : 1.6f);
            for (int i = 0; i < 9; i++) Lock(i * 40 + R(-9, 9), R(35, 58), R(0.26f, 0.38f), 0.28f, style == 1 ? 0.1f : isBob ? 2f : 0.8f);
            for (int i = 0; i < 6; i++) Lock(-50 + i * 20, 38, style == 3 ? 0.16f : R(0.20f, 0.29f), 0.18f, 1.7f);
            if (style == 2)
            {
                Part(PrimitiveType.Sphere, skull, new Vector3(0, 0.02f, -0.56f), Vector3.one * 0.17f, Toon(name + "Trim", look.Trim));
                for (int i = 0; i < 3; i++) Lock(172 + i * 8, -14, 1.35f - i * 0.12f, 0.24f, 2.6f);
            }
            if (style == 3)
                for (int i = 0; i < 7; i++)
                    Part(lockMesh, skull, Quaternion.Euler(0, -66 + i * 22, 0) * new Vector3(0, -0.30f, 0.27f), new Vector3(0.17f, 0.18f, 0.12f), hair, new Vector3(168, -66 + i * 22, 0));
        }
    }
}
