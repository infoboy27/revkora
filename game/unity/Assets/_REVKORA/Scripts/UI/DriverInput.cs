using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revkora.UI
{
    /// <summary>Merges keyboard, gamepad and on-screen controls into one driver intent.</summary>
    public sealed class DriverInput : IDisposable
    {
        private readonly InputAction _throttle = new InputAction("Throttle", InputActionType.Value, expectedControlType: "Axis");
        private readonly InputAction _brake = new InputAction("Brake", InputActionType.Button);
        private readonly InputAction _up = new InputAction("ShiftUp", InputActionType.Button);
        private readonly InputAction _down = new InputAction("ShiftDown", InputActionType.Button);
        private readonly InputAction _confirm = new InputAction("Confirm", InputActionType.Button);

        public bool TouchThrottle, TouchBrake;

        public DriverInput()
        {
            Bind(_throttle, "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/rightTrigger");
            Bind(_brake, "<Keyboard>/space", "<Gamepad>/leftTrigger");
            Bind(_up, "<Keyboard>/e", "<Keyboard>/rightShift", "<Gamepad>/rightShoulder");
            Bind(_down, "<Keyboard>/q", "<Keyboard>/rightCtrl", "<Gamepad>/leftShoulder");
            Bind(_confirm, "<Keyboard>/r", "<Gamepad>/start");
        }

        public float Throttle => TouchThrottle ? 1 : Mathf.Clamp01(_throttle.ReadValue<float>());
        public bool Brake => TouchBrake || _brake.IsPressed();
        public bool ShiftUpPressed => _up.WasPressedThisFrame();
        public bool ShiftDownPressed => _down.WasPressedThisFrame();
        public bool ConfirmPressed => _confirm.WasPressedThisFrame();

        private static void Bind(InputAction action, params string[] paths)
        {
            foreach (var p in paths) action.AddBinding(p);
            action.Enable();
        }

        public void Dispose()
        {
            foreach (var a in new[] { _throttle, _brake, _up, _down, _confirm }) a.Dispose();
        }
    }
}
