using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MemoryWeaver.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace MemoryWeaver.Tests
{
    /// <summary>
    /// Uses the demo with a virtual keyboard and mouse, so key bindings, menu clicks and camera turns are
    /// tested as well, which <see cref="DemoPilot"/> skips. Add -inputcheck to run it in the pilot build.
    /// </summary>
    public sealed class DemoInputCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartFromCommandLine()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-inputcheck") >= 0) new GameObject("Input Check").AddComponent<DemoInputCheck>();
        }

        readonly List<string> _failures = new();
        GameDirector _director;
        PlayerController _player;
        Keyboard _keyboard;
        Mouse _mouse;
        InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
#endif
        Vector2 _pointer;
        int _hits, _swings, _dodges, _parries;

        public IReadOnlyList<string> Failures => _failures;
        public bool IsDone { get; private set; }

        IEnumerator Start()
        {
            _director = FindAnyObjectByType<GameDirector>();
            _player = FindAnyObjectByType<PlayerController>();
            _player.Swung += _ => _swings++;
            _player.Dodged += () => _dodges++;
            _player.ParryStarted += () => _parries++;
            _director.Encounter.EnemyWasHit += _ => _hits++;
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            // Without this the Editor keeps the presses for itself unless the Game view has focus.
            _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>("Virtual Keyboard");
            _mouse = InputSystem.AddDevice<Mouse>("Virtual Mouse");
            yield return new WaitForSeconds(2);

            yield return Click("ตั้งค่าเสียงและเมาส์");
            yield return Expect("a click opens the settings", () => _director.Hud.IsPaused, 2);
            yield return Click("กลับ");
            yield return Expect("a click closes the settings", () => !_director.Hud.IsPaused, 2);
            yield return Click("ข้ามไปการต่อสู้");
            yield return Expect("a click starts the fight chapter", () => _director.Runner != null, 5);

            yield return TalkUntil(() => _director.WalkGoal != null);
            yield return Expect("E moves the talk on", () => _director.WalkGoal != null, 1);
            Vector3 forward = _director.CameraRig.Forward;
            for (int i = 0; i < 10; i++) yield return Look(new Vector2(30, 0));
            yield return Expect("the mouse turns the camera", () => Vector3.Angle(forward, _director.CameraRig.Forward) > 10, 1);
            // Back again, or the walk starts toward the door post.
            for (int i = 0; i < 10; i++) yield return Look(new Vector2(-30, 0));

            Vector3 from = _player.Mover.Position;
            yield return WalkUntil(() => _director.WalkGoal == null, 20);
            yield return Expect("W walks to the granary", () => _director.WalkGoal == null && Vector3.Distance(from, _player.Mover.Position) > 2, 1);
            yield return TalkUntil(() => _director.Encounter.IsFighting);
            yield return Expect("the fight starts", () => _director.Encounter.IsFighting, 1);

            yield return Press(Key.Space);
            yield return Expect("Space dodges", () => _dodges > 0, 1);
            yield return new WaitForSeconds(1);
            yield return MouseButtonIs(true, UnityEngine.InputSystem.LowLevel.MouseButton.Right);
            yield return MouseButtonIs(false);
            yield return Expect("the right button parries", () => _parries > 0, 1);
            yield return new WaitForSeconds(1);
            yield return WalkUntil(() => Vector3.Distance(_player.Mover.Position, _director.Encounter.EnemyPosition) < 1.9f, 10);
            for (int i = 0; i < 12 && _hits == 0; i++) yield return Attack();
            yield return Expect("the left button swings the sword", () => _swings > 0, 1);
            yield return Expect("a swing hits the enemy", () => _hits > 0, 1);

            yield return Press(Key.Escape);
            yield return Expect("Esc pauses the fight", () => _director.Hud.IsPaused, 1);
            yield return Press(Key.Escape);
            yield return Expect("Esc resumes the fight", () => !_director.Hud.IsPaused, 1);
            Finish();
        }

        void OnDestroy()
        {
            if (_keyboard != null && !IsDone) Finish();
        }

        void Finish()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
#endif
            IsDone = true;
            Debug.Log($"Input check done, failed: {_failures.Count}");
        }

        IEnumerator Expect(string what, Func<bool> holds, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!holds() && Time.realtimeSinceStartup < end) yield return null;
            bool ok = holds();
            if (!ok) _failures.Add(what);
            Debug.Log($"Input check: {what}: {(ok ? "ok" : "FAILED")}");
        }

        IEnumerator TalkUntil(Func<bool> done)
        {
            for (float end = Time.realtimeSinceStartup + 40; !done() && Time.realtimeSinceStartup < end;) yield return Press(Key.E);
        }

        IEnumerator WalkUntil(Func<bool> done, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < end;)
            {
                Vector3 goal = (_director.WalkGoal ?? _director.Encounter.EnemyPosition) - _player.Mover.Position;
                goal.y = 0;
                float turn = Vector3.SignedAngle(_director.CameraRig.Forward, goal, Vector3.up);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
                yield return Look(new Vector2(Mathf.Clamp(turn * 4, -60, 60), 0));
            }
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        IEnumerator Look(Vector2 delta)
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = _pointer, delta = delta });
            yield return null;
        }

        IEnumerator Attack()
        {
            yield return MouseButtonIs(true);
            yield return MouseButtonIs(false);
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(0.1f);
        }

        IEnumerator Click(string label)
        {
            var root = FindAnyObjectByType<UIDocument>().rootVisualElement;
            var button = root.Query<Button>().ToList().FirstOrDefault(b => b.text == label && b.worldBound.width > 1);
            if (button == null)
            {
                _failures.Add($"no button {label}");
                yield break;
            }
            Rect panel = root.panel.visualTree.worldBound;
            Vector2 at = button.worldBound.center;
            _pointer = new Vector2(at.x / panel.width * Screen.width, (1 - at.y / panel.height) * Screen.height);
            yield return MouseButtonIs(false);
            yield return MouseButtonIs(true);
            yield return MouseButtonIs(false);
        }

        IEnumerator MouseButtonIs(bool down, UnityEngine.InputSystem.LowLevel.MouseButton button = UnityEngine.InputSystem.LowLevel.MouseButton.Left)
        {
            var state = new MouseState { position = _pointer };
            InputSystem.QueueStateEvent(_mouse, down ? state.WithButton(button) : state);
            yield return null;
            yield return null;
        }
    }
}
