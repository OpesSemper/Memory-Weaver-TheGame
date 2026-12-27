using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MemoryWeaver.Game
{
    public enum CreatorStep { Next, Back, UseDefaults }

    /// <summary>The option panel of the character creator, one group of categories at a time.</summary>
    public sealed class CreatorPanel
    {
        const float DegreesPerPixel = 0.45f;

        static readonly Dictionary<string, string> Headings = new()
        {
            { CharacterOptions.Body, "รูปร่าง" }, { CharacterOptions.Face, "ใบหน้า" }, { CharacterOptions.Skin, "สีผิว" },
            { CharacterOptions.Eyes, "สีตา" }, { CharacterOptions.Hair, "ทรงผม" }, { CharacterOptions.HairColor, "สีผม" },
            { CharacterOptions.OutfitColor, "สีชุดลาดตระเวน" }, { CharacterOptions.Voice, "เสียงออกแรง" }, { CharacterOptions.Name, "ชื่อ" },
        };

        readonly VisualElement _screen, _body;
        readonly Label _heading;
        readonly Button _undo;
        readonly AudioDirector _audio;
        readonly CharacterOptions _options;
        readonly Stack<CharacterChoices> _history = new();
        CharacterChoices _choices;
        string[] _open;
        CreatorStep? _step;
        TextField _name;

        /// <summary>Called after every pick with the new choices.</summary>
        public event Action<CharacterChoices> Changed;
        /// <summary>Degrees to turn the character on show.</summary>
        public event Action<float> Turned;
        public event Action<string> VoiceSampled;

        public CharacterChoices Choices => _choices;
        public CharacterOptions Options => _options;
        public IReadOnlyList<string> Open => _open;
        public bool IsOpen => !_screen.ClassListContains("hidden");

        public CreatorPanel(VisualElement root, AudioDirector audio, CharacterOptions options)
        {
            _audio = audio;
            _options = options;
            _screen = Element(root, "fill", "hidden");
            _screen.RegisterCallback<PointerMoveEvent>(e =>
            {
                if ((e.pressedButtons & 1) != 0 && e.target == _screen) Turned?.Invoke(-e.deltaPosition.x * DegreesPerPixel);
            });
            var panel = Element(_screen, "creator");
            _heading = Text(panel, "", "creator-heading");
            _body = Element(panel, "creator-body");
            var tools = Element(panel, "creator-row");
            Button(tools, "สุ่ม", "creator-tool", Randomise);
            _undo = Button(tools, "ย้อนกลับ", "creator-tool", Undo);
            var moves = Element(panel, "creator-row");
            Button(moves, "ก่อนหน้า", "creator-tool", () => _step = CreatorStep.Back);
            Button(moves, "ต่อไป", "creator-next", () => _step = CreatorStep.Next);
            Button(panel, "ใช้ค่าเริ่มต้นแล้วข้ามไป", "creator-skip", () => _step = CreatorStep.UseDefaults);
            Text(panel, "ลากเมาส์บนฉากเพื่อหมุนดูตัวละคร", "creator-hint");
        }

        public void Begin(CharacterChoices choices)
        {
            _choices = choices;
            _history.Clear();
        }

        /// <summary>Shows the given categories until the player moves on.</summary>
        public IEnumerator Edit(string heading, string[] open, Action<CreatorStep> done)
        {
            _open = open;
            _step = null;
            _heading.text = heading;
            Rebuild();
            _screen.RemoveFromClassList("hidden");
            while (_step == null) yield return null;
            KeepName();
            _screen.AddToClassList("hidden");
            done(_step.Value);
        }

        /// <summary>Picks an option as a click does.</summary>
        public void Pick(string category, string id)
        {
            if (_choices[category] == id) return;
            Remember();
            _choices[category] = id;
            _audio.Play("ui_menu_button_click", Bus.Ui);
            Apply();
        }

        public void Finish(CreatorStep step) => _step = step;

        void Randomise()
        {
            KeepName();
            Remember();
            var random = CharacterChoices.Random(_options, _choices.name);
            // Only what is on screen changes; the rest was already decided.
            foreach (string category in _open)
                if (category != CharacterOptions.Name) _choices[category] = random[category];
            _audio.Play("ui_menu_button_click", Bus.Ui);
            Apply();
        }

        void Undo()
        {
            if (_history.Count == 0) return;
            _choices = _history.Pop();
            _audio.Play("ui_menu_button_cancel", Bus.Ui);
            Apply();
        }

        void Remember() => _history.Push(_choices.Copy());

        void Apply()
        {
            Rebuild();
            Changed?.Invoke(_choices);
        }

        void KeepName()
        {
            if (_name != null) _choices.name = _options.CleanName(_name.value);
        }

        void Rebuild()
        {
            _body.Clear();
            _name = null;
            _undo.SetEnabled(_history.Count > 0);
            foreach (string category in _open)
            {
                Text(_body, Headings[category], "creator-label");
                if (category == CharacterOptions.Name) AddName();
                else AddOptions(category);
            }
        }

        void AddName()
        {
            _name = new TextField { value = _choices.name, maxLength = _options.name.maxCharacters * 4 };
            _name.AddToClassList("name-field");
            _body.Add(_name);
            Text(_body, $"ไม่เกิน {_options.name.maxCharacters} ตัวอักษร สระบน สระล่าง และวรรณยุกต์ไม่นับเพิ่ม", "creator-hint");
        }

        void AddOptions(string category)
        {
            var row = Element(_body, "creator-options");
            foreach (var option in _options[category])
            {
                bool isSwatch = !string.IsNullOrEmpty(option.color) || !string.IsNullOrEmpty(option.main);
                var button = Button(row, isSwatch ? "" : option.label, isSwatch ? "swatch" : "chip", () =>
                {
                    Pick(category, option.id);
                    if (category == CharacterOptions.Voice) VoiceSampled?.Invoke(option.id);
                });
                button.EnableInClassList("picked", _choices[category] == option.id);
                if (!isSwatch) continue;
                button.tooltip = option.label;
                if (ColorUtility.TryParseHtmlString(option.color ?? option.main, out var color)) button.style.backgroundColor = color;
                if (!ColorUtility.TryParseHtmlString(option.trim ?? "", out var trim)) continue;
                Element(button, "swatch-trim").style.backgroundColor = trim;
            }
        }

        static VisualElement Element(VisualElement parent, params string[] classes)
        {
            var element = new VisualElement();
            foreach (string name in classes) element.AddToClassList(name);
            parent.Add(element);
            return element;
        }

        static Label Text(VisualElement parent, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        static Button Button(VisualElement parent, string text, string style, Action clicked)
        {
            var button = new Button(clicked) { text = text };
            button.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
            button.AddToClassList(style);
            parent.Add(button);
            return button;
        }
    }
}
