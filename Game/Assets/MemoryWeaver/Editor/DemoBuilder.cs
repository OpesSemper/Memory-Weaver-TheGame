using System.Collections.Generic;
using MemoryWeaver.Game;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Stage = MemoryWeaver.Game.Stage;

namespace MemoryWeaver.EditorTools
{
    /// <summary>
    /// Builds the demo scene from code, so the scene can always be made again after art or code changes.
    /// The granary stands on the origin and its door faces +Z.
    /// </summary>
    public static class DemoBuilder
    {
        public const string ScenePath = "Assets/MemoryWeaver/Scenes/Demo.unity";
        const string Root = "Assets/MemoryWeaver";
        const string StandIn = Root + "/Art/StandIn";
        const int CharacterLayer = 2;
        static readonly Vector3 MoonAngles = new(42, 28, 0);

        [MenuItem("Memory Weaver/Build Demo Scene")]
        public static void Build()
        {
            ToonArt.EnsureFolder(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new Assembly().Run();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        sealed class Assembly
        {
            readonly StandInArt _art = new();
            readonly BlenderArt _models = new();
            readonly List<Light> _lanterns = new();
            readonly List<Light> _moonlight = new();
            Material _wood, _glow;
            Transform _world;

            public void Run()
            {
                _wood = _art.Toon("Wood", Palette.Leather);
                _glow = Glow("Glow", Color.white, 1, false);
                _world = new GameObject("World").transform;

                BuildGranary();
                BuildVillage();
                var stage = BuildStage();
                var player = BuildPlayer();
                var enemy = BuildEnemy();
                var companion = BuildCompanion();
                var villager = BuildVillager(out var tag);
                var rig = BuildCamera(stage);
                BuildPostProcessing();

                var systems = new GameObject("Systems").transform;
                var encounter = Child<Encounter>(systems, "Encounter");
                var sound = Child<AudioDirector>(systems, "Audio");
                var effects = Child<Effects>(systems, "Effects");
                effects.Bind(Glow("GlowParticle", Color.white, 1, true), Glow("Dust", new Color(0.30f, 0.27f, 0.25f), 1, true));
                var hud = BuildHud(systems);
                var creation = Child<CharacterCreation>(systems, "Character Creation");
                var threads = new List<LineRenderer>();
                for (int i = 0; i < 6; i++) threads.Add(Line(creation.transform, "Outline Thread", Palette.Thread, 48, true, 0.035f));
                creation.Bind(AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/character_options.json"), player.GetComponent<PartnerLook>(), threads.ToArray());
                Child<GameDirector>(systems, "Director").Bind(stage, player, enemy, companion, villager, encounter, rig, sound, effects, hud, tag, creation);
            }

            // -------------------------------------------------------- place

            void BuildGranary()
            {
                var granary = Group("Granary", _world);
                foreach (string part in new[] { "SM_Granary_Shell", "SM_Granary_Frame", "SM_Granary_Roof" }) Model(part, granary, Vector3.zero, 0);

                Floor(granary, Surface.Wood, new Vector3(0, -0.5f, 0), new Vector3(12.8f, 1, 18.8f));
                foreach (float side in new[] { -1f, 1f })
                {
                    Wall(granary, new Vector3(side * 6, 3, 0), new Vector3(0.5f, 6, 18.4f));
                    Wall(granary, new Vector3(side * 3.85f, 3, 9), new Vector3(4.5f, 6, 0.4f));
                }
                Wall(granary, new Vector3(0, 3, -9), new Vector3(12, 6, 0.4f));
                Wall(granary, new Vector3(0, 4.7f, 9), new Vector3(3.4f, 3, 0.4f));

                foreach (float z in new[] { 5.8f, 2f, -2f, -6f })
                {
                    Pile(granary, new Vector3(4.95f, 0, z), 90);
                    Pile(granary, new Vector3(-4.95f, 0, z - 0.4f), 90);
                }
                Pile(granary, new Vector3(-2f, 0, -8.2f), 0);
                Pile(granary, new Vector3(2f, 0, -8.2f), 0);
                foreach (var (x, z, yaw) in new[] { (3.6f, 4.3f, 25f), (-3.7f, -3.9f, 70f), (3.5f, -2.6f, 140f), (-3.5f, 2.3f, 200f), (-2.9f, 2.9f, 310f), (3.3f, -6.3f, 15f), (-0.9f, -7.0f, 80f) })
                    LooseSack(granary, new Vector3(x, 0.01f, z), yaw);

                Lantern(granary, new Vector3(-2.35f, 2.35f, 9.39f), 0, 9);
                Lantern(granary, new Vector3(2.35f, 2.35f, 9.39f), 0, 9);
                Lantern(granary, new Vector3(5.21f, 2.35f, 4), -90, 10);
                Lantern(granary, new Vector3(-5.21f, 2.35f, 0), 90, 10);
                Lantern(granary, new Vector3(5.21f, 2.35f, -4), -90, 10);
                Lantern(granary, new Vector3(-5.21f, 2.35f, -8), 90, 10);

                // Moonlight through the hole in the roof shows the arena, on the same line as the moon itself.
                // A low fill keeps faces readable.
                var beam = Child<Light>(granary, "Moon Beam");
                beam.transform.localRotation = Quaternion.Euler(MoonAngles);
                beam.transform.localPosition = new Vector3(-2.2f, 5.2f, -5.3f) - beam.transform.localRotation * Vector3.forward * 5;
                beam.type = LightType.Spot;
                beam.spotAngle = 44;
                beam.innerSpotAngle = 36;
                beam.range = 30;
                beam.shadows = LightShadows.Soft;
                beam.color = new Color(0.42f, 0.58f, 1.0f);
                _moonlight.Add(beam);
                var fill = Child<Light>(granary, "Fill");
                fill.transform.localPosition = new Vector3(0, 3.7f, 1.5f);
                fill.type = LightType.Point;
                fill.range = 13;
                fill.color = new Color(0.50f, 0.58f, 0.95f);
                _moonlight.Add(fill);
            }

            void Pile(Transform parent, Vector3 at, float yaw)
            {
                Model("SM_SackPile", parent, at, yaw);
                Vector3 size = yaw > 0 ? new Vector3(1.2f, 1.3f, 3.5f) : new Vector3(3.5f, 1.3f, 1.2f);
                Wall(parent, at + Vector3.up * 0.65f, size);
            }

            PhysicsMaterial _sackcloth;

            void LooseSack(Transform parent, Vector3 at, float yaw)
            {
                var sack = Loose(Model("SM_Sack", parent, at, yaw), 18, 2.6f, false);
                // Grain settles at the bottom, so a push slides the sack and only a blow tips it.
                sack.centerOfMass = new Vector3(0, 0.25f, 0);
                sack.linearDamping = 0.4f;
                sack.angularDamping = 1.6f;
                var box = sack.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, 0.37f, 0);
                box.size = new Vector3(0.50f, 0.74f, 0.46f);
                box.sharedMaterial = _sackcloth ??= new PhysicsMaterial("Sackcloth") { staticFriction = 0.45f, dynamicFriction = 0.4f, bounciness = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
            }

            static Rigidbody Loose(GameObject thing, float mass, float kick, bool hangs)
            {
                foreach (var part in thing.GetComponentsInChildren<Transform>()) part.gameObject.layer = Layers.Loose;
                var body = thing.AddComponent<Rigidbody>();
                body.mass = mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                thing.AddComponent<LooseThing>().Bind(kick, hangs);
                return body;
            }

            /// <summary>A lantern on its bracket. The wall is behind it.</summary>
            void Lantern(Transform parent, Vector3 at, float yaw, float range)
            {
                Model("SM_LanternBracket", parent, at, yaw);
                var lantern = Model("SM_Lantern", parent, at, yaw);
                // Its own light hangs beside it, and its shadow would cover half the room.
                foreach (var part in lantern.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;
                // It hangs from the hook by its ring, and the light swings with it.
                var body = Loose(lantern, 2, 1.3f, true);
                body.automaticCenterOfMass = body.automaticInertiaTensor = false;
                body.centerOfMass = new Vector3(0, 0.14f, 0);
                body.inertiaTensor = new Vector3(0.03f, 0.012f, 0.03f);
                body.linearDamping = body.angularDamping = 0.6f;
                var hook = lantern.AddComponent<ConfigurableJoint>();
                hook.anchor = new Vector3(0, 0.375f, 0);
                hook.xMotion = hook.yMotion = hook.zMotion = ConfigurableJointMotion.Locked;
                hook.angularXMotion = hook.angularYMotion = hook.angularZMotion = ConfigurableJointMotion.Limited;
                hook.lowAngularXLimit = new SoftJointLimit { limit = -38 };
                hook.highAngularXLimit = new SoftJointLimit { limit = 38 };
                hook.angularYLimit = new SoftJointLimit { limit = 20 };
                hook.angularZLimit = new SoftJointLimit { limit = 38 };
                var light = Child<Light>(lantern.transform, "Lantern Light");
                light.transform.localPosition = new Vector3(0, 0.1f, 0.4f);
                light.type = LightType.Point;
                light.color = Palette.Amber;
                light.range = range;
                _lanterns.Add(light);
            }

            void BuildVillage()
            {
                var village = Group("Village", _world);
                Material grass = _art.Toon("Grass", Palette.Grass, 0), path = _art.Toon("Path", Palette.Path, 0);
                foreach (var ground in new[] { grass, path })
                {
                    // Flat ground is seen at a low angle, which the rim light would take for an edge.
                    ground.SetFloat("_RimStrength", 0);
                    ground.SetFloat("_Ambient", 1.7f);
                }
                Material pine = _art.Toon("Pine", Palette.Pine), stone = _art.Toon("Stone", Palette.Stone);
                Material plaster = _art.Toon("Plaster", new Color(0.78f, 0.74f, 0.70f)), roof = _art.Toon("Roof", Palette.Indigo);
                Material window = _art.Toon("Window", Palette.Amber, 1.5f, emission: Palette.Amber * 1.1f);

                // The island ends in cloud, so the ground is a round shelf.
                var island = _art.Frustum("Island", 38, 38, 1, 64);
                _art.Part(island, village, new Vector3(0, -1.36f, 8), Vector3.one, grass);
                Floor(village, Surface.Dirt, new Vector3(0, -0.86f, 8), new Vector3(80, 1, 80));
                // A few millimetres above the earth, under the path stones.
                Floor(village, Surface.Stone, new Vector3(0, -0.405f, 19), new Vector3(3.2f, 0.1f, 18.6f));
                var slab = _art.Frustum("PathStone", 0.5f, 0.47f, 0.05f, 9);
                var random = new System.Random(4);
                float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
                for (int i = 0; i < 54; i++)
                    _art.Part(slab, village, new Vector3(R(-1.3f, 1.3f), -0.37f, 9.6f + i * 0.34f), new Vector3(R(0.9f, 1.7f), 1, R(0.8f, 1.3f)), path, new Vector3(0, R(0, 360), 0));
                // A ramp from the ground up to the floor of the granary.
                _art.Part(PrimitiveType.Cube, village, new Vector3(0, -0.19f, 10.1f), new Vector3(3.3f, 0.12f, 1.9f), _models.Lit("M_Granary_Floor"), new Vector3(10.5f, 0, 0));
                Floor(village, Surface.Wood, new Vector3(0, -0.21f, 10.1f), new Vector3(3.3f, 0.12f, 2.1f), new Vector3(10.5f, 0, 0));

                Bench(village);
                foreach (var (x, z, yaw, scale) in new[] { (-15f, 13f, 60f, 1.05f), (15.5f, 10f, -70f, 1.2f), (13f, 25f, -125f, 0.95f), (-13.5f, 27f, 130f, 1.1f) })
                    House(village, new Vector3(x, -0.36f, z), yaw, scale, plaster, roof, stone, window);
                for (int i = 0; i < 46; i++)
                {
                    float angle = R(0, 360), distance = R(20.5f, 35);
                    var at = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * distance, -0.36f, 8 + Mathf.Cos(angle * Mathf.Deg2Rad) * distance);
                    if (Mathf.Abs(at.x) < 4 && at.z > 0) continue;
                    // Room for the glade where the player's character takes shape, and for its camera.
                    var glade = at - new Vector3(19.5f, 0, -7);
                    if (new Vector2(glade.x, glade.z).magnitude < 5.5f) continue;
                    Pine(village, at, R(0.8f, 1.5f), pine);
                }
                foreach (float side in new[] { -1f, 1f })
                    for (int i = 0; i < 8; i++)
                    {
                        var at = new Vector3(side * 8.6f, 0, 10.5f + i * 2);
                        _art.Part(_art.Frustum("Post", 0.08f, 0.07f, 1.05f, 8), village, at + Vector3.down * 0.4f, Vector3.one, _wood);
                        if (i == 7) continue;
                        _art.Part(PrimitiveType.Cube, village, at + new Vector3(0, 0.42f, 1), new Vector3(0.06f, 0.10f, 2), _wood);
                        _art.Part(PrimitiveType.Cube, village, at + new Vector3(0, 0.10f, 1), new Vector3(0.06f, 0.10f, 2), _wood);
                    }

                // Red rocks behind the glade.
                Material redRock = _art.Toon("RedRock", new Color(0.44f, 0.23f, 0.20f));
                foreach (var (x, z, size) in new[] { (10.6f, -16.5f, 1.9f), (13.2f, -18.2f, 2.6f), (17.4f, -18.6f, 1.6f), (19.6f, -17.6f, 1.1f), (9.4f, -13.4f, 1.1f) })
                    _art.Part(_art.Frustum("Rock", 0.9f, 0.5f, 1.2f, 7), village, new Vector3(x, -0.5f, z), new Vector3(size, size * R(0.8f, 1.2f), size * 0.9f), redRock, new Vector3(R(-7, 7), R(0, 360), R(-7, 7)));

                // Invisible limits. The camera ignores this layer.
                foreach (float side in new[] { -1f, 1f }) Limit(village, new Vector3(side * 8.4f, 2, 17), new Vector3(0.4f, 6, 18));
                Limit(village, new Vector3(0, 2, 25.5f), new Vector3(18, 6, 0.4f));
                Limit(village, new Vector3(-7.5f, 2, 9.2f), new Vector3(3, 6, 0.4f));
                Limit(village, new Vector3(7.5f, 2, 9.2f), new Vector3(3, 6, 0.4f));
            }

            void Bench(Transform parent)
            {
                Model("SM_Bench", parent, new Vector3(-4, -0.36f, 11.2f), 0);
                Model("SM_HandBell", parent, new Vector3(-3.4f, 0.14f, 11.2f), 0);
                Wall(parent, new Vector3(-4, -0.1f, 10.95f), new Vector3(1.8f, 0.5f, 0.14f));
            }

            void House(Transform parent, Vector3 at, float yaw, float scale, Material wall, Material roof, Material stone, Material window)
            {
                var house = Group("House", parent);
                house.localPosition = at;
                house.localRotation = Quaternion.Euler(0, yaw, 0);
                house.localScale = Vector3.one * scale;
                _art.Part(PrimitiveType.Cube, house, new Vector3(0, 0.3f, 0), new Vector3(6.3f, 0.6f, 5.3f), stone);
                _art.Part(PrimitiveType.Cube, house, new Vector3(0, 1.9f, 0), new Vector3(6, 3, 5), wall);
                var cap = _art.Frustum("HouseRoof", 0.7071f, 0.18f, 1, 4);
                _art.Part(cap, house, new Vector3(0, 3.3f, 0), new Vector3(7.4f, 2.7f, 6.3f), roof, new Vector3(0, 0, 0));
                _art.Part(PrimitiveType.Cube, house, new Vector3(1.6f, 5.4f, 0.4f), new Vector3(0.7f, 1.9f, 0.7f), stone);
                _art.Part(PrimitiveType.Cube, house, new Vector3(0, 1.65f, 2.52f), new Vector3(1.1f, 2.1f, 0.12f), _wood);
                foreach (float x in new[] { -1.9f, 1.9f })
                {
                    _art.Part(PrimitiveType.Cube, house, new Vector3(x, 2.1f, 2.52f), new Vector3(1.15f, 1.15f, 0.08f), _wood);
                    _art.Part(PrimitiveType.Cube, house, new Vector3(x, 2.1f, 2.57f), new Vector3(0.92f, 0.92f, 0.05f), window);
                    _art.Part(PrimitiveType.Cube, house, new Vector3(x, 2.1f, 2.60f), new Vector3(0.07f, 0.92f, 0.05f), _wood);
                }
            }

            void Pine(Transform parent, Vector3 at, float scale, Material needles)
            {
                var pine = Group("Pine", parent);
                pine.localPosition = at;
                pine.localScale = Vector3.one * scale;
                _art.Part(_art.Frustum("Trunk", 0.24f, 0.16f, 1.6f, 8), pine, Vector3.zero, Vector3.one, _wood);
                for (int i = 0; i < 4; i++)
                    _art.Part(_art.Frustum("Needles" + i, 1.9f - i * 0.4f, 0.28f - i * 0.08f, 1.9f, 12), pine, new Vector3(0, 1.1f + i * 1.15f, 0), Vector3.one, needles, new Vector3(0, i * 37, 0));
            }

            Stage BuildStage()
            {
                var stage = Child<Stage>(_world, "Stage");
                var sun = Child<Light>(_world, "Sun");
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 1;

                var sky = Asset(StandIn + "/M_Sky.mat", () => new Material(Shader.Find("MemoryWeaver/Sky")));
                var door = Group("Door", _world);
                Wall(door, new Vector3(0, 1.6f, 9), new Vector3(3.2f, 3.2f, 0.3f));
                Model("SM_Granary_Door", door, Vector3.zero, 0);

                var evening = new Stage.Look
                {
                    sunAngles = new Vector3(17, 214, 0), sun = new Color(1.0f, 0.78f, 0.58f), sunIntensity = 0.78f,
                    ambientSky = new Color(0.60f, 0.56f, 0.74f), ambientEquator = new Color(0.60f, 0.50f, 0.58f), ambientGround = new Color(0.34f, 0.32f, 0.42f),
                    fog = new Color(0.86f, 0.62f, 0.56f), fogDensity = 0.010f,
                    skyTop = new Color(0.20f, 0.27f, 0.48f), skyMiddle = new Color(0.72f, 0.52f, 0.60f), skyHorizon = new Color(1.0f, 0.72f, 0.46f),
                    cloud = new Color(1.0f, 0.84f, 0.74f), cloudShade = new Color(0.55f, 0.43f, 0.60f), clouds = 0.55f, stars = 0.1f, moons = 0.25f, lanternIntensity = 0.7f,
                };
                var night = new Stage.Look
                {
                    sunAngles = MoonAngles, sun = new Color(0.56f, 0.68f, 1.0f), sunIntensity = 0.85f,
                    ambientSky = new Color(0.40f, 0.47f, 0.76f), ambientEquator = new Color(0.34f, 0.37f, 0.60f), ambientGround = new Color(0.24f, 0.24f, 0.40f),
                    fog = new Color(0.12f, 0.16f, 0.30f), fogDensity = 0.014f,
                    skyTop = new Color(0.05f, 0.07f, 0.17f), skyMiddle = new Color(0.12f, 0.17f, 0.34f), skyHorizon = new Color(0.27f, 0.34f, 0.54f),
                    cloud = new Color(0.40f, 0.48f, 0.70f), cloudShade = new Color(0.15f, 0.19f, 0.36f), clouds = 0.45f, stars = 1, moons = 1, lanternIntensity = 2.6f, beamIntensity = 110f, fillIntensity = 1.5f,
                };

                var threads = new List<LineRenderer>();
                for (int i = 0; i < 7; i++)
                {
                    var line = Line(stage.transform, "Floor Thread", Palette.Thread, 24, true);
                    float startX = -3.9f + i * 1.3f, bend = Mathf.Sin(i * 2.3f) * 1.1f;
                    line.transform.localPosition = new Vector3(0, 0.03f, 0);
                    line.alignment = LineAlignment.TransformZ;
                    line.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    line.useWorldSpace = true;
                    for (int p = 0; p < 24; p++)
                    {
                        float t = p / 23f;
                        line.SetPosition(p, new Vector3(Mathf.Lerp(startX, 0, t * t) + Mathf.Sin(t * Mathf.PI) * bend, 0.03f, Mathf.Lerp(7.6f, -4.2f, t)));
                    }
                    line.enabled = false;
                    threads.Add(line);
                }
                stage.Bind(sun, sky, evening, night, _lanterns.ToArray(), threads.ToArray(), door.gameObject, _moonlight[0], _moonlight[1]);

                Transform Mark(string name, float x, float y, float z, float yaw)
                {
                    var mark = Group(name, stage.transform);
                    mark.localPosition = new Vector3(x, y, z);
                    mark.localRotation = Quaternion.Euler(0, yaw, 0);
                    return mark;
                }
                const float ground = -0.36f;
                stage.titleCamera = Mark("Title Camera", 3.4f, 1.55f, 19.5f, 0);
                stage.titleCamera.LookAt(new Vector3(1.6f, 1.75f, 10));
                stage.creatorPlayer = Mark("Creator Player", 18, ground, -9, 35);
                stage.creatorCompanion = Mark("Creator Companion", 19.3f, ground, -9.6f, 330);
                // The sun is behind the glade, and a face in the shade is hard to choose.
                var key = Child<Light>(stage.creatorPlayer, "Key Light");
                key.transform.localPosition = new Vector3(0.9f, 2.0f, 1.9f);
                key.type = LightType.Point;
                key.range = 6;
                key.intensity = 3;
                key.color = new Color(1, 0.90f, 0.80f);
                stage.eveningPlayer = Mark("Evening Player", 0, ground, 22, 180);
                stage.eveningCompanion = Mark("Evening Companion", 2.3f, ground, 15, 0);
                stage.bench = Mark("Bench", -4, ground, 11.34f, 0);
                stage.nightPlayer = Mark("Night Player", 0, ground, 17.5f, 180);
                stage.nightCompanion = Mark("Night Companion", 1.5f, ground, 16.4f, -60);
                stage.nightVillager = Mark("Night Villager", -2.6f, ground, 12.6f, 30);
                stage.insideDoor = Mark("Inside Door", 0, 0, 6.6f, 180);
                stage.fightPlayer = Mark("Fight Player", 0, 0, 4.2f, 180);
                stage.fightCompanion = Mark("Fight Companion", 1.4f, 0, 6.7f, 180);
                stage.fightEnemy = Mark("Fight Enemy", 0, 0, -3.4f, 0);
                stage.enemyHiding = Mark("Enemy Hiding", 0, ground, -16, 0);
                stage.doorVillager = Mark("Door Villager", 0, 0, 7.7f, 180);
                stage.roofGap = Mark("Roof Gap", -1.9f, 7.4f, -5.3f, 0);
                stage.endPlayer = Mark("End Player", -0.7f, ground, 15, 150);
                stage.endCompanion = Mark("End Companion", 1.5f, ground, 15.6f, 220);
                stage.endVillager = Mark("End Villager", 0.4f, ground, 13.2f, -20);
                return stage;
            }

            // -------------------------------------------------------- actors

            PlayerController BuildPlayer()
            {
                var mover = _models.Partner("Partner");
                var player = mover.gameObject.AddComponent<PlayerController>();
                var trail = new GameObject("Sword Trail", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<SwordTrail>();
                trail.GetComponent<MeshRenderer>().sharedMaterial = _glow;
                trail.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                trail.Bind(player);
                return player;
            }

            Companion BuildCompanion()
            {
                var mover = _models.Eren("Companion");
                var companion = mover.gameObject.AddComponent<Companion>();
                companion.Bind(Line(mover.transform, "Cast Thread", Palette.Thread, 20, true));
                return companion;
            }

            Mover BuildVillager(out GameObject tag)
            {
                var mover = _models.Villager("Villager");
                var body = mover.Figure.Body;
                tag = Model("SM_NameTag", body[Bone.Chest], Vector3.zero, 0);
                tag.transform.SetPositionAndRotation(body.transform.TransformPoint(new Vector3(0, 1.30f, 0.165f)), body.transform.rotation);
                tag.name = "Name Tag";
                tag.SetActive(false);
                return mover;
            }

            EnemyController BuildEnemy()
            {
                var mover = _models.Enemy("Enemy");
                var enemy = mover.gameObject.AddComponent<EnemyController>();
                var line = Child<WeakLine>(mover.Figure.transform, "Weak Line");
                var edge = Line(line.transform, "Edge", new Color(0.09f, 0.07f, 0.20f), 14, true);
                edge.sharedMaterial = Asset(StandIn + "/M_Ink.mat", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
                edge.sharedMaterial.SetColor("_BaseColor", edge.startColor);
                line.Bind(mover.Figure, Line(line.transform, "Slash", Palette.Thread, 14, true), Line(line.transform, "Halo", Palette.Thread * 0.35f, 14, true), edge);
                enemy.Bind(line);
                return enemy;
            }

            // -------------------------------------------------------- camera and screen

            CameraRig BuildCamera(Stage stage)
            {
                var root = Group("Camera Rig", null);
                var main = Child<Camera>(root, "Main Camera");
                main.gameObject.tag = "MainCamera";
                main.gameObject.AddComponent<AudioListener>();
                main.gameObject.AddComponent<RenderBudget>();
                main.nearClipPlane = 0.1f;
                main.farClipPlane = 220;
                main.fieldOfView = 52;
                var data = main.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                var brain = main.gameObject.AddComponent<CinemachineBrain>();
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.55f);

                var pivot = Group("Pivot", root);
                var play = Child<CinemachineCamera>(root, "Play Camera");
                play.Follow = pivot;
                play.Priority = 10;
                play.Lens.FieldOfView = 52;
                play.Lens.NearClipPlane = 0.1f;
                play.Lens.FarClipPlane = 220;
                var follow = play.gameObject.AddComponent<CinemachineThirdPersonFollow>();
                follow.ShoulderOffset = new Vector3(0.80f, 0.15f, 0);
                follow.VerticalArmLength = 0.2f;
                follow.CameraSide = 1;
                follow.CameraDistance = 4.8f;
                follow.Damping = new Vector3(0.05f, 0.12f, 0.08f);
                var obstacles = follow.AvoidObstacles;
                obstacles.Enabled = true;
                obstacles.CollisionFilter = Layers.Floor;
                obstacles.CameraRadius = 0.18f;
                obstacles.DampingFromCollision = 0.4f;
                follow.AvoidObstacles = obstacles;

                var talk = Child<CinemachineCamera>(root, "Talk Camera");
                talk.Priority = 0;
                talk.Lens.FieldOfView = 34;
                talk.Lens.NearClipPlane = 0.1f;
                talk.Lens.FarClipPlane = 220;
                foreach (var camera in new[] { play, talk })
                {
                    var listener = camera.gameObject.AddComponent<CinemachineImpulseListener>();
                    listener.Use2DDistance = false;
                    listener.Gain = 1;
                }

                var source = Child<CinemachineImpulseSource>(root, "Shake");
                source.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
                source.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
                source.ImpulseDefinition.ImpulseDuration = 0.16f;

                var rig = root.gameObject.AddComponent<CameraRig>();
                rig.Bind(pivot, play, talk, source);
                // The first frame of the game is already the title shot.
                rig.Shot(stage.titleCamera.position, stage.titleCamera.position + stage.titleCamera.forward);
                return rig;
            }

            void BuildPostProcessing()
            {
                string path = StandIn + "/PostProcessing.asset";
                AssetDatabase.DeleteAsset(path);
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                T Effect<T>() where T : VolumeComponent
                {
                    var effect = profile.Add<T>(true);
                    AssetDatabase.AddObjectToAsset(effect, profile);
                    return effect;
                }
                var bloom = Effect<Bloom>();
                bloom.threshold.value = 0.95f;
                bloom.intensity.value = 0.75f;
                bloom.scatter.value = 0.62f;
                Effect<Tonemapping>().mode.value = TonemappingMode.None;
                var grade = Effect<ColorAdjustments>();
                grade.contrast.value = 8;
                grade.saturation.value = 10;
                var vignette = Effect<Vignette>();
                vignette.intensity.value = 0.22f;
                vignette.smoothness.value = 0.5f;
                var volume = Child<Volume>(_world, "Post Processing");
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }

            static Hud BuildHud(Transform parent)
            {
                var settings = Asset(Root + "/UI/DemoPanel.asset", ScriptableObject.CreateInstance<PanelSettings>);
                settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/UI/Demo.tss");
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = new Vector2Int(1920, 1080);
                settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                settings.match = 0.5f;
                EditorUtility.SetDirty(settings);
                var document = Child<UIDocument>(parent, "Hud");
                document.panelSettings = settings;
                var hud = document.gameObject.AddComponent<Hud>();
                return hud;
            }

            // -------------------------------------------------------- helpers

            static Transform Group(string name, Transform parent)
            {
                var group = new GameObject(name).transform;
                group.SetParent(parent, false);
                return group;
            }

            static T Child<T>(Transform parent, string name) where T : Component => Group(name, parent).gameObject.AddComponent<T>();

            GameObject Model(string name, Transform parent, Vector3 at, float yaw) => _models.Scenery(name, parent, at, yaw);

            static void Floor(Transform parent, Surface surface, Vector3 centre, Vector3 size, Vector3 angles = default) =>
                Wall(parent, centre, size, angles).gameObject.AddComponent<Ground>().surface = surface;

            static BoxCollider Wall(Transform parent, Vector3 centre, Vector3 size, Vector3 angles = default)
            {
                var box = Child<BoxCollider>(parent, "Collider");
                box.transform.localPosition = centre;
                box.transform.localRotation = Quaternion.Euler(angles);
                box.size = size;
                return box;
            }

            static void Limit(Transform parent, Vector3 centre, Vector3 size)
            {
                var box = Child<BoxCollider>(parent, "Limit");
                box.gameObject.layer = CharacterLayer;
                box.transform.localPosition = centre;
                box.size = size;
            }

            LineRenderer Line(Transform parent, string name, Color color, int points, bool worldSpace, float width = 1)
            {
                var line = Child<LineRenderer>(parent, name);
                line.sharedMaterial = _glow;
                line.useWorldSpace = worldSpace;
                line.positionCount = points;
                line.startColor = line.endColor = color;
                line.widthMultiplier = width;
                line.widthCurve = new AnimationCurve(new Keyframe(0, 0.15f), new Keyframe(0.5f, 1), new Keyframe(1, 0.15f));
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                return line;
            }

            static Material Glow(string name, Color color, float core, bool round)
            {
                var material = Asset($"{StandIn}/M_{name}.mat", () => new Material(Shader.Find("MemoryWeaver/Glow")));
                material.SetColor("_Color", color);
                material.SetFloat("_Core", round ? 0.5f : 0.35f * core);
                material.SetFloat("_Round", round ? 1 : 0);
                EditorUtility.SetDirty(material);
                return material;
            }

            static T Asset<T>(string path, System.Func<T> create) where T : Object
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset) return asset;
                asset = create();
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }
        }
    }
}
