using System.Collections;
using System.Collections.Generic;
using System.IO;
using MemoryWeaver.Story;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// The opening scene in which the player's partner takes shape: a hollow outline that fills in
    /// as the player decides. Holds the finished character for the rest of the game.
    /// </summary>
    public sealed class CharacterCreation : MonoBehaviour
    {
        const string StoryFile = "Local/creator.json";

        [SerializeField] TextAsset optionsFile;
        [SerializeField] PartnerLook look;
        [SerializeField] LineRenderer[] threads;

        readonly HashSet<string> _hollow = new();
        CharacterOptions _options;
        CreatorPanel _panel;
        Hud _hud;
        Stage _stage;
        PlayerController _player;
        Companion _companion;
        CameraRig _camera;
        AudioDirector _sound;
        float _yaw, _threadsShown;

        public CharacterChoices Choices { get; private set; }
        public bool HasSaved { get; private set; }
        public CreatorPanel Panel => _panel;

        public void Bind(TextAsset options, PartnerLook partnerLook, LineRenderer[] outlineThreads)
        {
            optionsFile = options;
            look = partnerLook;
            threads = outlineThreads;
        }

        public void Initialise(Hud hud, Stage stage, PlayerController player, Companion companion, CameraRig rig, AudioDirector sound)
        {
            _hud = hud;
            _stage = stage;
            _player = player;
            _companion = companion;
            _camera = rig;
            _sound = sound;
            _options = CharacterOptions.Parse(optionsFile.text);
            var saved = CharacterChoices.Load(_options);
            HasSaved = saved != null;
            Choices = saved ?? CharacterChoices.Default(_options);
            look.Apply(Choices, _options, _hollow);
            _panel = hud.CreateCreatorPanel(_options);
            _panel.Changed += choices =>
            {
                Choices = choices;
                look.Apply(Choices, _options, _hollow);
            };
            _panel.Turned += degrees => Turn(_yaw + degrees);
            _panel.VoiceSampled += SampleVoice;
        }

        /// <summary>Plays the scene. Without its local story file the options are shown without dialogue.</summary>
        public IEnumerator Run()
        {
            string path = Path.Combine(Application.streamingAssetsPath, StoryFile);
            var runner = new StoryRunner(File.Exists(path) ? StoryRunner.Parse(File.ReadAllText(path)) : Fallback(), Choices.name);
            Choices = CharacterChoices.Default(_options);
            foreach (string category in CharacterOptions.Categories) _hollow.Add(category);
            look.Apply(Choices, _options, _hollow);
            _panel.Begin(Choices);
            Stand();
            _threadsShown = 1;
            yield return _hud.Fade(Palette.Night, 1, 0, 0.9f);

            var visited = new Stack<StorySave>();
            var heard = new HashSet<string>();
            while (true)
            {
                var node = runner.Current;
                if (heard.Add(node.id))
                    foreach (var line in runner.Lines())
                    {
                        Frame(node.open, line.who);
                        yield return _hud.Say(line.who, line.text.Replace(StoryRunner.PlayerNameToken, Hud.Plain(Choices.name)));
                    }
                _hud.EndDialogue();
                if (node.end) break;
                if (node.open.Length > 0)
                {
                    foreach (string category in node.open) _hollow.Remove(category);
                    look.Apply(Choices, _options, _hollow);
                    Frame(node.open, null);
                    _sound.Play("syn_line_cut", Bus.Sfx, 0.35f);
                    var step = CreatorStep.Next;
                    yield return _panel.Edit(node.name, node.open, picked => step = picked);
                    Choices = _panel.Choices;
                    if (step == CreatorStep.UseDefaults)
                    {
                        Choices = CharacterChoices.Default(_options);
                        break;
                    }
                    if (step == CreatorStep.Back)
                    {
                        if (visited.Count > 0) runner.Restore(visited.Pop());
                        continue;
                    }
                    visited.Push(runner.Save());
                }
                runner.Advance();
            }
            _hollow.Clear();
            look.Apply(Choices, _options, _hollow);
            Choices.Save();
            HasSaved = true;
            _threadsShown = 0;
            yield return _hud.Fade(Palette.Night, 0, 1, 0.8f);
        }

        void Stand()
        {
            Transform spot = _stage.creatorPlayer;
            Turn(spot.eulerAngles.y);
            _companion.Mover.Warp(_stage.creatorCompanion.position, _stage.creatorCompanion.eulerAngles.y);
            _companion.Figure.LookTarget = _player.Figure.transform;
            _player.Figure.LookTarget = null;
        }

        void Turn(float yaw)
        {
            _yaw = yaw;
            _player.Mover.Warp(_stage.creatorPlayer.position, yaw);
        }

        /// <summary>The figure stands left of the option panel; faces and hair get a closer look.</summary>
        void Frame(string[] open, string speaker)
        {
            Transform spot = _stage.creatorPlayer;
            if (!string.IsNullOrEmpty(speaker) && open.Length == 0)
            {
                _camera.Shot(spot.position + spot.forward * 4.2f + Vector3.up * 1.35f, (spot.position + _companion.Mover.Position) / 2 + Vector3.up * 1.05f);
                return;
            }
            bool isClose = System.Array.Exists(open, c => c is CharacterOptions.Face or CharacterOptions.Hair);
            float distance = isClose ? 1.9f : 4.4f, height = isClose ? 1.55f : 0.95f;
            Vector3 beside = spot.right * (isClose ? -0.36f : -0.45f);
            _camera.Shot(spot.position + spot.forward * distance + Vector3.up * (height + 0.08f) + beside, spot.position + Vector3.up * height + beside);
        }

        void SampleVoice(string id) => _sound.Play("vo_partner_" + id + "_effort", Bus.Voice);

        void Update()
        {
            if (_stage == null) return;
            foreach (var thread in threads)
            {
                thread.enabled = _threadsShown > 0;
                if (!thread.enabled) continue;
                int index = thread.transform.GetSiblingIndex();
                Vector3 centre = _stage.creatorPlayer.position;
                for (int i = 0; i < thread.positionCount; i++)
                {
                    float t = i / (thread.positionCount - 1f);
                    float angle = t * 7.5f + index * 1.3f + Time.time * (0.35f + index * 0.06f);
                    float radius = 0.46f + 0.10f * Mathf.Sin(t * 9 + index + Time.time * 0.8f);
                    thread.SetPosition(i, centre + new Vector3(Mathf.Cos(angle) * radius, t * 1.85f, Mathf.Sin(angle) * radius));
                }
            }
        }

        static StoryScript Fallback() => new()
        {
            start = "body",
            nodes = new[]
            {
                Step("body", "รูปร่าง", "face", CharacterOptions.Body),
                Step("face", "ใบหน้า", "hair", CharacterOptions.Face, CharacterOptions.Skin, CharacterOptions.Eyes),
                Step("hair", "ทรงผม", "outfit", CharacterOptions.Hair, CharacterOptions.HairColor),
                Step("outfit", "เสื้อผ้า", "voice", CharacterOptions.OutfitColor),
                Step("voice", "เสียงออกแรง", "name", CharacterOptions.Voice),
                Step("name", "ชื่อ", "done", CharacterOptions.Name),
                new StoryNode { id = "done", end = true },
            },
        };

        static StoryNode Step(string id, string title, string next, params string[] open) =>
            new() { id = id, name = title, to = next, open = open };
    }
}
