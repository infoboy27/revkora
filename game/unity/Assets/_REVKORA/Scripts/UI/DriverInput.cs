using System;
using Revkora.Racing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revkora.UI
{
    /// <summary>Merges keyboard, gamepad and on-screen controls into one timestamped driver intent.</summary>
    public sealed class DriverInput : IDisposable
    {
        private readonly InputAction _throttle = new InputAction("Throttle", InputActionType.Value, expectedControlType: "Axis");
        private readonly InputAction _brake = new InputAction("Brake", InputActionType.Button);
        private readonly InputAction _up = new InputAction("ShiftUp", InputActionType.Button);
        private readonly InputAction _down = new InputAction("ShiftDown", InputActionType.Button);
        private readonly InputAction _confirm = new InputAction("Confirm", InputActionType.Button);
        private float _deviceThrottle, _touchThrottle;
        private bool _deviceBrake, _touchBrake;

        public InputTimeline Timeline { get; } = new InputTimeline();

        public DriverInput()
        {
            _throttle.performed += c => { _deviceThrottle = Mathf.Clamp01(c.ReadValue<float>()); PushThrottle(c.time); };
            _throttle.canceled += c => { _deviceThrottle = 0; PushThrottle(c.time); };
            _brake.performed += c => { _deviceBrake = true; PushBrake(c.time); };
            _brake.canceled += c => { _deviceBrake = false; PushBrake(c.time); };
            _up.performed += c => Timeline.Shift(c.time, true);
            _down.performed += c => Timeline.Shift(c.time, false);

            // Keys are on/off, so S holds the partial throttle that stages the stock Kairo near 2,500 rpm.
            _throttle.AddBinding("<Keyboard>/s").WithProcessor("scale(factor=0.28)");
            Bind(_throttle, "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/rightTrigger");
            Bind(_brake, "<Keyboard>/space", "<Gamepad>/leftTrigger");
            Bind(_up, "<Keyboard>/e", "<Keyboard>/rightShift", "<Gamepad>/rightShoulder");
            Bind(_down, "<Keyboard>/q", "<Keyboard>/rightCtrl", "<Gamepad>/leftShoulder");
            Bind(_confirm, "<Keyboard>/r", "<Gamepad>/start");
        }

        public bool ConfirmPressed => _confirm.WasPressedThisFrame();

        public void TouchThrottle(float value, double time) { _touchThrottle = value; PushThrottle(time); }
        public void TouchBrake(bool pressed, double time) { _touchBrake = pressed; PushBrake(time); }

        private void PushThrottle(double time) => Timeline.Throttle(time, Mathf.Max(_deviceThrottle, _touchThrottle));
        private void PushBrake(double time) => Timeline.Brake(time, _deviceBrake || _touchBrake);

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
