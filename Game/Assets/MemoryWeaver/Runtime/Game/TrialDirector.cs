using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MemoryWeaver.Game
{
    /// <summary>Runs one fight against a creature in the village at night, again and again. Needs no story file.</summary>
    public sealed class TrialDirector : MonoBehaviour
    {
        const string CreatureName = "สัตว์ร้าย";
        static readonly Vector3 PlayerStart = new(0, -0.36f, 14.5f), CompanionStart = new(1.6f, -0.36f, 12.5f), CreatureStart = new(0, -0.36f, 21.5f);

        [SerializeField] Stage stage;
        [SerializeField] PlayerController player;
        [SerializeField] CreatureController creature;
        [SerializeField] Companion companion;
        [SerializeField] Encounter encounter;
        [SerializeField] CameraRig cameraRig;
        [SerializeField] AudioDirector sound;
        [SerializeField] Effects effects;
        [SerializeField] Hud hud;
        [SerializeField] CharacterCreation creation;

        GameInput _input;
        GameSettings _settings;
        FightFeedback _feedback;

        public GameInput Input => _input;

        public void Bind(Stage place, PlayerController playerController, CreatureController foe, Companion eren, Encounter fight, CameraRig rig,
            AudioDirector audioDirector, Effects effect, Hud screen, CharacterCreation characterCreation)
        {
            stage = place;
            player = playerController;
            creature = foe;
            companion = eren;
            encounter = fight;
            cameraRig = rig;
            sound = audioDirector;
            effects = effect;
            hud = screen;
            creation = characterCreation;
        }

        void Start()
        {
            Time.fixedDeltaTime = 1f / 60f;
            Time.timeScale = 1;
            _input = new GameInput();
            sound.Initialise(FindAnyObjectByType<AudioListener>());
            encounter.Initialise(player, creature, companion);
            player.Initialise(_input, cameraRig, encounter);
            creature.Initialise(encounter);
            companion.Initialise(encounter);
            cameraRig.Initialise(_input, player.Mover);
            _settings = GameSettings.Load();
            ApplySettings();
            hud.Initialise(_input, sound, _settings);
            creation.Initialise(hud, stage, player, companion, cameraRig, sound);
            companion.Mover.IgnoreCollisionWith(player.Mover);
            companion.Mover.IgnoreCollisionWith(creature.Mover);
            hud.ResumeRequested += () => SetPaused(false);
            hud.TitleRequested += () => SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            hud.QuitRequested += Application.Quit;
            hud.SettingsChanged += ApplySettings;
            _feedback = gameObject.AddComponent<FightFeedback>();
            _feedback.Initialise(player, creature, companion, encounter, cameraRig, sound, effects, hud);
            hud.HideTitle();
            stage.SetNight(true);
            stage.DoorClosed = true;
            sound.SetNight(true);
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            Time.timeScale = 1;
            _settings?.Save();
            _input?.Dispose();
        }

        void Update()
        {
            bool pointer = hud.NeedsPointer;
            Cursor.lockState = pointer ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pointer;
            cameraRig.Enabled = !pointer && player.HasControl;
            if (_input.PausePressed) SetPaused(!hud.IsPaused);
            hud.SetBars(encounter.PlayerShare, encounter.HealthShare, encounter.ArmourShare);
            hud.SetCrosshair(encounter.IsFighting);
        }

        IEnumerator Run()
        {
            while (true)
            {
                player.Mover.Warp(PlayerStart, 0);
                companion.Mover.Warp(CompanionStart, 0);
                creature.Mover.Warp(CreatureStart, 180);
                player.ResetRules();
                // The second set of rules: no armour, and no weak line to wait for.
                encounter.Restore(2);
                cameraRig.EndTalk();
                cameraRig.SetAngles(0, 17);
                hud.ShowPlayerPlate(creation.Choices.name);
                hud.ShowEnemyPlate(CreatureName);
                hud.SetKeys("คลิกซ้าย โจมตี (ต่อได้ 3 จังหวะ)\nคลิกขวา ปัด (กดเมื่อปากของมันวาบ)\nSpace หลบ (ยกเลิกท่าโจมตีได้)\nEsc ตั้งค่า");
                sound.SetMusic(true, true);
                yield return encounter.Fight(2);
                hud.HideCombat();
                sound.SetMusic(false, false);
                string result = encounter.PlayerForgotten ? "ครั้งนี้มันชนะ" : "มันยอมถอยแล้ว";
                yield return hud.Menu(result, "", new[] { "สู้อีกครั้ง" }, _ => { });
            }
        }

        void ApplySettings()
        {
            FindAnyObjectByType<RenderBudget>().Apply(_settings);
            foreach (Bus bus in System.Enum.GetValues(typeof(Bus))) sound.SetVolume(bus, _settings[bus] / 100f);
            _input.Sensitivity = _settings.MouseSpeed / 100f;
        }

        void SetPaused(bool paused)
        {
            _feedback.EndSlow();
            hud.ShowPause(paused);
            if (!paused) _settings.Save();
            Time.timeScale = paused ? 0 : 1;
        }
    }
}
