#nullable enable
using Godot;

namespace Core
{
    /// <summary>
    /// Centralized Godot <see cref="InputMap"/> action <see cref="StringName"/> constants and
    /// programmatic fallback registration for movement, pause, showcase overlay, and display bindings.
    /// </summary>
    public static class InputActions
    {
        #region Properties

        /// <summary>
        /// Gets the input action identifier for moving forward along the horizontal facing direction.
        /// </summary>
        public static readonly StringName GameMoveForward = new StringName("game_move_forward");

        /// <summary>
        /// Gets the input action identifier for moving backward.
        /// </summary>
        public static readonly StringName GameMoveBack = new StringName("game_move_back");

        /// <summary>
        /// Gets the input action identifier for strafing left.
        /// </summary>
        public static readonly StringName GameMoveLeft = new StringName("game_move_left");

        /// <summary>
        /// Gets the input action identifier for strafing right.
        /// </summary>
        public static readonly StringName GameMoveRight = new StringName("game_move_right");

        /// <summary>
        /// Gets the input action identifier for grounded jumping.
        /// </summary>
        public static readonly StringName GameJump = new StringName("game_jump");

        /// <summary>
        /// Gets the input action identifier for crouching.
        /// </summary>
        public static readonly StringName GameCrouch = new StringName("game_crouch");

        /// <summary>
        /// Gets the input action identifier for pure-forward sprinting locomotion.
        /// </summary>
        public static readonly StringName GameSprint = new StringName("game_sprint");

        /// <summary>
        /// Gets the input action identifier for toggling pause / mouse capture mode.
        /// </summary>
        public static readonly StringName UiPauseMenuToggle = new StringName("ui_pause_menu_toggle");

        /// <summary>
        /// Gets the input action identifier for toggling the <c>F1</c> showcase controls guide.
        /// </summary>
        public static readonly StringName UiShowcaseHelpToggle = new StringName("ui_showcase_help_toggle");

        /// <summary>
        /// Gets the input action identifier for toggling the <c>F3</c> technical telemetry overlay.
        /// </summary>
        public static readonly StringName UiShowcaseTelemetryToggle = new StringName("ui_showcase_telemetry_toggle");

        /// <summary>
        /// Gets the input action identifier for toggling fullscreen display mode (<c>F11</c> / <c>Alt+Enter</c>).
        /// </summary>
        public static readonly StringName UiFullscreenToggle = new StringName("ui_fullscreen_toggle");

        #endregion Properties

        #region Methods

        #region EnsureRegistered
        /// <summary>
        /// Ensures all required <see cref="InputMap"/> actions exist at startup, registering default
        /// fallback bindings if they were not already loaded from <c>project.godot</c>.
        /// </summary>
        public static void EnsureRegistered()
        {
            InputActions.RegisterKeyActionIfMissing(InputActions.GameMoveForward, false, Key.W, Key.Up);
            InputActions.RegisterKeyActionIfMissing(InputActions.GameMoveBack, false, Key.S, Key.Down);
            InputActions.RegisterKeyActionIfMissing(InputActions.GameMoveLeft, false, Key.A, Key.Left);
            InputActions.RegisterKeyActionIfMissing(InputActions.GameMoveRight, false, Key.D, Key.Right);
            InputActions.RegisterKeyActionIfMissing(InputActions.GameJump, false, Key.Space);
            InputActions.RegisterKeyActionIfMissing(InputActions.GameCrouch, false, Key.Ctrl, Key.C);
            InputActions.RegisterKeyActionIfMissing(InputActions.GameSprint, false, Key.Shift);
            InputActions.RegisterKeyActionIfMissing(InputActions.UiPauseMenuToggle, false, Key.Escape);
            InputActions.RegisterKeyActionIfMissing(InputActions.UiShowcaseHelpToggle, false, Key.F1);
            InputActions.RegisterKeyActionIfMissing(InputActions.UiShowcaseTelemetryToggle, false, Key.F3);
            InputActions.RegisterKeyEventsIfMissing(
                InputActions.UiFullscreenToggle,
                new InputEventKey
                {
                    PhysicalKeycode = Key.F11
                },
                new InputEventKey
                {
                    PhysicalKeycode = Key.Enter,
                    AltPressed = true
                });
        }
        #endregion EnsureRegistered

        #region RegisterKeyActionIfMissing
        /// <summary>
        /// Registers a keyboard <see cref="InputMap"/> action if it is not already defined.
        /// </summary>
        /// <param name="action">The action identifier to register.</param>
        /// <param name="isCtrlPressed">Whether the Control modifier key is required.</param>
        /// <param name="keys">The physical keys bound to the action.</param>
        private static void RegisterKeyActionIfMissing(StringName action, bool isCtrlPressed, params Key[] keys)
        {
            if (!InputMap.HasAction(action))
            {
                InputMap.AddAction(action, 0.2f);

                int keyIndex = 0;
                while (keyIndex < keys.Length)
                {
                    InputEventKey keyEvent = new InputEventKey
                    {
                        PhysicalKeycode = keys[keyIndex],
                        CtrlPressed = isCtrlPressed
                    };
                    InputMap.ActionAddEvent(action, keyEvent);
                    keyIndex++;
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RegisterKeyActionIfMissing

        #region RegisterKeyEventsIfMissing
        /// <summary>
        /// Registers explicit <see cref="InputEventKey"/> bindings for an <see cref="InputMap"/> action
        /// if it is not already defined.
        /// </summary>
        /// <param name="action">The action identifier to register.</param>
        /// <param name="keyEvents">The configured key events bound to the action.</param>
        private static void RegisterKeyEventsIfMissing(StringName action, params InputEventKey[] keyEvents)
        {
            if (!InputMap.HasAction(action))
            {
                InputMap.AddAction(action, 0.2f);

                int index = 0;
                while (index < keyEvents.Length)
                {
                    InputEventKey keyEvent = keyEvents[index];
                    if (keyEvent != null)
                    {
                        InputMap.ActionAddEvent(action, keyEvent);
                    }
                    else
                    {
                        //Do nothing
                    }

                    index++;
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RegisterKeyEventsIfMissing

        #endregion Methods
    }
}
