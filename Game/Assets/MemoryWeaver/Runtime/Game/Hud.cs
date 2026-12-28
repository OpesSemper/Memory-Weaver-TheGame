using System;
using System.Collections;
using System.Collections.Generic;
using MemoryWeaver.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace MemoryWeaver.Game
{
    public enum StartMode { Story, NewCharacter, Fight }

    /// <summary>Every screen of the demo. Built in code, styled by Hud.uss.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Hud : MonoBehaviour
    {
        const float LettersPerSecond = 46f;

        VisualElement _root, _dialogue, _choices, _playerPlate, _enemyPlate, _playerFill, _healthFill, _armourFill, _armourBar, _crosshair;
        VisualElement _playerTrail, _healthTrail, _armourTrail, _combo, _banner, _flash;
        VisualElement _title, _modal, _fade, _pause;
        Label _speaker, _line, _more, _playerName, _enemyName, _objective, _keys, _prompt, _callout, _debug, _comboCount, _bannerTitle, _bannerText;
        Button _continueButton;
        CreatorPanel _creator;
        GameInput _input;
        AudioDirector _audio;
        bool _continue;
        readonly DelayedBar _playerDrain = new(), _healthDrain = new(), _armourDrain = new();
        DamageNumbers _numbers;
        Camera _camera;
        float _calloutLeft, _bannerLeft, _flashLevel, _comboPop;
        int _shownCombo;

        public event Action<StartMode> StartRequested;
        public event Action ResumeRequested, TitleRequested, QuitRequested;
        /// <summary>The player changed a setting. DisplayChanged is for the size of the screen or window.</summary>
        public event Action SettingsChanged, DisplayChanged;

        /// <summary>True while a screen needs the mouse pointer.</summary>
        public bool NeedsPointer => IsShown(_title) || IsShown(_choices) || IsShown(_modal) && _modalNeedsPointer || IsShown(_pause) || _creator is { IsOpen: true };
        bool _modalNeedsPointer;

        public bool IsPaused => IsShown(_pause);
        public bool IsWaitingForContinue { get; private set; }
        public IReadOnlyList<VisualElement> OpenChoices { get; private set; } = Array.Empty<VisualElement>();

        public void Initialise(GameInput input, AudioDirector audioDirector, GameSettings settings)
        {
            _input = input;
            _audio = audioDirector;
            BuildPause(settings);
        }

        /// <summary>Starts the game as the title buttons do. Used by tests.</summary>
        public void RequestStart(StartMode mode) => StartRequested?.Invoke(mode);

        /// <summary>What a click on the dialogue box does. Also used by tests.</summary>
        public void Continue() => _continue = true;

        void Awake()
        {
            var screen = GetComponent<UIDocument>().rootVisualElement;
            screen.AddToClassList("root");
            _root = Add(screen, "fill");
            StartCoroutine(HudFont.Apply(screen, _root));
            BuildCombat();
            BuildDialogue();
            _flash = Add(_root, "fill", "flash");
            _flash.pickingMode = PickingMode.Ignore;
            _fade = Add(_root, "fill");
            _fade.pickingMode = PickingMode.Ignore;
            // Above the fade, which stays half dark behind the ending menu.
            _modal = Add(_root, "fill", "shade", "center");
            BuildTitle();
            _pause = Add(_root, "fill", "shade", "center");
            _debug = Text(_root, "", "debug");
            foreach (var element in new[] { _modal, _pause, _debug, _dialogue, _choices, _playerPlate, _enemyPlate, _crosshair, _objective, _prompt, _callout, _keys, _combo, _banner })
                Show(element, false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_calloutLeft > 0 && (_calloutLeft -= dt) <= 0) Show(_callout, false);
            if (_bannerLeft > 0)
            {
                _bannerLeft -= dt;
                _banner.style.opacity = Mathf.Clamp01(_bannerLeft / 0.35f);
                if (_bannerLeft <= 0) Show(_banner, false);
            }
            if (_flashLevel > 0) _flash.style.opacity = _flashLevel = Mathf.MoveTowards(_flashLevel, 0, dt * 1.6f);
            if (_comboPop > 0)
            {
                _comboPop = Mathf.MoveTowards(_comboPop, 0, dt * 3f);
                _comboCount.style.scale = new Scale(Vector2.one * (1 + _comboPop));
            }
            if (!_camera) _camera = Camera.main;
            _numbers.Update(_camera, dt);
        }

        // ------------------------------------------------------------ building

        void BuildTitle()
        {
            _title = Add(_root, "fill", "title");
            var card = Add(_title, "title-card");
            Text(card, "Memory Weaver", "title-name");
            Text(card, "เดโมทดสอบระบบ", "title-sub");
            _continueButton = NewButton(card, "", () => StartRequested?.Invoke(StartMode.Story));
            NewButton(card, "สร้างตัวละครใหม่", () => StartRequested?.Invoke(StartMode.NewCharacter));
            NewButton(card, "ข้ามไปการต่อสู้", () => StartRequested?.Invoke(StartMode.Fight));
            NewButton(card, "ตั้งค่า", () => ShowPause(true, fromTitle: true));
            NewButton(card, "ออกจากเกม", () => QuitRequested?.Invoke());
        }

        void BuildDialogue()
        {
            _dialogue = Add(_root, "dialogue");
            _speaker = Text(_dialogue, "", "speaker");
            _line = Text(_dialogue, "", "line");
            _more = Text(_dialogue, "คลิก หรือ E", "more");
            _dialogue.RegisterCallback<ClickEvent>(_ => Continue());
            _choices = Add(_root, "choices");
        }

        void BuildCombat()
        {
            _numbers = new DamageNumbers(Add(_root, "fill"));
            _playerPlate = Add(_root, "player-plate");
            _playerName = Text(_playerPlate, "", "player-name");
            _playerFill = Bar(_playerPlate, false, null, out _, out _playerTrail);
            _enemyPlate = Add(_root, "enemy-plate");
            _enemyName = Text(_enemyPlate, "", "enemy-name");
            _healthFill = Bar(_enemyPlate, false, "bar-fill--enemy", out _, out _healthTrail);
            _armourFill = Bar(_enemyPlate, true, "bar-fill--armour", out _armourBar, out _armourTrail);
            _armourTrail.AddToClassList("bar-trail--armour");
            _objective = Text(_root, "", "objective");
            _keys = Text(_root, "", "keys");
            _prompt = Text(_root, "", "prompt");
            _callout = Text(_root, "", "callout");
            _crosshair = Add(_root, "crosshair");
            _combo = Add(_root, "combo");
            _comboCount = Text(_combo, "", "combo-count");
            Text(_combo, "คอมโบ", "combo-label");
            _banner = Add(_root, "banner");
            _bannerTitle = Text(_banner, "", "banner-title");
            _bannerText = Text(_banner, "", "banner-text");
        }

        void BuildPause(GameSettings settings)
        {
            var panel = Add(_pause, "panel", "panel--wide");
            Text(panel, "ตั้งค่า", "panel-title");
            var columns = Add(panel, "columns");

            var picture = Add(columns, "column");
            Text(picture, "ภาพ", "column-title");
            void Changed() => SettingsChanged?.Invoke();
            void Resized() => DisplayChanged?.Invoke();
            Choice(picture, "resolution", "ความละเอียด", Resolutions(), size => size == Vector2Int.zero ? "ตามจอ" : $"{size.x} × {size.y}",
                () => settings.Resolution, v => settings.Resolution = v, Resized);
            Choice(picture, "display-mode", "การแสดงผล", new[] { DisplayMode.Fullscreen, DisplayMode.Window }, v => v == DisplayMode.Window ? "หน้าต่าง" : "เต็มจอ",
                () => settings.Mode, v => settings.Mode = v, Resized);
            Choice(picture, "vsync", "VSync", Switch, OnOff, () => settings.VSync, v => settings.VSync = v, Changed);
            Choice(picture, "frame-limit", "จำกัดเฟรม (ปิด VSync)", new[] { 0, 30, 60, 120, 144 }, v => v == 0 ? "ไม่จำกัด" : $"{v} fps",
                () => settings.FrameLimit, v => settings.FrameLimit = v, Changed);
            Choice(picture, "render-scale", "ความคมภาพ 3D", new[] { 50, 60, 70, 80, 90, 100 }, v => $"{v}%",
                () => settings.RenderScale, v => settings.RenderScale = v, Changed);
            Choice(picture, "shadows", "เงา", new[] { Detail.Low, Detail.Medium, Detail.High }, v => v switch { Detail.Low => "ต่ำ", Detail.Medium => "กลาง", _ => "สูง" },
                () => settings.Shadows, v => settings.Shadows = v, Changed);
            Choice(picture, "anti-aliasing", "ลบรอยหยัก", new[] { Smoothing.Off, Smoothing.Low, Smoothing.High }, v => v switch { Smoothing.Off => "ปิด", Smoothing.Low => "ต่ำ", _ => "สูง" },
                () => settings.AntiAliasing, v => settings.AntiAliasing = v, Changed);
            Choice(picture, "bloom", "แสงฟุ้ง", Switch, OnOff, () => settings.Bloom, v => settings.Bloom = v, Changed);

            var sound = Add(columns, "column");
            Text(sound, "เสียงและเมาส์", "column-title");
            void Volume(string label, Bus bus) => Slider(sound, label, 0, 100, settings[bus], v => settings[bus] = v);
            Volume("เพลง", Bus.Music);
            Volume("เสียงเอฟเฟกต์", Bus.Sfx);
            Volume("บรรยากาศ", Bus.Ambience);
            Volume("เสียงตัวละคร", Bus.Voice);
            Volume("เสียงเมนู", Bus.Ui);
            Slider(sound, "ความไวเมาส์", GameSettings.LeastMouse, GameSettings.MostMouse, settings.MouseSpeed, v => settings.MouseSpeed = v);

            NewButton(panel, "กลับ", () => ResumeRequested?.Invoke());
            _toTitle = NewButton(panel, "กลับหน้าแรก", () => TitleRequested?.Invoke());
        }

        static readonly bool[] Switch = { false, true };

        static string OnOff(bool on) => on ? "เปิด" : "ปิด";

        static Vector2Int[] Resolutions()
        {
            var sizes = new List<Vector2Int> { Vector2Int.zero };
            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (size.y >= 720 && !sizes.Contains(size)) sizes.Add(size);
            }
            return sizes.ToArray();
        }

        Button _toTitle;

        // ------------------------------------------------------------ screens

        /// <summary>Shows the title. With a saved character, the first button goes on as that person.</summary>
        public void ShowTitle(string savedName)
        {
            _continueButton.text = savedName == null ? "" : $"เล่นเป็น {Plain(savedName)}";
            Show(_continueButton, savedName != null);
            Show(_title, true);
        }

        public void HideTitle() => Show(_title, false);

        public CreatorPanel CreateCreatorPanel(CharacterOptions options)
        {
            var host = new VisualElement { pickingMode = PickingMode.Ignore };
            host.AddToClassList("fill");
            // Under the fade and the pause screen.
            _root.Insert(_root.IndexOf(_fade), host);
            return _creator = new CreatorPanel(host, _audio, options);
        }

        /// <summary>A name the player typed must never be read as rich text, so a tag is broken up unseen.</summary>
        public static string Plain(string text) => text.Replace("<", "<\u200B");

        public void ShowPause(bool show, bool fromTitle = false)
        {
            Show(_toTitle, !fromTitle);
            Show(_pause, show);
        }

        public void ShowPlayerPlate(string playerName)
        {
            _playerName.text = Plain(playerName);
            Show(_playerPlate, true);
        }

        public void ShowEnemyPlate(string enemyName)
        {
            _enemyName.text = enemyName;
            _enemyPlate.style.opacity = 1;
            Show(_enemyPlate, true);
        }

        public void HideCombat()
        {
            foreach (var element in new[] { _playerPlate, _enemyPlate, _crosshair, _keys, _combo }) Show(element, false);
            _shownCombo = 0;
        }

        public void HideEverything()
        {
            HideCombat();
            foreach (var element in new[] { _dialogue, _choices, _modal, _objective, _prompt, _callout, _banner }) Show(element, false);
            _playerName.style.opacity = 1;
            IsWaitingForContinue = false;
            OpenChoices = Array.Empty<VisualElement>();
        }

        public void SetBars(float player, float health, float armour)
        {
            _playerFill.style.width = Length.Percent(player * 100);
            _healthFill.style.width = Length.Percent(health * 100);
            _armourFill.style.width = Length.Percent(armour * 100);
            float dt = Time.deltaTime;
            SetTrail(_playerTrail, player, _playerDrain.Step(player, dt));
            SetTrail(_healthTrail, health, _healthDrain.Step(health, dt));
            SetTrail(_armourTrail, armour, _armourDrain.Step(armour, dt));
            Show(_armourBar, _armourDrain.Trail > 0.001f);
        }

        /// <summary>Only covers the lost part, so it never shows through a bar that is fading out.</summary>
        static void SetTrail(VisualElement trail, float value, float end)
        {
            trail.style.left = Length.Percent(value * 100);
            trail.style.width = Length.Percent((end - value) * 100);
        }

        public float EnemyPlateOpacity
        {
            set => _enemyPlate.style.opacity = value;
        }

        public float PlayerNameOpacity
        {
            set => _playerName.style.opacity = value;
        }

        public void SetCrosshair(bool show) => Show(_crosshair, show);

        public void SetObjective(string text) => SetOptional(_objective, text);

        public void SetPrompt(string text) => SetOptional(_prompt, text);

        public void SetKeys(string text) => SetOptional(_keys, text);

        public void SetDebug(string text) => SetOptional(_debug, text);

        public void Damage(in HitInfo hit) => _numbers.Show(hit);

        /// <summary>Shown from the second hit on, because one hit is not a combo.</summary>
        public void SetCombo(int count, int tier)
        {
            if (count == _shownCombo) return;
            bool grew = count > _shownCombo;
            _shownCombo = count;
            Show(_combo, count > 1);
            if (count < 2) return;
            _comboCount.text = count.ToString();
            for (int i = 1; i <= 3; i++) _combo.EnableInClassList("combo--" + i, i == tier);
            if (grew) _comboPop = 0.3f + 0.1f * tier;
        }

        /// <summary>A title across the screen for the start of a phase.</summary>
        public void Banner(string title, string text, float seconds)
        {
            _bannerTitle.text = title;
            _bannerText.text = text;
            _banner.style.opacity = 1;
            _bannerLeft = seconds;
            Show(_banner, true);
        }

        /// <summary>One soft flash. Keep it rare, because repeated flashes can be harmful.</summary>
        public void FlashScreen(float strength) => _flash.style.opacity = _flashLevel = strength;

        public void CallOut(string text, float seconds)
        {
            SetOptional(_callout, text);
            _calloutLeft = seconds;
        }

        public IEnumerator Fade(Color color, float from, float to, float seconds)
        {
            _fade.style.backgroundColor = color;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / Mathf.Max(seconds, 0.01f))
            {
                _fade.style.opacity = Mathf.Lerp(from, to, Ease.InOut(t));
                yield return null;
            }
            _fade.style.opacity = to;
        }

        // ------------------------------------------------------------ dialogue

        public IEnumerator Say(string who, string text)
        {
            bool narration = string.IsNullOrEmpty(who);
            _speaker.text = Plain(who ?? "");
            Show(_speaker, !narration);
            _line.EnableInClassList("narration", narration);
            Show(_dialogue, true);
            Show(_more, false);
            yield return null;
            _continue = false;
            // Reveals whole characters with their Thai vowel and tone marks, so nothing jumps.
            var stops = System.Globalization.StringInfo.ParseCombiningCharacters(text);
            for (float shown = 0; shown < stops.Length; shown += LettersPerSecond * Time.deltaTime)
            {
                int stop = stops[(int)shown];
                // The hidden rest keeps line breaks where they will end up.
                _line.text = text[..stop] + "<alpha=#00>" + text[stop..];
                if (TakeContinue()) break;
                yield return null;
            }
            _line.text = text;
            Show(_more, true);
            yield return WaitForContinue();
            _audio.Play("ui_menu_button_click", Bus.Ui, 0.7f);
        }

        public void EndDialogue() => Show(_dialogue, false);

        public IEnumerator WaitForContinue()
        {
            yield return null;
            _continue = false;
            IsWaitingForContinue = true;
            while (!TakeContinue()) yield return null;
            IsWaitingForContinue = false;
        }

        bool TakeContinue()
        {
            bool pressed = (_continue || _input.ContinuePressed) && !IsPaused;
            _continue = false;
            return pressed;
        }

        /// <summary>Choices with a price take a second click to confirm.</summary>
        public IEnumerator Choose(IReadOnlyList<StoryChoice> choices, Action<StoryChoice> chosen)
        {
            StoryChoice picked = null;
            StoryChoice armed = null;
            var rows = new List<VisualElement>();
            _choices.Clear();
            foreach (var choice in choices)
            {
                var row = Add(_choices, "choice");
                row.focusable = true;
                var label = Text(row, choice.text, "choice-text");
                if (!string.IsNullOrEmpty(choice.price)) Text(row, choice.price, "choice-price");
                rows.Add(row);
                void Pick()
                {
                    if (string.IsNullOrEmpty(choice.price) || armed == choice)
                    {
                        picked = choice;
                        return;
                    }
                    armed = choice;
                    for (int i = 0; i < rows.Count; i++)
                    {
                        bool isArmed = choices[i] == choice;
                        rows[i].EnableInClassList("choice--armed", isArmed);
                        rows[i].Q<Label>(className: "choice-text").text = isArmed ? $"ยืนยัน: {choices[i].text}" : choices[i].text;
                    }
                    _audio.Play("ui_menu_button_click", Bus.Ui);
                }
                row.RegisterCallback<ClickEvent>(_ => Pick());
                row.RegisterCallback<NavigationSubmitEvent>(_ => Pick());
                row.userData = (Action)Pick;
            }
            Show(_choices, true);
            rows[0].Focus();
            OpenChoices = rows;
            while (picked == null) yield return null;
            OpenChoices = Array.Empty<VisualElement>();
            Show(_choices, false);
            _audio.Play("ui_menu_button_confirm", Bus.Ui);
            chosen(picked);
        }

        // ------------------------------------------------------------ panels

        public IEnumerator InspectTag(string front, string back)
        {
            OpenModal(false);
            var tag = Add(_modal, "tag");
            var text = Text(tag, front, "tag-text");
            var hint = Text(_modal, "กดเพื่อพลิกป้าย", "hint");
            yield return WaitForContinue();
            _audio.Play("syn_rope", Bus.Sfx, 0.5f);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
            {
                float turn = Mathf.Cos(t * Mathf.PI);
                tag.style.scale = new Scale(new Vector2(Mathf.Max(0.02f, Mathf.Abs(turn)), 1));
                if (turn < 0 && text.text != back)
                {
                    text.text = back;
                    text.AddToClassList("tag-text--hand");
                }
                yield return null;
            }
            tag.style.scale = new Scale(Vector2.one);
            text.text = back;
            hint.text = "กดเพื่อเก็บป้าย";
            yield return WaitForContinue();
            Show(_modal, false);
        }

        /// <summary>Three presses on a closing ring. The result is scripted: slip, crooked, held.</summary>
        public IEnumerator TieKnot()
        {
            string[] results = { "หลุด", "เบี้ยว", "อยู่แล้ว" };
            OpenModal(false);
            var ring = Add(_modal, "ring");
            var text = Text(ring, "", "ring-text");
            var moving = Add(ring, "ring-moving");
            Text(_modal, "กดเมื่อวงสีขาวทับวงสีทอง", "hint").AddToClassList("hint--below-ring");
            foreach (string result in results)
            {
                text.text = "";
                float t = 0;
                yield return null;
                _continue = false;
                IsWaitingForContinue = true;
                while (!TakeContinue())
                {
                    t += Time.deltaTime / 1.5f;
                    float size = Mathf.Lerp(420, 150, Mathf.PingPong(t, 1));
                    moving.style.width = moving.style.height = size;
                    float half = size / 2;
                    moving.style.borderTopLeftRadius = moving.style.borderTopRightRadius = half;
                    moving.style.borderBottomLeftRadius = moving.style.borderBottomRightRadius = half;
                    yield return null;
                }
                IsWaitingForContinue = false;
                _audio.Play("syn_rope", Bus.Sfx);
                text.text = result;
                yield return new WaitForSeconds(0.65f);
            }
            Show(_modal, false);
        }

        /// <summary>The notebook page of this evening. When blank is true the writing leaves the page.</summary>
        public IEnumerator Notebook(string title, string text, bool blank)
        {
            OpenModal(false);
            var paper = Add(_modal, "paper");
            var heading = Text(paper, title, "paper-title");
            var body = Text(paper, text, "paper-text");
            var note = Text(paper, blank ? "" : "บันทึกลงสมุดแล้ว", "paper-note");
            _audio.Play(blank ? "syn_fading" : "ui_memory_item_gain", Bus.Ui);
            if (blank)
            {
                yield return new WaitForSeconds(1.1f);
                for (float t = 0; t < 1; t += Time.deltaTime / 2.2f)
                {
                    body.style.opacity = 1 - Ease.InOut(t);
                    heading.style.opacity = 1 - Ease.InOut(Mathf.Clamp01(t * 1.6f - 0.6f));
                    yield return null;
                }
                body.style.opacity = heading.style.opacity = 0;
                note.text = "หน้านี้ว่างเปล่า";
            }
            yield return WaitForContinue();
            Show(_modal, false);
        }

        public IEnumerator Menu(string title, string text, string[] options, Action<int> chosen)
        {
            int picked = -1;
            OpenModal(true);
            var panel = Add(_modal, "panel");
            Text(panel, title, "panel-title");
            Text(panel, text, "end-text");
            var rows = new List<VisualElement>();
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var button = NewButton(panel, options[i], () => picked = index);
                button.userData = (Action)(() => picked = index);
                rows.Add(button);
            }
            OpenChoices = rows;
            while (picked < 0) yield return null;
            OpenChoices = Array.Empty<VisualElement>();
            Show(_modal, false);
            chosen(picked);
        }

        void OpenModal(bool pointer)
        {
            _modal.Clear();
            _modalNeedsPointer = pointer;
            Show(_modal, true);
        }

        // ------------------------------------------------------------ helpers

        static void Show(VisualElement element, bool show) => element.EnableInClassList("hidden", !show);

        static bool IsShown(VisualElement element) => !element.ClassListContains("hidden");

        static void SetOptional(Label label, string text)
        {
            if (!string.IsNullOrEmpty(text)) label.text = text;
            Show(label, !string.IsNullOrEmpty(text));
        }

        static VisualElement Add(VisualElement parent, params string[] classes)
        {
            var element = new VisualElement();
            foreach (string name in classes) element.AddToClassList(name);
            parent.Add(element);
            return element;
        }

        static Label Text(VisualElement parent, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        static VisualElement Bar(VisualElement parent, bool thin, string fillStyle, out VisualElement bar, out VisualElement trail)
        {
            bar = Add(parent, "bar");
            if (thin) bar.AddToClassList("bar--thin");
            trail = Add(bar, "bar-trail");
            var fill = Add(bar, "bar-fill");
            if (fillStyle != null) fill.AddToClassList(fillStyle);
            return fill;
        }

        Button NewButton(VisualElement parent, string text, Action clicked)
        {
            var button = new Button(() =>
            {
                _audio.Play("ui_menu_button_confirm", Bus.Ui);
                clicked();
            }) { text = text };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("button");
            parent.Add(button);
            return button;
        }

        /// <summary>A row that steps through its options. A value from the file that is not among them stays until a step.</summary>
        void Choice<T>(VisualElement parent, string id, string label, T[] options, Func<T, string> describe, Func<T> read, Action<T> write, Action changed)
        {
            var row = Add(parent, "choice-row");
            row.name = id;
            Text(row, label, "choice-row-label");
            Label value = null;
            void Step(int by)
            {
                int at = Array.IndexOf(options, read());
                write(options[at < 0 ? 0 : (at + by + options.Length) % options.Length]);
                value.text = describe(read());
                changed();
            }
            NewButton(row, "<", () => Step(-1)).AddToClassList("step");
            value = Text(row, describe(read()), "choice-row-value");
            NewButton(row, ">", () => Step(1)).AddToClassList("step");
        }

        void Slider(VisualElement parent, string label, int least, int most, int value, Action<int> changed)
        {
            var slider = new SliderInt(label, least, most) { value = value };
            slider.AddToClassList("slider");
            slider.RegisterValueChangedCallback(e =>
            {
                changed(e.newValue);
                SettingsChanged?.Invoke();
            });
            parent.Add(slider);
        }
    }
}
