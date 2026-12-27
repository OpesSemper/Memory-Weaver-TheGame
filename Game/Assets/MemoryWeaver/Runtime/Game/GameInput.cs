using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MemoryWeaver.Game
{
    /// <summary>Keyboard, mouse and gamepad bindings, plus presses waiting for the next fixed tick.</summary>
    public sealed class GameInput : IDisposable
    {
        const float StickDegreesPerSecond = 190f;
        const float MouseDegreesPerPixel = 0.09f;

        readonly InputActionMap _map = new("Demo");
        readonly InputAction _move, _look, _stickLook, _attack, _dodge, _interact, _pause, _debug;
        bool _attackQueued, _dodgeQueued;

        public GameInput()
        {
            _move = _map.AddAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddBinding("<Gamepad>/leftStick");
            _look = _map.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            _stickLook = _map.AddAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick");
            _attack = Button("Attack", "<Mouse>/leftButton", "<Gamepad>/buttonWest");
            _dodge = Button("Dodge", "<Keyboard>/space", "<Mouse>/rightButton", "<Gamepad>/buttonSouth");
            _interact = Button("Interact", "<Keyboard>/e", "<Keyboard>/enter", "<Gamepad>/buttonNorth");
            _pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            _debug = Button("Debug", "<Keyboard>/f1");
            _map.Enable();
        }

        public float Sensitivity { get; set; } = 1f;
        public Vector2 Move => Vector2.ClampMagnitude(_move.ReadValue<Vector2>() + ScriptedMove, 1f);
        /// <summary>Lets a test steer the player without a device.</summary>
        public Vector2 ScriptedMove { get; set; }
        /// <summary>Lets a test turn the camera, in degrees for this frame.</summary>
        public Vector2 ScriptedLook { get; set; }

        /// <summary>Degrees to turn this frame.</summary>
        public Vector2 Look =>
            (_look.ReadValue<Vector2>() * MouseDegreesPerPixel
             + _stickLook.ReadValue<Vector2>() * (StickDegreesPerSecond * Time.unscaledDeltaTime)) * Sensitivity + ScriptedLook;

        public bool InteractPressed => _interact.WasPressedThisFrame();
        public bool ContinuePressed => InteractPressed || _attack.WasPressedThisFrame() || _dodge.WasPressedThisFrame();
        public bool PausePressed => _pause.WasPressedThisFrame();
        public bool DebugPressed => _debug.WasPressedThisFrame();

        /// <summary>Call every frame, so a press between two fixed ticks is not lost.</summary>
        public void Collect()
        {
            if (_attack.WasPressedThisFrame()) QueueAttack();
            if (_dodge.WasPressedThisFrame()) QueueDodge();
        }

        public void QueueAttack() => _attackQueued = true;
        public void QueueDodge() => _dodgeQueued = true;

        public (bool attack, bool dodge) TakePresses()
        {
            var presses = (_attackQueued, _dodgeQueued);
            _attackQueued = _dodgeQueued = false;
            return presses;
        }

        public void Dispose() => _map.Dispose();

        InputAction Button(string name, params string[] bindings)
        {
            var action = _map.AddAction(name, InputActionType.Button);
            foreach (string binding in bindings) action.AddBinding(binding);
            return action;
        }
    }
}
