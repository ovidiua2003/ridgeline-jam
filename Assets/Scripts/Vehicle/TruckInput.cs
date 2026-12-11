using UnityEngine;
using UnityEngine.InputSystem;

namespace Ridgeline
{
    /// <summary>
    /// Reads keyboard, gamepad and the on-screen touch controls (TouchControls).
    /// Gas: W / Up / Right Trigger / A (south) button.   Brake &amp; reverse: S / Down / Left Trigger.
    /// Tilt: A / D, Left / Right arrows, left stick or d-pad left/right.
    ///   Right = lean forward (nose down), Left = lean back (nose up).
    /// </summary>
    public static class TruckInput
    {
        public static float Throttle
        {
            get
            {
                float v = 0f;
                var k = Keyboard.current;
                if (k != null && (k.wKey.isPressed || k.upArrowKey.isPressed)) v = 1f;
                var g = Gamepad.current;
                if (g != null)
                {
                    v = Mathf.Max(v, g.rightTrigger.ReadValue());
                    if (g.buttonSouth.isPressed) v = 1f;
                }
                return Mathf.Max(v, TouchControls.Gas);
            }
        }

        public static float Brake
        {
            get
            {
                float v = 0f;
                var k = Keyboard.current;
                if (k != null && (k.sKey.isPressed || k.downArrowKey.isPressed)) v = 1f;
                var g = Gamepad.current;
                if (g != null) v = Mathf.Max(v, g.leftTrigger.ReadValue());
                return Mathf.Max(v, TouchControls.Brake);
            }
        }

        /// <summary>-1 = lean back (nose up), +1 = lean forward (nose down).</summary>
        public static float Tilt
        {
            get
            {
                float v = 0f;
                var k = Keyboard.current;
                if (k != null)
                {
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) v += 1f;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) v -= 1f;
                }
                var g = Gamepad.current;
                if (g != null)
                {
                    float stick = g.leftStick.x.ReadValue();
                    if (Mathf.Abs(stick) < 0.15f) stick = 0f;
                    v += stick + g.dpad.x.ReadValue();
                }
                return Mathf.Clamp(v + TouchControls.Tilt, -1f, 1f);
            }
        }

        /// <summary>R: restart the whole run. (On a controller, Restart is in the pause menu.)</summary>
        public static bool RestartPressed
        {
            get
            {
                var k = Keyboard.current;
                return k != null && k.rKey.wasPressedThisFrame;
            }
        }

        /// <summary>Esc or gamepad Start: pause menu.</summary>
        public static bool PausePressed
        {
            get
            {
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.startButton.wasPressedThisFrame) || TouchControls.ConsumePause();
            }
        }

        /// <summary>G or gamepad Back/Select: show or hide the ghost.</summary>
        public static bool GhostTogglePressed
        {
            get
            {
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && k.gKey.wasPressedThisFrame) || (g != null && g.selectButton.wasPressedThisFrame) || TouchControls.ConsumeGhost();
            }
        }

        /// <summary>Backspace or gamepad Y/Triangle: back to the last checkpoint.</summary>
        public static bool RespawnPressed
        {
            get
            {
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && k.backspaceKey.wasPressedThisFrame) || (g != null && g.buttonNorth.wasPressedThisFrame) || TouchControls.ConsumeRespawn();
            }
        }
    }
}
