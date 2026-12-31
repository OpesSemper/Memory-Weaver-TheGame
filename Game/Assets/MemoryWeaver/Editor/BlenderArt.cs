using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MemoryWeaver.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Fits the models from Tools/Blender/anime to the game: skeletons for <see cref="Body"/> and materials by name.</summary>
    sealed class BlenderArt
    {
        const string Characters = "Assets/MemoryWeaver/Art/Characters/", Granary = "Assets/MemoryWeaver/Art/Granary/";
        const string Village = "Assets/MemoryWeaver/Art/Village/";
        const string Textures = "Assets/MemoryWeaver/Art/Textures/", Materials = "Assets/MemoryWeaver/Art/Materials";
        /// <summary>The enemy stays on the developer's machine, like the story. The scene holds a stand-in for it.</summary>
        const string LocalEnemy = "Assets/Local/Art/CH_Enemy.fbx", LocalMaterials = "Assets/Local/Art", LocalPrefab = "Assets/Local/Resources/" + EnemyResource + ".prefab";
        public const string EnemyResource = "DemoArt/Enemy";
        const string LocalCreature = "Assets/Local/Art/CR_Creature.fbx", LocalCreaturePrefab = "Assets/Local/Resources/" + CreatureResource + ".prefab";
        public const string CreatureResource = "DemoArt/Creature";

        // Where the sword sits in the hand: see Tools/Blender/anime/README.md.
        static readonly Vector3 GripPosition = new(-0.0306f, 0.0577f, -0.0035f);
        static readonly Quaternion GripRotation = new(-0.9953f, -0.0233f, -0.0937f, 0.0110f);

        static readonly Color SkinShade = Rgb(207, 181, 176), HairShade = Rgb(178, 173, 189), ClothShade = Rgb(178, 171, 189);

        readonly ToonArt _toon = new(Materials);
        readonly Dictionary<string, Material> _lit = new();

        static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ".png");

        // -------------------------------------------------------- characters

        public Mover Partner(string name)
        {
            var mover = Character(name, 1.72f, Characters + "PC_Partner.fbx", new Fit { Foot = 0.1002f, Knee = 0.0651f, Sword = true });
            Paint(mover.Figure.Body, (part, slot) => PeopleMaterial(name, part, slot, Color.white));
            mover.gameObject.AddComponent<PartnerLook>().Bind(PartnerParts(mover.Figure.Body), PartnerTints(mover.Figure.Body));
            return mover;
        }

        public Mover Eren(string name)
        {
            var mover = Character(name, 1.53f, Characters + "CH_Eren.fbx", new Fit { Foot = 0.10f, Knee = 0.055f });
            Paint(mover.Figure.Body, (_, slot) => ErenMaterial(slot["Eren_".Length..]));
            return mover;
        }

        public Mover Villager(string name)
        {
            var mover = Character(name, 1.76f, Characters + "CH_Villager.fbx", new Fit { Foot = 0.1025f, Knee = 0.0666f });
            Paint(mover.Figure.Body, (part, slot) => PeopleMaterial(name, part, slot, slot switch
            {
                "Skin" => Rgb(232, 190, 158), "Hair" => Rgb(104, 70, 48), "Eye" => Rgb(122, 88, 58),
                "ClothMain" => Rgb(112, 112, 74), "ClothTrim" => Rgb(142, 82, 56), _ => Color.white,
            }));
            return mover;
        }

        public Mover Enemy(string name)
        {
            var mover = Character(name, 1.98f, Characters + "CH_Villager.fbx", new Fit { Foot = 0.1025f, Knee = 0.0666f, Swing = 0.5f });
            var dark = _toon.Toon("EnemyStandIn", Palette.Indigo);
            Paint(mover.Figure.Body, (_, _) => dark);
            HideShadow(mover.Figure.Body);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LocalEnemy)) SaveLocalEnemy();
            mover.Figure.UseLocalBody(EnemyResource);
            return mover;
        }

        void SaveLocalEnemy()
        {
            var body = Skeleton(LocalEnemy, null, new Fit { Foot = 0.085f, Knee = 0.05f, ArmsDown = 0.6f }, "_Cut");
            var local = new ToonArt(LocalMaterials);
            Paint(body, (_, slot) => slot switch
            {
                "Cut" => local.Toon("EnemyCut", Rgb(22, 20, 30), 0),
                "Threads" => local.Toon("EnemyThreads", Color.white, 0, emission: Rgb(250, 251, 255)),
                _ => local.Toon("EnemyBody", Rgb(246, 247, 250), 2.2f, shade: Rgb(201, 207, 224)),
            });
            HideShadow(body);
            body.Mark.SetActive(false);
            ToonArt.EnsureFolder(LocalPrefab[..LocalPrefab.LastIndexOf('/')]);
            PrefabUtility.SaveAsPrefabAsset(body.gameObject, LocalPrefab);
            UnityEngine.Object.DestroyImmediate(body.gameObject);
        }

        /// <summary>A four-legged creature. The scene holds a few simple shapes, and its own body stays on the developer's machine.</summary>
        public CreatureController Creature(string name)
        {
            var root = new GameObject(name) { layer = Layers.People };
            var controller = root.AddComponent<CharacterController>();
            controller.height = 1.1f;
            controller.center = Vector3.up * 0.57f;
            controller.radius = 0.45f;
            controller.stepOffset = 0.1f;
            controller.skinWidth = 0.03f;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            root.AddComponent<Mover>().Bind(visual, null);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LocalCreature)) SaveLocalCreature();
            var creature = root.AddComponent<CreatureController>();
            creature.Bind(CreatureStandIn(visual), CreatureResource);
            return creature;
        }

        CreatureBody CreatureStandIn(Transform parent)
        {
            var body = new GameObject("Stand-in", typeof(Animator)).AddComponent<CreatureBody>();
            body.transform.SetParent(parent, false);
            var dark = _toon.Toon("EnemyStandIn", Palette.Indigo);
            Transform Shape(PrimitiveType type, Vector3 at, Vector3 size, float pitch = 0)
            {
                var shape = GameObject.CreatePrimitive(type);
                UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
                shape.transform.SetParent(body.transform, false);
                shape.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(pitch, 0, 0));
                shape.transform.localScale = size;
                shape.GetComponent<Renderer>().sharedMaterial = dark;
                return shape.transform;
            }
            Shape(PrimitiveType.Capsule, new Vector3(0, 0.78f, 0.05f), new Vector3(0.36f, 0.6f, 0.4f), 90);
            foreach (float x in new[] { -0.12f, 0.12f })
                foreach (float z in new[] { -0.4f, 0.42f }) Shape(PrimitiveType.Capsule, new Vector3(x, 0.36f, z), new Vector3(0.12f, 0.36f, 0.12f));
            var head = Shape(PrimitiveType.Sphere, new Vector3(0, 0.98f, 0.88f), new Vector3(0.22f, 0.22f, 0.42f));
            body.Bind(Array.Empty<AnimationClip>(), body.GetComponentsInChildren<Renderer>(), head);
            return body;
        }

        void SaveLocalCreature()
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LocalCreature));
            var clips = AssetDatabase.LoadAllAssetsAtPath(LocalCreature).OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__preview__")).ToArray();
            var inOrder = Enum.GetNames(typeof(CreatureClip))
                .Select(wanted => Array.Find(clips, clip => clip.name == wanted) ?? throw new InvalidOperationException($"{LocalCreature} has no clip {wanted}")).ToArray();
            var local = new ToonArt(LocalMaterials);
            var parts = model.GetComponentsInChildren<Renderer>();
            foreach (var part in parts)
            {
                part.sharedMaterials = part.sharedMaterials.Select(m => CreatureMaterial(local, m.name["M_".Length..])).ToArray();
                if (part is not SkinnedMeshRenderer skin) continue;
                // A pounce carries the body out of the box of its rest pose, and it would be culled at the edge of the screen.
                var bounds = skin.localBounds;
                bounds.Expand(4);
                skin.localBounds = bounds;
            }
            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var mouth = model.GetComponentsInChildren<Transform>().First(bone => bone.name == "Jaw");
            model.AddComponent<CreatureBody>().Bind(inOrder, parts, mouth);
            ToonArt.EnsureFolder(LocalCreaturePrefab[..LocalCreaturePrefab.LastIndexOf('/')]);
            PrefabUtility.SaveAsPrefabAsset(model, LocalCreaturePrefab);
            UnityEngine.Object.DestroyImmediate(model);
        }

        static Material CreatureMaterial(ToonArt local, string slot) => slot switch
        {
            "Fur" => local.Toon("CreatureFur", Rgb(74, 86, 112), 2, shade: Rgb(151, 148, 178)),
            "Under" => local.Toon("CreatureUnder", Rgb(168, 172, 184), 2, shade: Rgb(170, 172, 197)),
            "Dark" => local.Toon("CreatureDark", Rgb(40, 42, 56), 1),
            "Claw" => local.Toon("CreatureClaw", Rgb(212, 206, 196), 1, shade: Rgb(180, 181, 203)),
            "Glow" => local.Toon("CreatureGlow", Rgb(120, 214, 255), 0, emission: Rgb(120, 214, 255)),
            _ => throw new InvalidOperationException("No colour for " + slot),
        };

        /// <summary>It leaves no shadow on the ground.</summary>
        static void HideShadow(Body body)
        {
            foreach (var part in body.Renderers) part.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Heights of ankle and knee, and how far the arms hang down at rest, as in the Blender export scripts.</summary>
        sealed class Fit
        {
            public float Foot, Knee, ArmsDown = 0.75f, Swing = 1;
            public bool Sword;
        }

        Mover Character(string name, float height, string path, Fit fit)
        {
            var root = new GameObject(name) { layer = 2 };
            var controller = root.AddComponent<CharacterController>();
            controller.height = height;
            controller.center = Vector3.up * (height / 2 + 0.02f);
            controller.radius = 0.30f;
            // Lower than half a lying sack, or people pop up onto it instead of pushing it.
            controller.stepOffset = 0.1f;
            controller.skinWidth = 0.03f;
            var mover = root.AddComponent<Mover>();
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var figure = visual.gameObject.AddComponent<Figure>();
            figure.Bind(Skeleton(path, visual, fit), fit.Swing);
            mover.Bind(visual, figure);
            return mover;
        }

        Body Skeleton(string path, Transform parent, Fit fit, string markSuffix = null)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent);
            var bones = new Transform[Body.BoneCount];
            var poses = new Matrix4x4[Body.BoneCount];
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // The rest pose is only certain in the bind poses; the file's own pose may be a frame of a clip.
                var toModel = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var binds = skin.sharedMesh.bindposes;
                for (int i = 0; i < binds.Length; i++)
                {
                    int bone = (int)Enum.Parse<Bone>(skin.bones[i].name.Replace("_", ""));
                    bones[bone] = skin.bones[i];
                    poses[bone] = toModel * binds[i].inverse;
                }
                // Room for a lunge or a raised blade, or the part is culled at the edge of the screen.
                var bounds = skin.localBounds;
                bounds.Expand(1.2f);
                skin.localBounds = bounds;
            }
            int lost = Array.IndexOf(bones, null);
            if (lost >= 0 && lost < Body.CoreBones) throw new InvalidOperationException($"{path} has no bone {(Bone)lost}");

            var rest = new Quaternion[Body.BoneCount];
            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i]) continue;
                bones[i].SetPositionAndRotation(model.transform.TransformPoint(poses[i].GetColumn(3)), model.transform.rotation * poses[i].rotation);
                rest[i] = poses[i].rotation;
            }
            var arms = new List<Flesh.Shoulder>();
            foreach (var (upper, fore, hand) in new[] { (Bone.UpperArmR, Bone.ForearmR, Bone.HandR), (Bone.UpperArmL, Bone.ForearmL, Bone.HandL) })
            {
                // Poses count from arms that hang down; the models rest with the arms a little out.
                Vector3 At(Bone bone) => poses[(int)bone].GetColumn(3);
                Quaternion Down(Bone from, Bone to) =>
                    Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(At(to) - At(from), Vector3.down), fit.ArmsDown);
                arms.Add(new Flesh.Shoulder { rest = (At(fore) - At(upper)).normalized, hung = Down(upper, fore) });
                rest[(int)upper] = Down(upper, fore) * rest[(int)upper];
                rest[(int)fore] = Down(fore, hand) * rest[(int)fore];
                rest[(int)hand] = Down(fore, hand) * rest[(int)hand];
            }

            GameObject sword = null;
            if (fit.Sword)
            {
                sword = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Characters + "SM_Sword.fbx"), bones[(int)Bone.HandR]);
                sword.transform.SetLocalPositionAndRotation(GripPosition, GripRotation);
            }
            var parts = model.GetComponentsInChildren<Renderer>();
            var mark = markSuffix == null ? null : Array.Find(parts, part => part.name.EndsWith(markSuffix)).gameObject;
            var body = model.AddComponent<Body>();
            body.Bind(bones, rest, poses[(int)Bone.Hips].GetColumn(3), fit.Foot, fit.Knee, parts, sword, mark,
                bones[(int)Bone.ScapulaL] ? new Flesh(arms.ToArray(), Muscles(path, bones, poses)) : new Flesh());
            return body;
        }

        // The file that Tools/Blender/anime/export_muscles.py writes beside each model.
        [Serializable] sealed class MuscleSheet { public MuscleRow[] muscles; }
        [Serializable] sealed class MuscleRow { public string group; public bool lead; public float volume; public float[] tendon; public Vector3 outward; public PointRow[] points; }
        [Serializable] sealed class PointRow { public string bone; public Vector3 at; }

        /// <summary>Hangs the strings of the muscles, given for the left side, on both sides of a resting skeleton.</summary>
        static Flesh.Group[] Muscles(string path, Transform[] bones, Matrix4x4[] poses)
        {
            string file = path.Replace(".fbx", "_Muscles.json");
            var sheet = JsonUtility.FromJson<MuscleSheet>(AssetDatabase.LoadAssetAtPath<TextAsset>(file).text);
            var groups = new List<Flesh.Group>();
            foreach (char side in "RL")
            {
                Vector3 Here(Vector3 v) => side == 'R' ? Girdle.Mirror(v) : v;
                Bone Named(string name) => Enum.TryParse<Bone>(name + side, out var bone) ? bone : Enum.Parse<Bone>(name);
                foreach (var rows in sheet.muscles.GroupBy(row => row.group))
                {
                    var bone = Named(rows.Key);
                    if (!bones[(int)bone]) throw new InvalidOperationException($"{path} has no bone {bone}, but {file} has.");
                    var host = Enum.Parse<Bone>(bones[(int)bone].parent.name.Replace("_", ""));
                    var ordered = rows.OrderByDescending(row => row.lead).ToArray();
                    groups.Add(new Flesh.Group
                    {
                        bone = bone, host = host, outward = Quaternion.Inverse(poses[(int)host].rotation) * Here(ordered[0].outward),
                        bellies = ordered.Select(row => new Flesh.Belly
                        {
                            volume = row.volume, startTendon = row.tendon[0], endTendon = row.tendon[1],
                            points = row.points.Select(point =>
                            {
                                var on = Named(point.bone);
                                Vector3 joint = poses[(int)on].GetColumn(3);
                                return new Flesh.Point { bone = on, place = Quaternion.Inverse(poses[(int)on].rotation) * (Here(point.at) - joint) };
                            }).ToArray(),
                        }).ToArray(),
                    });
                }
            }
            var flesh = groups.ToArray();
            new Flesh(Array.Empty<Flesh.Shoulder>(), flesh).Rest(bones);
            foreach (var group in flesh)
            {
                // The sheet and the model come from the same body, or a muscle would pull at the wrong skin.
                var bone = bones[(int)group.bone];
                Vector3 was = bone.position;
                if ((bone.localScale - Vector3.one).magnitude > 1e-3f) throw new InvalidOperationException($"{path}: {group.bone} is scaled.");
                new Flesh(Array.Empty<Flesh.Shoulder>(), new[] { group }).Move(bones);
                if (Vector3.Distance(was, bone.position) > 0.002f) throw new InvalidOperationException($"{file} puts {group.bone} {Vector3.Distance(was, bone.position) * 100:0.0} cm off.");
            }
            return flesh;
        }

        /// <summary>Gives every part the material that fits its name and the slot named in the file, without its M_.</summary>
        static void Paint(Body body, Func<Renderer, string, Material> material)
        {
            foreach (var part in body.Renderers) part.sharedMaterials = part.sharedMaterials.Select(m => material(part, m.name["M_".Length..])).ToArray();
        }

        /// <summary>People built from the partner's parts share six slots. The colour of a slot tints a pale texture.</summary>
        Material PeopleMaterial(string person, Renderer part, string slot, Color color)
        {
            // Brows, lashes and the mouth are drawn on the face already; a line around them would smear it.
            bool isFace = part.name.Contains("_Face_");
            var (texture, shade, outline) = slot switch
            {
                "Skin" => ("T_PC_Skin", SkinShade, 1.6f),
                "Hair" => ("T_PC_Hair", HairShade, 1.6f),
                "Eye" => ("T_PC_Iris", Color.white, 0f),
                "Fixed" => ("T_PC_Fixed", ClothShade, 1.2f),
                _ => ("T_PC_Cloth", ClothShade, 1.8f),
            };
            if (isFace && slot != "Skin") outline = 0;
            return _toon.Toon(person + (isFace ? "Face" : "") + slot, color, outline, Texture(texture), shade: shade);
        }

        Material ErenMaterial(string part)
        {
            var skin = Rgb(252, 223, 206);
            var (texture, color, shade, outline) = part switch
            {
                "Skin" => ("T_Eren_Face_D", Color.white, SkinShade, 1.4f),
                "SkinNeck" => ("T_Eren_Neck_D", Color.white, SkinShade, 1.4f),
                "SkinArm" => ("T_Eren_Arm_D", Color.white, SkinShade, 1.4f),
                "SkinHand" => (null, skin, SkinShade, 1.4f),
                "SkinInner" => (null, Rgb(214, 168, 150), SkinShade, 0f),
                "Hair" => ("T_Eren_Hair_D", Color.white, HairShade, 1.6f),
                "Trousers" => ("T_Eren_Leg_D", Color.white, ClothShade, 1.8f),
                "Boot" => (null, Rgb(122, 95, 83), ClothShade, 1.8f),
                "Sole" => (null, Rgb(86, 75, 69), ClothShade, 1.4f),
                "Lace" => (null, Rgb(98, 74, 64), ClothShade, 0f),
                _ => ($"T_Eren_{part}_D", Color.white, ClothShade, 1.6f),
            };
            return _toon.Toon("Eren" + part, color, outline, texture == null ? null : Texture(texture), shade: shade);
        }

        /// <summary>The outfit has one cut for each body, so it is part of that body's option.</summary>
        static List<PartnerLook.Part> PartnerParts(Body body)
        {
            var parts = new List<PartnerLook.Part>();
            foreach (var group in body.Renderers.Where(r => r.name.StartsWith("PC_")).GroupBy(r => r.name[..r.name.LastIndexOf('_')]))
            {
                string mesh = Regex.Replace(group.Key, @"^PC_Outfit_\d+_", "PC_Body_");
                string category = mesh.Split('_')[1].ToLowerInvariant();
                parts.Add(new PartnerLook.Part { category = category, mesh = mesh, objects = group.Select(r => r.gameObject).ToArray() });
            }
            return parts;
        }

        static List<PartnerLook.Tint> PartnerTints(Body body)
        {
            var worn = body.Renderers.Where(r => r.name.StartsWith("PC_")).ToArray();
            return Enum.GetValues(typeof(PartnerLook.Slot)).Cast<PartnerLook.Slot>()
                .Select(slot => new PartnerLook.Tint { slot = slot, renderers = worn.Where(r => r.name.EndsWith("_" + slot)).ToArray() }).ToList();
        }

        // -------------------------------------------------------- scenery

        /// <summary>Places a model of the granary set with its painted materials.</summary>
        public GameObject Scenery(string name, Transform parent, Vector3 at, float yaw)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Granary + name + ".fbx"), parent);
            model.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            foreach (var part in model.GetComponentsInChildren<Renderer>()) part.sharedMaterials = part.sharedMaterials.Select(m => Lit(m.name)).ToArray();
            return model;
        }

        /// <summary>Places a model from Tools/Blender/village.</summary>
        /// <param name="fine">Share of the screen's height above which the detailed version is shown, if there are two.</param>
        public GameObject VillagePart(string name, Transform parent, Vector3 at = default, float yaw = 0, float scale = 1, float fine = 0.25f)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Village + name + ".fbx"), parent);
            model.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            model.transform.localScale = Vector3.one * scale;
            foreach (var part in model.GetComponentsInChildren<Renderer>()) part.sharedMaterials = part.sharedMaterials.Select(m => VillageMaterial(m.name)).ToArray();
            if (model.TryGetComponent(out LODGroup group))
            {
                var levels = group.GetLODs();
                levels[0].screenRelativeTransitionHeight = fine;
                levels[1].screenRelativeTransitionHeight = 0.01f;
                group.SetLODs(levels);
            }
            return model;
        }

        public static TextAsset VillagePlaces(string name) => AssetDatabase.LoadAssetAtPath<TextAsset>(Village + name + ".bytes");

        public Material VillageMaterial(string name)
        {
            name = name.Replace("M_", "");
            var (color, texture, outline) = name["Village_".Length..] switch
            {
                "Wood" => (Color.white, "T_Granary_Beam_D", 1.5f),
                "Bark" => (Rgb(170, 160, 165), "T_Granary_Beam_D", 0f),
                "Plaster" => (Rgb(199, 189, 178), null, 1.5f),
                "Roof" => (Rgb(220, 222, 230), "T_Granary_Roof_D", 1.5f),
                "Stone" => (Rgb(128, 131, 146), null, 1.5f),
                "Path" => (Rgb(126, 128, 134), null, 0f),
                "RedRock" => (Rgb(108, 62, 55), null, 1.5f),
                "Window" => (Palette.Amber, null, 0f),
                "Pine" => (Palette.Pine, null, 0f),
                "Ground" or "Grass" => (Rgb(69, 99, 84), null, 0f),
                _ => throw new InvalidOperationException("No colour for " + name),
            };
            bool isLand = name is "Village_Ground" or "Village_Grass";
            var material = _toon.Toon(name, color, outline, texture == null ? null : Texture(texture), name == "Village_Window" ? Palette.Amber * 1.2f : null);
            if (isLand || name == "Village_Path")
            {
                // Flat ground is seen at a low angle, which the rim light would take for an edge.
                material.SetFloat("_RimStrength", 0);
                material.SetFloat("_Ambient", 1.7f);
            }
            // Stones have no picture of their own, so the shader roughens them.
            material.SetFloat("_Grain", name is "Village_Stone" or "Village_Path" or "Village_RedRock" ? 0.8f : 0);
            if (name == "Village_Grass") material.SetFloat("_Contact", 0.4f);
            if (name is "Village_Pine" or "Village_Grass") material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Land", name == "Village_Ground" ? 1 : name == "Village_Grass" ? 2 : 0);
            CoreUtils.SetKeyword(material, "_LAND_GROUND", name == "Village_Ground");
            CoreUtils.SetKeyword(material, "_LAND_GRASS", name == "Village_Grass");
            material.SetFloat("_Pieces", isLand ? 0 : 1);
            CoreUtils.SetKeyword(material, "_PIECES", !isLand);
            return material;
        }

        /// <param name="name">The name of the material in the Blender file.</param>
        public Material Lit(string name)
        {
            if (_lit.TryGetValue(name, out var material)) return material;
            string path = $"{Materials}/{name}.mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            string texture = name.Replace("M_", "T_");
            if (Texture(texture + "_D"))
            {
                material.SetTexture("_BaseMap", Texture(texture + "_D"));
                material.SetTexture("_BumpMap", Texture(texture + "_N"));
                material.SetTexture("_MetallicGlossMap", Texture(texture + "_M"));
                material.SetTexture("_OcclusionMap", Texture(texture + "_M"));
                material.SetFloat("_Smoothness", 1);
                foreach (string word in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP" }) material.EnableKeyword(word);
            }
            else
            {
                var (color, metallic, smoothness) = name switch
                {
                    "M_Lantern_Iron" => (Rgb(92, 84, 82), 0.9f, 0.58f),
                    "M_Lantern_Brass" => (Rgb(214, 160, 84), 1f, 0.72f),
                    "M_LanternGlass" => (Rgb(255, 205, 118).WithAlpha(0.45f), 0f, 0.8f),
                    "M_LanternFlame" => (Rgb(255, 250, 222), 0f, 0f),
                    "M_Granary_Cord" => (Rgb(150, 104, 62), 0f, 0.1f),
                    "M_NameTag" => (Rgb(214, 176, 124), 0f, 0.3f),
                    "M_NameTag_Ink" => (Rgb(74, 46, 38), 0f, 0.2f),
                    _ => throw new InvalidOperationException("No colour for " + name),
                };
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
                if (name is "M_LanternGlass" or "M_LanternFlame")
                {
                    material.EnableKeyword("_EMISSION");
                    // URP takes the glow away from a material that claims to give no light.
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                    material.SetColor("_EmissionColor", color);
                }
                if (color.a < 1) MakeTransparent(material);
            }
            EditorUtility.SetDirty(material);
            return _lit[name] = material;
        }

        static void MakeTransparent(Material material)
        {
            material.SetFloat("_Surface", 1);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
