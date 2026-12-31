using System.Collections.Generic;
using System.Runtime.InteropServices;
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
        public const string TrialPath = "Assets/MemoryWeaver/Scenes/CreatureTrial.unity";
        const string Root = "Assets/MemoryWeaver";
        const string StandIn = Root + "/Art/StandIn";
        const int CharacterLayer = 2;
        static readonly Vector3 MoonAngles = new(42, 28, 0);

        [MenuItem("Memory Weaver/Build Demo Scene")]
        public static void Build() => Build(ScenePath, assembly => assembly.Run());

        /// <summary>The same village with one creature to fight and no story.</summary>
        [MenuItem("Memory Weaver/Build Creature Trial")]
        public static void BuildTrial() => Build(TrialPath, assembly => assembly.RunTrial());

        static void Build(string path, System.Action<Assembly> build)
        {
            ToonArt.EnsureFolder(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build(new Assembly());
            EditorSceneManager.SaveScene(scene, path);
            // The game starts with the first one. The trial is listed so that it can be loaded by name in the Editor.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(TrialPath, true) };
            AssetDatabase.SaveAssets();
        }

        sealed class Assembly
        {
            readonly StandInArt _art = new();
            readonly BlenderArt _models = new();
            readonly List<Light> _lanterns = new();
            readonly List<Light> _moonlight = new();
            readonly List<Light> _windows = new();
            Material _wood, _glow;
            Transform _world;

            public void Run()
            {
                var (stage, player, companion, rig) = BuildPlace();
                var enemy = BuildEnemy();
                var villager = BuildVillager(out var tag);
                BuildGrass(player.GetComponent<Mover>(), enemy.GetComponent<Mover>(), companion.GetComponent<Mover>(), villager);
                var (systems, encounter, sound, effects, hud, creation) = BuildSystems(player);
                Child<GameDirector>(systems, "Director").Bind(stage, player, enemy, companion, villager, encounter, rig, sound, effects, hud, tag, creation);
            }

            public void RunTrial()
            {
                var (stage, player, companion, rig) = BuildPlace();
                var creature = _models.Creature("Creature");
                BuildGrass(player.GetComponent<Mover>(), creature.GetComponent<Mover>(), companion.GetComponent<Mover>());
                var (systems, encounter, sound, effects, hud, creation) = BuildSystems(player);
                encounter.Bind(0, new Bounds(new Vector3(0, 0, 17.5f), new Vector3(15.6f, 6, 15)));
                Child<TrialDirector>(systems, "Director").Bind(stage, player, creature, companion, encounter, rig, sound, effects, hud, creation);
            }

            (Stage, PlayerController, Companion, CameraRig) BuildPlace()
            {
                _wood = _art.Toon("Wood", Palette.Leather);
                _glow = Glow("Glow", Color.white, 1, false);
                _world = new GameObject("World").transform;

                BuildGranary();
                BuildVillage();
                var stage = BuildStage();
                var player = BuildPlayer();
                var companion = BuildCompanion();
                var rig = BuildCamera(stage);
                BuildPostProcessing();
                return (stage, player, companion, rig);
            }

            void BuildGrass(params Mover[] walkers) =>
                Child<Grass>(_world, "Grass").Bind(BlenderArt.VillagePlaces("Grass"), _models.VillageMaterial("M_Village_Grass"), walkers);

            (Transform, Encounter, AudioDirector, Effects, Hud, CharacterCreation) BuildSystems(PlayerController player)
            {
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
                return (systems, encounter, sound, effects, hud, creation);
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
                _models.VillagePart("SM_Island", village).GetComponentInChildren<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Floor(village, Surface.Dirt, new Vector3(0, -0.86f, 8), new Vector3(80, 1, 80));
                // A few millimetres above the earth, under the path stones.
                Floor(village, Surface.Stone, new Vector3(0, -0.405f, 19), new Vector3(3.2f, 0.1f, 18.6f));
                foreach (string part in new[] { "SM_Flagstones", "SM_Fence", "SM_Pebbles", "SM_RedRocks" }) _models.VillagePart(part, village);
                // A ramp from the ground up to the floor of the granary.
                _art.Part(PrimitiveType.Cube, village, new Vector3(0, -0.19f, 10.1f), new Vector3(3.3f, 0.12f, 1.9f), _models.Lit("M_Granary_Floor"), new Vector3(10.5f, 0, 0));
                Floor(village, Surface.Wood, new Vector3(0, -0.21f, 10.1f), new Vector3(3.3f, 0.12f, 2.1f), new Vector3(10.5f, 0, 0));

                Bench(village);
                foreach (var (x, z, yaw, scale) in new[] { (-15f, 13f, 60f, 1.05f), (15.5f, 10f, -70f, 1.2f), (13f, 25f, -125f, 0.95f), (-13.5f, 27f, 130f, 1.1f) })
                {
                    var house = _models.VillagePart("SM_House", village, new Vector3(x, -0.36f, z), yaw, scale, 0.22f).transform;
                    foreach (float side in new[] { -1.9f, 1.9f })
                    {
                        var light = Child<Light>(house, "Window Light");
                        light.transform.localPosition = new Vector3(side, 1.5f, 3.9f);
                        light.type = LightType.Point;
                        light.range = 4.5f;
                        light.color = new Color(1, 0.72f, 0.40f);
                        _windows.Add(light);
                    }
                }
                var pines = MemoryMarshal.Cast<byte, float>(BlenderArt.VillagePlaces("Pines").bytes);
                for (int i = 0; i < pines.Length; i += 5)
                    _models.VillagePart("SM_Pine" + i / 5 % 4, village, new Vector3(pines[i], pines[i + 1], pines[i + 2]), pines[i + 3], pines[i + 4], 0.30f);

                // Invisible limits. The camera ignores this layer.
                foreach (float side in new[] { -1f, 1f }) Limit(village, new Vector3(side * 8.4f, 2, 17), new Vector3(0.4f, 6, 18));
                Limit(village, new Vector3(0, 2, 25.5f), new Vector3(18, 6, 0.4f));
                Limit(village, new Vector3(-7.5f, 2, 9.2f), new Vector3(3, 6, 0.4f));
                Limit(village, new Vector3(7.5f, 2, 9.2f), new Vector3(3, 6, 0.4f));

                foreach (float x in new[] { -2.35f, 2.35f }) Motes(village, new Vector3(x, 2.2f, 10.3f), new Vector3(2.4f, 2.2f, 1.6f), 7, Palette.Amber.WithAlpha(0.8f));
                Motes(village, new Vector3(0, 1.6f, 18), new Vector3(18, 3.6f, 16), 45, new Color(0.55f, 0.66f, 0.90f, 0.22f));
            }

            void Bench(Transform parent)
            {
                Model("SM_Bench", parent, new Vector3(-4, -0.36f, 11.2f), 0);
                Model("SM_HandBell", parent, new Vector3(-3.4f, 0.14f, 11.2f), 0);
                Wall(parent, new Vector3(-4, -0.1f, 10.95f), new Vector3(1.8f, 0.5f, 0.14f));
            }

            /// <summary>Specks in the air. They show where a lamp lights them and stay faint in the moonlight.</summary>
            void Motes(Transform parent, Vector3 at, Vector3 size, float rate, Color color)
            {
                var motes = Child<ParticleSystem>(parent, "Motes");
                motes.transform.localPosition = at;
                var main = motes.main;
                main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6, 11);
                main.startSpeed = 0;
                main.startSize = new ParticleSystem.MinMaxCurve(0.010f, 0.026f);
                main.startColor = color;
                main.maxParticles = 600;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = motes.emission;
                emission.rateOverTime = rate;
                var shape = motes.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = size;
                var drift = motes.noise;
                drift.enabled = true;
                drift.strength = 0.10f;
                drift.frequency = 0.35f;
                var fade = motes.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
                fade.color = gradient;
                var picture = motes.GetComponent<ParticleSystemRenderer>();
                picture.sharedMaterial = Glow("GlowParticle", Color.white, 1, true);
                picture.shadowCastingMode = ShadowCastingMode.Off;
            }

            Stage BuildStage()
            {
                var stage = Child<Stage>(_world, "Stage");
                var sun = Child<Light>(_world, "Sun");
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 1;

                var sky = Asset(StandIn + "/M_Sky.mat", () => new Material(Shader.Find("MemoryWeaver/Sky")));
                // The white moon is where the moonlight comes from.
                Vector3 moon = Quaternion.Euler(MoonAngles) * Vector3.back;
                sky.SetVector("_MoonA", moon + new Vector3(0.03f, 0.045f, 0));
                sky.SetVector("_MoonB", moon + new Vector3(-0.17f, 0.10f, 0));
                EditorUtility.SetDirty(sky);
                var door = Group("Door", _world);
                Wall(door, new Vector3(0, 1.6f, 9), new Vector3(3.2f, 3.2f, 0.3f));
                Model("SM_Granary_Door", door, Vector3.zero, 0);

                var evening = new Stage.Look
                {
                    sunAngles = new Vector3(17, 214, 0), sun = new Color(1.0f, 0.78f, 0.58f), sunIntensity = 0.78f,
                    ambientSky = new Color(0.60f, 0.56f, 0.74f), ambientEquator = new Color(0.60f, 0.50f, 0.58f), ambientGround = new Color(0.34f, 0.32f, 0.42f),
                    fog = new Color(0.86f, 0.62f, 0.56f), fogDensity = 0.010f,
                    skyTop = new Color(0.20f, 0.27f, 0.48f), skyMiddle = new Color(0.72f, 0.52f, 0.60f), skyHorizon = new Color(1.0f, 0.72f, 0.46f),
                    cloud = new Color(0.86f, 0.62f, 0.62f), cloudShade = new Color(0.55f, 0.43f, 0.60f), cloudRim = new Color(1.0f, 0.90f, 0.76f), clouds = 0.75f, glow = 0.25f, stars = 0.1f, moons = 0.25f,
                    mist = new Color(0.86f, 0.62f, 0.60f, 0.55f), lowMist = new Color(0.95f, 0.76f, 0.66f, 0.18f), lanternIntensity = 0.7f, windowIntensity = 0.25f,
                };
                var night = new Stage.Look
                {
                    sunAngles = MoonAngles, sun = new Color(0.52f, 0.65f, 1.0f), sunIntensity = 0.60f,
                    ambientSky = new Color(0.32f, 0.38f, 0.65f), ambientEquator = new Color(0.27f, 0.30f, 0.51f), ambientGround = new Color(0.19f, 0.20f, 0.34f),
                    fog = new Color(0.19f, 0.28f, 0.47f), fogDensity = 0.012f,
                    skyTop = new Color(0.045f, 0.065f, 0.17f), skyMiddle = new Color(0.08f, 0.13f, 0.29f), skyHorizon = new Color(0.24f, 0.33f, 0.54f),
                    cloud = new Color(0.17f, 0.22f, 0.39f), cloudShade = new Color(0.085f, 0.11f, 0.23f), cloudRim = new Color(0.55f, 0.66f, 0.88f), clouds = 0.9f, glow = 1, stars = 1, moons = 1,
                    mist = new Color(0.19f, 0.28f, 0.47f, 0.75f), lowMist = new Color(0.31f, 0.42f, 0.64f, 0.65f),
                    lanternIntensity = 2.6f, windowIntensity = 1.0f, beamIntensity = 110f, fillIntensity = 1.5f,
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
                stage.Bind(sun, sky, evening, night, _lanterns.ToArray(), _windows.ToArray(), threads.ToArray(), door.gameObject, _moonlight[0], _moonlight[1]);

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
                bloom.threshold.value = 0.85f;
                bloom.intensity.value = 0.9f;
                bloom.scatter.value = 0.68f;
                Effect<Tonemapping>().mode.value = TonemappingMode.None;
                var grade = Effect<ColorAdjustments>();
                grade.contrast.value = 12;
                grade.saturation.value = 10;
                // Shadows lean to indigo and lights to amber. The middle keeps its colour.
                var tones = Effect<ShadowsMidtonesHighlights>();
                tones.shadows.value = new Vector4(0.93f, 0.97f, 1.10f, 0);
                tones.midtones.value = new Vector4(1, 1, 1, 0);
                tones.highlights.value = new Vector4(1.04f, 1.01f, 0.95f, 0);
                // The far village softens a little.
                var lens = Effect<DepthOfField>();
                lens.mode.value = DepthOfFieldMode.Gaussian;
                lens.gaussianStart.value = 34;
                lens.gaussianEnd.value = 74;
                lens.gaussianMaxRadius.value = 0.8f;
                var vignette = Effect<Vignette>();
                vignette.intensity.value = 0.28f;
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
