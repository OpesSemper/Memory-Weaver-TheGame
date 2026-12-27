using System.Collections;
using System.Collections.Generic;
using System.IO;
using MemoryWeaver.Combat;
using MemoryWeaver.Story;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MemoryWeaver.Game
{
    /// <summary>Runs the demo from title to ending: walks the story and performs its cues.</summary>
    public sealed class GameDirector : MonoBehaviour
    {
        const string StoryFile = "Local/story.json";
        const string FightNode = "bell";
        const string LastChoiceNode = "fight3";
        const float TalkRange = 2.3f;

        [SerializeField] Stage stage;
        [SerializeField] PlayerController player;
        [SerializeField] EnemyController enemy;
        [SerializeField] Companion companion;
        [SerializeField] Mover villager;
        [SerializeField] Encounter encounter;
        [SerializeField] CameraRig cameraRig;
        [SerializeField] AudioDirector sound;
        [SerializeField] Effects effects;
        [SerializeField] Hud hud;
        [SerializeField] GameObject villagerTag;
        [SerializeField] CharacterCreation creation;

        readonly Dictionary<string, string> _labels = new();
        GameInput _input;
        StoryRunner _runner;
        StorySave _lastChoice;
        string _place, _playerName;
        bool _atTitle = true, _debug;
        float _stepDistance, _slowestFrame, _debugClock;
        int _frames;
        Vector3 _lastStep;

        public StoryRunner Runner => _runner;
        public Encounter Encounter => encounter;
        public GameInput Input => _input;
        public Hud Hud => hud;
        public CameraRig CameraRig => cameraRig;
        public CharacterCreation Creation => creation;
        /// <summary>Where the player is asked to walk, when the story waits for that.</summary>
        public Vector3? WalkGoal { get; private set; }
        /// <summary>The ending on screen, or null.</summary>
        public string EndingShown { get; private set; }

        public void Bind(Stage demoStage, PlayerController playerController, EnemyController enemyController, Companion eren,
            Mover villagerMover, Encounter fight, CameraRig rig, AudioDirector audioDirector, Effects effect, Hud screen, GameObject tag, CharacterCreation characterCreation)
        {
            creation = characterCreation;
            stage = demoStage;
            player = playerController;
            enemy = enemyController;
            companion = eren;
            villager = villagerMover;
            encounter = fight;
            cameraRig = rig;
            sound = audioDirector;
            effects = effect;
            hud = screen;
            villagerTag = tag;
        }

        // ------------------------------------------------------------ life cycle

        void Start()
        {
            Time.fixedDeltaTime = 1f / 60f;
            Time.timeScale = 1;
            _input = new GameInput();
            sound.Initialise(FindAnyObjectByType<AudioListener>());
            encounter.Initialise(player, enemy, companion);
            player.Initialise(_input, cameraRig, encounter);
            enemy.Initialise(encounter);
            companion.Initialise(encounter);
            cameraRig.Initialise(_input, player.Mover);
            hud.Initialise(_input, sound);
            creation.Initialise(hud, stage, player, companion, cameraRig, sound);
            companion.Mover.IgnoreCollisionWith(player.Mover);
            companion.Mover.IgnoreCollisionWith(enemy.Mover);

            hud.StartRequested += mode => StartCoroutine(Begin(mode));
            hud.ResumeRequested += () => SetPaused(false);
            hud.TitleRequested += Reload;
            hud.QuitRequested += Application.Quit;
            player.Swung += OnSwing;
            player.Dodged += () => sound.Play("sfx_player_move_dodge", Bus.Sfx, player.Mover.Position, 1, 0.03f);
            enemy.WindupStarted += OnEnemyWindup;
            enemy.StrikeStarted += () => sound.Play("sfx_enemy_body_attack", Bus.Sfx, enemy.Mover.Position);
            companion.Casting += OnCast;
            encounter.EnemyWasHit += OnEnemyHit;
            encounter.PlayerWasHit += OnPlayerHit;
            encounter.ArmourBroke += OnArmourBroke;

            Debug.Log($"Rust combat rules loaded, ABI {CombatSession.NativeAbiVersion}. Sounds loaded: {sound.LoadedClips}.");
            PlaceTitle();
        }

        void OnDestroy()
        {
            _input?.Dispose();
            AudioListener.volume = 1;
        }

        void Update()
        {
            bool pointer = hud.NeedsPointer;
            Cursor.lockState = pointer ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pointer;
            cameraRig.Enabled = !pointer && player.HasControl;
            if (_input.PausePressed && !_atTitle) SetPaused(!hud.IsPaused);
            if (_input.DebugPressed) _debug = !_debug;
            hud.SetBars(encounter.PlayerShare, encounter.HealthShare, encounter.ArmourShare);
            hud.SetCrosshair(encounter.IsFighting);
            Footsteps();
            DebugReadout();
        }

        void SetPaused(bool paused)
        {
            hud.ShowPause(paused, _atTitle);
            Time.timeScale = paused ? 0 : 1;
            AudioListener.pause = false;
        }

        static void Reload()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void PlaceTitle()
        {
            stage.SetNight(false);
            stage.DoorClosed = false;
            Place(player.Mover, stage.eveningPlayer);
            Place(companion.Mover, stage.eveningCompanion);
            SeatVillager();
            Place(enemy.Mover, stage.enemyHiding);
            enemy.Figure.Vanish = 1;
            enemy.ShoulderMarked = false;
            player.SetCombat(false);
            villagerTag.SetActive(false);
            sound.SetMusic(true, false);
            cameraRig.Shot(stage.titleCamera.position, stage.titleCamera.position + stage.titleCamera.forward);
            hud.ShowTitle(creation.HasSaved ? creation.Choices.name : null);
        }

        // ------------------------------------------------------------ story

        IEnumerator Begin(StartMode mode)
        {
            if (!_atTitle) yield break;
            _atTitle = false;
            string path = Path.Combine(Application.streamingAssetsPath, StoryFile);
            if (!File.Exists(path))
            {
                hud.HideTitle();
                yield return hud.Menu("ไม่พบไฟล์บท", $"วางไฟล์ {StoryFile} ใน StreamingAssets แล้วเปิดเกมใหม่", new[] { "กลับหน้าแรก" }, _ => Reload());
                yield break;
            }
            var script = StoryRunner.Parse(File.ReadAllText(path));
            foreach (var label in script.labels) _labels[label.key] = label.value;
            yield return hud.Fade(Palette.Night, 0, 1, 0.5f);
            hud.HideTitle();
            if (mode == StartMode.NewCharacter) yield return creation.Run();
            _playerName = creation.Choices.name;
            _runner = new StoryRunner(script, _playerName);
            cameraRig.EndTalk();
            if (mode == StartMode.Fight)
                while (_runner.Current.id != FightNode)
                {
                    var choices = _runner.Choices();
                    if (choices.Count > 0) _runner.Choose(choices[0]);
                    else _runner.Advance();
                }
            yield return PlayStory();
        }

        IEnumerator PlayStory()
        {
            while (true)
            {
                var node = _runner.Current;
                if (node.place != _place) yield return ChangePlace(node.place);
                if (node.id == LastChoiceNode) _lastChoice = _runner.Save();
                foreach (var line in _runner.Lines())
                {
                    if (!string.IsNullOrEmpty(line.cue))
                    {
                        hud.EndDialogue();
                        yield return Perform(line.cue);
                    }
                    else
                    {
                        Frame(line.who);
                        yield return hud.Say(DisplayName(line.who), Fill(line.text));
                    }
                }
                if (node.end)
                {
                    hud.EndDialogue();
                    yield return Ending(node);
                    continue;
                }
                var options = _runner.Choices();
                if (options.Count > 0)
                {
                    StoryChoice picked = null;
                    yield return hud.Choose(options, choice => picked = choice);
                    hud.EndDialogue();
                    _runner.Choose(picked);
                }
                else
                {
                    hud.EndDialogue();
                    _runner.Advance();
                }
            }
        }

        IEnumerator Ending(StoryNode node)
        {
            yield return hud.Fade(Palette.Night, 0, 0.75f, 1.2f);
            int choice = -1;
            EndingShown = node.id;
            yield return hud.Menu(Label("ending_" + node.id), "จบเดโมแล้ว ลองย้อนไปเลือกอีกทางเพื่อดูฉากจบอีกแบบได้",
                new[] { "ย้อนไปตอนที่ชื่อกำลังหาย", "เริ่มใหม่ตั้งแต่ต้น", "ออกจากเกม" }, i => choice = i);
            if (choice == 1) Reload();
            else if (choice == 2) Application.Quit();
            if (choice != 0)
            {
                yield return new WaitForSecondsRealtime(5);
                yield break;
            }
            EndingShown = null;
            _runner.Restore(_lastChoice);
            _place = null;
            _replay = true;
        }

        bool _replay;

        IEnumerator ChangePlace(string place)
        {
            _place = place;
            hud.HideEverything();
            yield return hud.Fade(Palette.Night, 1, 1, 0.1f);
            sound.SetForgetting(0);
            cameraRig.EndTalk();
            bool night = place != "evening";
            stage.SetNight(night);
            sound.SetNight(night);
            player.SetCombat(false);
            player.ResetRules();
            companion.Following = false;
            companion.Figure.Stance = Poses.Calm;
            if (_replay)
            {
                _replay = false;
                SetUpFight(marked: true);
                encounter.Restore(2);
            }
            else if (place == "evening")
            {
                Place(player.Mover, stage.eveningPlayer);
                Place(companion.Mover, stage.eveningCompanion);
                SeatVillager();
                cameraRig.SetAngles(stage.eveningPlayer.eulerAngles.y, 8);
            }
            else if (place == "night")
            {
                stage.DoorClosed = false;
                Place(player.Mover, stage.nightPlayer);
                Place(companion.Mover, stage.nightCompanion);
                Stand(villager, stage.nightVillager);
                Place(enemy.Mover, stage.enemyHiding);
                enemy.Figure.Vanish = 1;
                encounter.Restore(1);
                cameraRig.SetAngles(stage.nightPlayer.eulerAngles.y, 6);
            }
            else
            {
                stage.DoorClosed = false;
                enemy.Figure.Vanish = 1;
                enemy.SetScripted(true);
                Place(enemy.Mover, stage.enemyHiding);
                Place(player.Mover, stage.endPlayer);
                Place(companion.Mover, stage.endCompanion);
                Stand(villager, stage.endVillager);
                cameraRig.SetAngles(stage.endPlayer.eulerAngles.y, 6);
            }
            sound.SetMusic(place != "after", false);
            player.Figure.LookTarget = null;
            yield return new WaitForSeconds(0.4f);
            yield return hud.Fade(Palette.Night, 1, 0, 0.9f);
        }

        // ------------------------------------------------------------ cues

        IEnumerator Perform(string cue)
        {
            switch (cue)
            {
                case "meet_companion":
                    yield return WalkUpTo(companion.Mover, $"ไปหา{Label("companion")}");
                    break;
                case "meet_villager":
                    yield return WalkUpTo(villager, $"ไปหา{Label("villager")}ที่ม้านั่งหน้าโกดัง");
                    break;
                case "inspect_tag":
                    companion.Figure.Play(Poses.GiveHand);
                    yield return hud.InspectTag(Fill(Label("tag_front")), $"‘{Label("tag_back")}’");
                    break;
                case "knot_rhythm":
                    yield return hud.TieKnot();
                    break;
                case "give_tag":
                    player.Figure.Play(Poses.GiveHand);
                    yield return new WaitForSeconds(0.7f);
                    sound.Play("syn_rope", Bus.Sfx, 0.6f);
                    villagerTag.SetActive(true);
                    yield return hud.Notebook(Label("memory_title"), Label("memory_bond_" + _runner.Get(Label("memory_state"))), false);
                    break;
                case "bell":
                    yield return RingBell();
                    break;
                case "reveal":
                    companion.PlayCast();
                    yield return stage.ShowThreads(true, 1.4f);
                    break;
                case "enter":
                    yield return EnterGranary();
                    break;
                case "burst":
                    yield return EnemyBursts();
                    break;
                case "phase1":
                    yield return FightPhase(1, "ตีจากด้านที่เส้นขาวปรากฏ เพื่อทำลายเกราะ");
                    break;
                case "vanish":
                    yield return EnemyFades();
                    break;
                case "unseen_hit":
                    yield return UnseenHit();
                    break;
                case "phase2":
                    yield return EnemyReturns();
                    break;
                case "name_fade":
                    yield return NameFades();
                    break;
                case "counter":
                    yield return NameReturns();
                    yield return FinalBlow("กดโจมตีเพื่อสวนกลับ", 1.4f, 60);
                    break;
                case "burn":
                    yield return BurnMemory();
                    break;
                case "endure":
                    yield return Endure();
                    break;
                case "leap":
                    yield return EnemyLeaves();
                    break;
                default:
                    Debug.LogWarning($"The story asks for an unknown cue '{cue}'.");
                    break;
            }
        }

        IEnumerator WalkUpTo(Mover target, string objective)
        {
            cameraRig.EndTalk();
            player.HasControl = true;
            companion.Following = target != companion.Mover;
            hud.SetObjective(objective);
            hud.SetKeys("WASD เดิน   เมาส์ หันกล้อง\nE คุย   Esc ตั้งค่า");
            target.Figure.LookTarget = null;
            WalkGoal = target.Position;
            while (true)
            {
                bool near = Flat(target.Position - player.Mover.Position).magnitude < TalkRange;
                hud.SetPrompt(near ? "E  คุย" : null);
                if (near && !hud.IsPaused && (_input.InteractPressed || TalkRequested)) break;
                yield return null;
            }
            TalkRequested = false;
            WalkGoal = null;
            player.HasControl = false;
            hud.SetPrompt(null);
            hud.SetObjective(null);
            hud.SetKeys(null);
            yield return TurnTo(player.Mover, target.Position);
        }

        /// <summary>Lets a test talk without a keyboard.</summary>
        public bool TalkRequested { get; set; }

        IEnumerator RingBell()
        {
            for (int i = 0; i < 3; i++)
            {
                sound.Play("syn_bell", Bus.Sfx, stage.insideDoor.position + Vector3.up * 2, 1);
                cameraRig.Shake(0.05f);
                yield return new WaitForSeconds(i < 2 ? 0.62f : 1.3f);
            }
        }

        IEnumerator EnterGranary()
        {
            cameraRig.EndTalk();
            player.HasControl = true;
            companion.Following = true;
            hud.SetObjective("เข้าไปในโกดังข้าว");
            hud.SetKeys("WASD เดิน   เมาส์ หันกล้อง");
            WalkGoal = stage.insideDoor.position + Vector3.back;
            while (player.Mover.Position.z > stage.insideDoor.position.z) yield return null;
            WalkGoal = null;
            player.HasControl = false;
            hud.SetObjective(null);
            hud.SetKeys(null);
        }

        IEnumerator EnemyBursts()
        {
            Place(enemy.Mover, stage.fightEnemy);
            enemy.Figure.Vanish = 0;
            enemy.Figure.Play(Poses.Lunge);
            enemy.Push(Flat(player.Mover.Position - enemy.Mover.Position), 9f);
            effects.Dust(stage.fightEnemy.position + Vector3.up * 0.6f, 46);
            sound.Play("sfx_enemy_body_attack", Bus.Sfx, stage.fightEnemy.position);
            sound.Play("syn_shatter", Bus.Sfx, stage.fightEnemy.position, 0.5f);
            cameraRig.Shake(0.5f);
            cameraRig.Shot(ClampInside(player.Mover.Position + new Vector3(1.5f, 1.9f, 1.6f)), stage.fightEnemy.position + Vector3.up * 1.2f);
            stage.DoorClosed = true;
            yield return new WaitForSeconds(1.3f);
        }

        IEnumerator FightPhase(int phase, string objective)
        {
            sound.SetMusic(true, true);
            while (true)
            {
                cameraRig.EndTalk();
                Vector3 toEnemy = Flat(enemy.Mover.Position - player.Mover.Position);
                // High enough to see the enemy over the player's shoulder.
                cameraRig.SetAngles(Quaternion.LookRotation(toEnemy).eulerAngles.y, 17);
                player.Mover.FaceNow(toEnemy);
                hud.ShowPlayerPlate(_playerName);
                hud.ShowEnemyPlate(Label("enemy"));
                hud.SetObjective(objective);
                hud.SetKeys("คลิกซ้าย โจมตี (ต่อได้ 3 จังหวะ)\nSpace หลบ (ยกเลิกท่าโจมตีได้)\nEsc ตั้งค่า   F1 ข้อมูลระบบ");
                yield return encounter.Fight(phase);
                hud.SetObjective(null);
                hud.SetKeys(null);
                if (!encounter.PlayerForgotten) yield break;
                yield return Forgotten();
                SetUpFight(marked: phase > 1);
                encounter.Restore(phase);
                yield return hud.Fade(Palette.Cloud, 1, 0, 0.6f);
            }
        }

        /// <summary>Losing is being forgotten, so nothing here shows an injury.</summary>
        IEnumerator Forgotten()
        {
            player.Figure.Play(Poses.Kneel, holdLast: true);
            sound.SetForgetting(1);
            sound.Play("syn_fading", Bus.Ui);
            for (float t = 0; t < 1; t += Time.deltaTime / 1.4f)
            {
                hud.PlayerNameOpacity = 1 - t;
                yield return null;
            }
            yield return hud.Fade(Palette.Cloud, 0, 1, 0.8f);
            hud.HideCombat();
            yield return hud.Menu("ไม่มีใครจำชื่อคุณได้", $"{Label("companion")}ยังกำป้ายของคุณไว้ ลองอีกครั้ง", new[] { "กลับไปสู้" }, _ => { });
            hud.PlayerNameOpacity = 1;
            sound.SetForgetting(0);
        }

        void SetUpFight(bool marked)
        {
            Place(player.Mover, stage.fightPlayer);
            Place(companion.Mover, stage.fightCompanion);
            Place(enemy.Mover, stage.fightEnemy);
            enemy.Figure.Vanish = 0;
            enemy.Figure.Stop();
            enemy.ShoulderMarked = marked;
            player.ResetRules();
            player.SetCombat(true);
            stage.DoorClosed = true;
        }

        IEnumerator EnemyFades()
        {
            if (enemy.Figure.Vanish > 0.9f) yield break;     // coming back after a wrong answer
            enemy.SetScripted(true);
            player.HasControl = false;
            sound.Play("syn_fading", Bus.Ui);
            for (float t = 0; t < 1; t += Time.deltaTime / 2.6f)
            {
                hud.EnemyPlateOpacity = 1 - Mathf.Clamp01(t * 1.8f);
                enemy.Figure.Vanish = Mathf.Clamp01(t * 1.6f - 0.6f);
                sound.SetForgetting(t * 0.7f);
                yield return null;
            }
            enemy.Figure.Vanish = 1;
            enemy.ShoulderMarked = false;
            encounter.HideEnemy(true);
            hud.EnemyPlateOpacity = 0;
        }

        IEnumerator UnseenHit()
        {
            cameraRig.EndTalk();
            sound.Play("sfx_enemy_body_warn", Bus.Sfx);
            yield return new WaitForSeconds(0.5f);
            encounter.ScriptedHit(12);
            yield return new WaitForSeconds(0.8f);
        }

        IEnumerator EnemyReturns()
        {
            if (enemy.Figure.Vanish > 0.5f)
            {
                enemy.ShoulderMarked = true;
                sound.SetForgetting(0);
                sound.Play("syn_line_cut", Bus.Sfx, 0.7f);
                for (float t = 0; t < 1; t += Time.deltaTime / 0.7f)
                {
                    enemy.Figure.Vanish = 1 - t;
                    yield return null;
                }
                enemy.Figure.Vanish = 0;
            }
            encounter.HideEnemy(false);
            player.Figure.WeaponShown = true;
            yield return FightPhase(2, "มันกลับมาแล้ว อย่าให้มันหายไปอีก");
        }

        IEnumerator NameFades()
        {
            sound.SetMusic(false, true);
            enemy.SetScripted(true);
            // The partner steps between the enemy and the companion.
            Vector3 toEnemy = Flat(enemy.Mover.Position - player.Mover.Position).normalized;
            player.Mover.Warp(encounter.ClampToArena(enemy.Mover.Position - toEnemy * 1.5f), Quaternion.LookRotation(toEnemy).eulerAngles.y);
            enemy.Mover.FaceNow(-toEnemy);
            enemy.Mover.Hold();
            enemy.Figure.Play(Poses.TouchName, holdLast: true);
            Stand(villager, stage.doorVillager);
            ShowTouch();
            hud.ShowPlayerPlate(_playerName);
            sound.Play("syn_fading", Bus.Ui);
            for (float t = 0; t < 1; t += Time.deltaTime / 2.4f)
            {
                hud.PlayerNameOpacity = Mathf.Lerp(1, 0.18f, t);
                sound.SetForgetting(t * 0.8f);
                yield return null;
            }
            encounter.Suspend(true);
            sound.Play("syn_heartbeat", Bus.Ui);
        }

        void ShowTouch()
        {
            Vector3 toEnemy = Flat(enemy.Mover.Position - player.Mover.Position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toEnemy);
            Vector3 middle = player.Mover.Position + toEnemy * 0.7f + Vector3.up * 1.35f;
            if (Vector3.Dot(side, middle) > 0) side = -side;      // from the open middle of the room
            player.Figure.WeaponShown = true;
            cameraRig.Shot(ClampInside(middle + side * 2.6f - toEnemy * 0.9f), middle);
        }

        IEnumerator NameReturns()
        {
            ShowTouch();
            encounter.Suspend(false);
            sound.SetForgetting(0);
            sound.Play("ui_memory_item_gain", Bus.Ui);
            effects.Memory(player.Mover.Position + Vector3.up * 1.4f, 40);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.7f)
            {
                hud.PlayerNameOpacity = Mathf.Lerp(0.18f, 1, t);
                yield return null;
            }
            hud.PlayerNameOpacity = 1;
        }

        IEnumerator FinalBlow(string prompt, float shake, int shards)
        {
            hud.SetPrompt(prompt);
            yield return hud.WaitForContinue();
            hud.SetPrompt(null);
            player.Figure.Play(Poses.Attack(2, player.Config.attack3));
            sound.Play("sfx_weapon_sword_finisher", Bus.Sfx, player.Mover.Position);
            yield return new WaitForSeconds(player.Config.attack3.startup / 60f);
            Vector3 at = enemy.Mover.Position + Vector3.up * 1.4f;
            effects.Hit(at, Vector3.up, true, true);
            for (int i = 0; i < shards / 20; i++) effects.ArmourBreak(at);
            sound.Play("syn_line_cut", Bus.Sfx, at);
            sound.Play("sfx_enemy_body_hurt", Bus.Sfx, at);
            cameraRig.Shake(shake);
            enemy.Push(player.Mover.Forward, 11f);
            enemy.Figure.Play(Poses.Stagger);
            yield return new WaitForSeconds(1.1f);
        }

        IEnumerator BurnMemory()
        {
            encounter.Suspend(false);
            sound.SetForgetting(0.4f);
            player.Figure.Play(Poses.Reach, holdLast: true);
            for (int i = 0; i < 6; i++)
            {
                effects.Memory(player.Mover.Position + Vector3.up * 1.5f, 14);
                yield return new WaitForSeconds(0.16f);
            }
            yield return FinalBlow("กดโจมตีเพื่อเผาความทรงจำ", 2.4f, 140);
            sound.SetForgetting(0);
            hud.PlayerNameOpacity = 1;
            yield return hud.Notebook(Label("memory_title"), Label("memory_bond_" + _runner.Get(Label("memory_state"))), true);
        }

        IEnumerator Endure()
        {
            encounter.Suspend(false);
            player.Figure.Play(Poses.Kneel, holdLast: true);
            effects.Memory(player.Mover.Position + Vector3.up * 1.3f, 50);
            sound.Play("syn_heartbeat", Bus.Ui);
            yield return new WaitForSeconds(1.4f);
            sound.SetForgetting(0);
            hud.PlayerNameOpacity = 1;
            yield return hud.Notebook(Label("memory_title"), Label("memory_bond_" + _runner.Get(Label("memory_state"))), true);
            player.Figure.Stop();
        }

        IEnumerator EnemyLeaves()
        {
            Vector3 from = enemy.Mover.Position;
            Vector3 middle = Vector3.Lerp(from, player.Mover.Position, 0.5f);
            Vector3 side = Vector3.Cross(Vector3.up, Flat(player.Mover.Position - from)).normalized;
            if (Vector3.Dot(side, middle) > 0) side = -side;
            cameraRig.Shot(ClampInside(middle + side * 4.6f + Vector3.up * 1.1f), Vector3.Lerp(middle + Vector3.up, stage.roofGap.position, 0.4f));
            enemy.Figure.Play(Poses.Leap, holdLast: true);
            sound.Play("sfx_enemy_body_warn", Bus.Sfx, from);
            yield return new WaitForSeconds(0.5f);
            effects.Dust(from, 24);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.75f)
            {
                Vector3 p = Vector3.Lerp(from, stage.roofGap.position, t);
                p.y = Mathf.Lerp(from.y, stage.roofGap.position.y, Ease.OutCubic(t));
                enemy.Mover.Warp(p, enemy.Mover.Yaw);
                enemy.Figure.Vanish = Mathf.Clamp01(t * 2 - 1);
                yield return null;
            }
            enemy.Figure.Vanish = 1;
            enemy.ShoulderMarked = false;
            Place(enemy.Mover, stage.enemyHiding);
            sound.Play("sfx_enemy_body_die", Bus.Sfx, stage.roofGap.position, 0.6f);
            StartCoroutine(stage.ShowThreads(false, 2f));
            hud.HideCombat();
        }

        // ------------------------------------------------------------ feedback

        void OnSwing(uint step)
        {
            sound.Play(step == 2 ? "sfx_weapon_sword_finisher" : "sfx_weapon_sword_swing", Bus.Sfx, player.Mover.Position, 1, 0.03f);
        }

        void OnEnemyWindup()
        {
            sound.Play("sfx_enemy_body_warn", Bus.Sfx, enemy.Mover.Position);
            sound.Duck(Bus.Ambience, -8, 0.6f);
            sound.Duck(Bus.Music, -8, 0.6f);
        }

        void OnCast()
        {
            sound.Play("sfx_eren_spell_cast", Bus.Sfx, companion.Mover.Position);
            sound.Play("vo_eren_a_effort", Bus.Voice, companion.Mover.Position);
            sound.Duck(Bus.Ambience, -12, 1.2f);
        }

        void OnEnemyHit(uint step, bool onLine, Vector3 at)
        {
            Vector3 away = at - (player.Mover.Position + Vector3.up);
            effects.Hit(at, away, onLine, step == 2);
            sound.Play("sfx_weapon_sword_hit", Bus.Sfx, at, onLine ? 1 : 0.6f, 0.03f);
            if (onLine) sound.Play("syn_line_cut", Bus.Sfx, at, 0.8f, 0.05f);
            if (step == 2) sound.Play("sfx_enemy_body_hurt", Bus.Sfx, at);
            cameraRig.Shake(step == 2 ? 0.45f : onLine ? 0.2f : 0.1f);
        }

        void OnPlayerHit(Vector3 at)
        {
            effects.PlayerHurt(at);
            effects.Memory(at, 12);
            sound.Play("sfx_weapon_sword_hit", Bus.Sfx, at, 0.8f);
            sound.Play("vo_eren_a_surprise", Bus.Voice, companion.Mover.Position, 0.8f);
            cameraRig.Shake(0.7f);
        }

        void OnArmourBroke()
        {
            effects.ArmourBreak(enemy.Mover.Position + Vector3.up * 1.4f);
            sound.Play("syn_shatter", Bus.Sfx, enemy.Mover.Position);
            sound.Play("sfx_enemy_body_hurt", Bus.Sfx, enemy.Mover.Position);
            cameraRig.Shake(1.1f);
            hud.CallOut("เกราะแตกแล้ว", 1.6f);
        }

        void Footsteps()
        {
            Vector3 position = player.Mover.Position;
            _stepDistance += Flat(position - _lastStep).magnitude;
            _lastStep = position;
            if (player.Snapshot.action != CombatAction.Idle || player.Figure.Speed < 0.6f) _stepDistance = 0;
            if (_stepDistance < (player.InCombat ? 1.25f : 1.05f)) return;
            _stepDistance = 0;
            bool inside = position.z < stage.insideDoor.position.z + 1;
            sound.Play(inside ? "sfx_player_foot_stone" : "sfx_player_foot_dirt", Bus.Sfx, position, 0.7f, 0.03f);
        }

        void DebugReadout()
        {
            if (!_debug)
            {
                hud.SetDebug(null);
                return;
            }
            _frames++;
            _debugClock += Time.unscaledDeltaTime;
            _slowestFrame = Mathf.Max(_slowestFrame, Time.unscaledDeltaTime);
            if (_debugClock < 0.5f) return;
            var state = player.Snapshot;
            hud.SetDebug($"{_frames / _debugClock:0} fps   ช้าสุด {_slowestFrame * 1000:0.0} ms   Rust ABI {CombatSession.NativeAbiVersion}   "
                + $"{state.action} {state.comboStep + 1}   เสียง {sound.LoadedClips} ไฟล์");
            _frames = 0;
            _debugClock = _slowestFrame = 0;
        }

        // ------------------------------------------------------------ helpers

        string Label(string key) => _labels.TryGetValue(key, out string value) ? value : key;

        string Fill(string text) => text.Replace(StoryRunner.PlayerNameToken, Hud.Plain(_playerName));

        string DisplayName(string who) => who == Label("partner") ? _playerName : who;

        void Frame(string who)
        {
            if (string.IsNullOrEmpty(who)) return;
            Mover speaker = who == Label("companion") ? companion.Mover : who == Label("villager") ? villager : who == Label("enemy") ? enemy.Mover : null;
            if (!encounter.IsHeld) player.Figure.WeaponShown = false;     // or the blade fills the close shot
            if (encounter.IsHeld)
            {
                // Time has stopped for the fighters; only someone calling from the door can cut in.
                if (speaker != villager) return;
                villager.Figure.Play(Poses.Shout);
                Transform door = stage.doorVillager;
                cameraRig.Shot(door.position + door.forward * 2.6f + door.right * 0.5f + Vector3.up * 1.45f, door.position + Vector3.up * 1.4f);
                return;
            }
            if (speaker == null)
            {
                Mover other = _place == "evening" ? villager : companion.Mover;
                player.Figure.LookTarget = null;
                cameraRig.Talk(other.Position, player.Mover.Position, player.Mover.Height);
                return;
            }
            speaker.Figure.LookTarget = player.Figure.transform;
            player.Mover.FaceNow(speaker.Position - player.Mover.Position);
            if (speaker == companion.Mover) speaker.FaceNow(player.Mover.Position - speaker.Position);
            cameraRig.Talk(player.Mover.Position, speaker.Position, speaker == villager && _place == "evening" ? 1.25f : speaker.Height);
        }

        void SeatVillager()
        {
            Place(villager, stage.bench);
            villager.Figure.Stance = Poses.Sit;
        }

        static void Stand(Mover mover, Transform mark)
        {
            Place(mover, mark);
            mover.Figure.Stance = Poses.Calm;
        }

        static void Place(Mover mover, Transform mark) => mover.Warp(mark.position, mark.eulerAngles.y);

        IEnumerator TurnTo(Mover mover, Vector3 target)
        {
            for (int i = 0; i < 18; i++)
            {
                mover.TurnToward(target - mover.Position, 560);
                yield return new WaitForFixedUpdate();
            }
        }

        Vector3 ClampInside(Vector3 point)
        {
            Vector3 clamped = encounter.ClampToArena(point);
            clamped.y = Mathf.Clamp(point.y, 0.6f, 3.4f);
            return clamped;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
