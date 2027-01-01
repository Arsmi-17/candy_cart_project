using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using CandyKart.Core;
using CandyKart.Systems;

namespace CandyKart.InputLayer
{
    /// <summary>
    /// Turns keyboard, mouse and touch into the two verbs the game actually has:
    /// steer one lane, and pause. It reads the Input System's devices directly
    /// rather than owning an action asset, because two verbs do not justify a
    /// rebinding layer, and this keeps the whole control scheme readable in one file.
    ///
    /// Touch is deliberately forgiving: a swipe past the threshold steers in the
    /// direction of the swipe, and a tap that never became a swipe steers toward the
    /// half of the screen it landed in.
    /// </summary>
    public sealed class InputRouter : MonoBehaviour
    {
        [Header("Touch feel")]
        [Tooltip("Pixels of travel before a drag counts as a swipe rather than a tap.")]
        [SerializeField] private float swipeThresholdPixels = 38f;

        [Tooltip("Screen fraction from the bottom that ignores taps, so the on-screen buttons win.")]
        [SerializeField, Range(0f, 0.5f)] private float deadZoneFromBottom = 0f;

        private bool _pointerDown;
        private bool _swipeConsumed;
        private Vector2 _pointerStart;

        private void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            // Pocket Console phones take over the run while connected. The SDK keeps
            // screen input locked briefly after the last phone leaves as well.
            if (PocketConsoleController.PhonesOnly)
            {
                _pointerDown = false;
                return;
            }

            ReadKeyboard(game);
            ReadPointer(game);
        }

        private void ReadKeyboard(GameManager game)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (WasPressed(keyboard.leftArrowKey) || WasPressed(keyboard.aKey)) game.Steer(-1);
            if (WasPressed(keyboard.rightArrowKey) || WasPressed(keyboard.dKey)) game.Steer(1);

            if (WasPressed(keyboard.escapeKey) || WasPressed(keyboard.pKey))
            {
                if (game.State == GameState.Playing) game.PauseRun();
                else if (game.State == GameState.Paused) game.ResumeRun();
            }

            if (WasPressed(keyboard.spaceKey) || WasPressed(keyboard.enterKey))
            {
                if (game.State == GameState.Menu || game.State == GameState.GameOver) game.StartRun();
                else if (game.State == GameState.Paused) game.ResumeRun();
                // Space on CONTINUE? takes the coin revive when it is affordable.
                else if (game.State == GameState.ReviveOffer && game.CanAffordRevive) game.TryReviveWithCoins();
            }

            if (game.State == GameState.ReviveOffer && (WasPressed(keyboard.escapeKey) || WasPressed(keyboard.nKey)))
                game.DeclineRevive();
        }

        private static bool WasPressed(ButtonControl control) => control != null && control.wasPressedThisFrame;

        private void ReadPointer(GameManager game)
        {
            if (!game.State.AcceptsSteering())
            {
                _pointerDown = false;
                return;
            }

            if (!TryReadPointerState(out Vector2 position, out bool pressed)) return;

            if (pressed && !_pointerDown)
            {
                _pointerDown = true;
                _swipeConsumed = false;
                _pointerStart = position;
                return;
            }

            if (!pressed && _pointerDown)
            {
                _pointerDown = false;

                // A press that never travelled far enough is a tap: steer toward the
                // side of the screen it happened on.
                if (!_swipeConsumed && Vector2.Distance(position, _pointerStart) <= swipeThresholdPixels)
                {
                    if (position.y >= Screen.height * deadZoneFromBottom)
                        game.Steer(position.x < Screen.width * 0.5f ? -1 : 1);
                }
                return;
            }

            if (_pointerDown && !_swipeConsumed)
            {
                float travel = position.x - _pointerStart.x;
                if (Mathf.Abs(travel) > swipeThresholdPixels)
                {
                    game.Steer(travel > 0f ? 1 : -1);
                    _swipeConsumed = true;
                }
            }
        }

        /// <summary>Touch wins over the mouse when both are present, as on a laptop with a touchscreen.</summary>
        private static bool TryReadPointerState(out Vector2 position, out bool pressed)
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.isPressed)
            {
                position = touchscreen.primaryTouch.position.ReadValue();
                pressed = true;
                return true;
            }

            if (touchscreen != null && touchscreen.primaryTouch.press.wasReleasedThisFrame)
            {
                position = touchscreen.primaryTouch.position.ReadValue();
                pressed = false;
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                position = mouse.position.ReadValue();
                pressed = mouse.leftButton.isPressed;
                return true;
            }

            position = default;
            pressed = false;
            return false;
        }
    }
}
