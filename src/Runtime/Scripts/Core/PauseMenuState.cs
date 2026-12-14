#nullable enable
using System.Collections.Generic;

namespace Scripts.Core
{
    /// <summary>
    /// Identifies the active modal layer within the Escape Pause Menu hierarchy.
    /// </summary>
    public enum PauseModalView
    {
        /// <summary>
        /// Gameplay active with all modal screens hidden.
        /// </summary>
        Hidden = 0,

        /// <summary>
        /// Primary Escape Pause Menu modal screen visible.
        /// </summary>
        PauseRoot = 1,

        /// <summary>
        /// Dedicated two-column Character Selection and Live 3D Preview modal visible.
        /// </summary>
        CharacterSelect = 2
    }

    /// <summary>
    /// Pure C# deterministic constants and two-level modal state transitions for the Escape Pause Menu
    /// and Character Selection sub-screen with zero <c>Godot</c> runtime dependencies.
    /// </summary>
    public sealed class PauseMenuState
    {
        #region Properties

        /// <summary>
        /// Canonical header title displayed at the top of the Pause Menu modal.
        /// </summary>
        public const string MenuTitleText = "PAUSED";

        /// <summary>
        /// Canonical label for the Resume button option.
        /// </summary>
        public const string ResumeOptionLabel = "Resume";

        /// <summary>
        /// Canonical prefix for the Pause Menu character selector button option.
        /// </summary>
        public const string CharacterOptionPrefix = "Character: ";

        /// <summary>
        /// Canonical label for the Quit button option.
        /// </summary>
        public const string QuitOptionLabel = "Quit";

        /// <summary>
        /// Gets the active modal view level in the pause hierarchy.
        /// </summary>
        public PauseModalView CurrentView { get; private set; }

        /// <summary>
        /// Gets a value indicating whether any Pause Menu modal screen is currently open.
        /// </summary>
        public bool IsOpen
        {
            get
            {
                bool result = this.CurrentView != PauseModalView.Hidden;
                return result;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the player has requested application termination via <c>Quit</c>.
        /// </summary>
        public bool IsQuitRequested { get; private set; }

        /// <summary>
        /// Gets the currently selected character profile identifier tracked by the Pause Menu state.
        /// </summary>
        public string SelectedProfileId { get; private set; }

        /// <summary>
        /// Gets the currently selected character model variant tracked by the Pause Menu state.
        /// </summary>
        public CharacterModelVariant SelectedCharacterVariant { get; private set; }

        #endregion Properties

        #region Construction

        #region PauseMenuState
        /// <summary>
        /// Initializes a new instance of the <see cref="PauseMenuState"/> class in the closed gameplay state.
        /// </summary>
        public PauseMenuState()
        {
            this.CurrentView = PauseModalView.Hidden;
            this.IsQuitRequested = false;
            this.SelectedProfileId = CharacterCatalog.DefaultProfile.ProfileId;
            this.SelectedCharacterVariant = CharacterModelVariant.Female;
        }
        #endregion PauseMenuState

        #endregion Construction

        #region Methods

        #region ToggleEscape
        /// <summary>
        /// Processes an <c>Escape</c> (<c>ui_pause_menu_toggle</c>) press:
        /// opens <see cref="PauseModalView.PauseRoot"/> from gameplay, closes <see cref="PauseModalView.PauseRoot"/>
        /// back to gameplay, or pops one modal level from <see cref="PauseModalView.CharacterSelect"/> back to
        /// <see cref="PauseModalView.PauseRoot"/> without unpausing.
        /// </summary>
        /// <returns>The updated <see cref="IsOpen"/> state after handling the toggle.</returns>
        public bool ToggleEscape()
        {
            bool result = this.IsOpen;

            if (!this.IsQuitRequested)
            {
                if (this.CurrentView == PauseModalView.Hidden)
                {
                    this.CurrentView = PauseModalView.PauseRoot;
                }
                else if (this.CurrentView == PauseModalView.CharacterSelect)
                {
                    this.CurrentView = PauseModalView.PauseRoot;
                }
                else
                {
                    this.CurrentView = PauseModalView.Hidden;
                }

                result = this.IsOpen;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ToggleEscape

        #region Open
        /// <summary>
        /// Opens the root Pause Menu modal unless quit has already been requested.
        /// </summary>
        /// <returns><c>true</c> if the menu is open after the call; otherwise, <c>false</c>.</returns>
        public bool Open()
        {
            bool result = false;

            if (!this.IsQuitRequested)
            {
                if (this.CurrentView == PauseModalView.Hidden)
                {
                    this.CurrentView = PauseModalView.PauseRoot;
                }
                else
                {
                    //Do nothing
                }

                result = true;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion Open

        #region OpenCharacterSelect
        /// <summary>
        /// Transitions from <see cref="PauseModalView.PauseRoot"/> into <see cref="PauseModalView.CharacterSelect"/>
        /// unless quit has been requested.
        /// </summary>
        /// <returns>The updated <see cref="CurrentView"/>.</returns>
        public PauseModalView OpenCharacterSelect()
        {
            if (!this.IsQuitRequested && this.CurrentView == PauseModalView.PauseRoot)
            {
                this.CurrentView = PauseModalView.CharacterSelect;
            }
            else
            {
                //Do nothing
            }

            PauseModalView result = this.CurrentView;
            return result;
        }
        #endregion OpenCharacterSelect

        #region CloseCharacterSelect
        /// <summary>
        /// Pops <see cref="PauseModalView.CharacterSelect"/> back to <see cref="PauseModalView.PauseRoot"/>.
        /// </summary>
        /// <returns>The updated <see cref="CurrentView"/>.</returns>
        public PauseModalView CloseCharacterSelect()
        {
            if (this.CurrentView == PauseModalView.CharacterSelect)
            {
                this.CurrentView = PauseModalView.PauseRoot;
            }
            else
            {
                //Do nothing
            }

            PauseModalView result = this.CurrentView;
            return result;
        }
        #endregion CloseCharacterSelect

        #region Resume
        /// <summary>
        /// Closes all Pause Menu modals and returns to active first-person gameplay.
        /// </summary>
        /// <returns><c>false</c>, indicating the Pause Menu is closed.</returns>
        public bool Resume()
        {
            bool result = false;
            this.CurrentView = PauseModalView.Hidden;
            return result;
        }
        #endregion Resume

        #region RequestQuit
        /// <summary>
        /// Records a <c>Quit</c> selection from the Pause Menu and closes the modal state prior to shutdown.
        /// </summary>
        /// <returns><c>true</c>, indicating application shutdown should execute.</returns>
        public bool RequestQuit()
        {
            bool result = true;
            this.CurrentView = PauseModalView.Hidden;
            this.IsQuitRequested = true;
            return result;
        }
        #endregion RequestQuit

        #region SetSelectedProfileId
        /// <summary>
        /// Updates <see cref="SelectedProfileId"/> and <see cref="SelectedCharacterVariant"/> by resolving
        /// <paramref name="profileId"/> against <paramref name="catalog"/>.
        /// </summary>
        /// <param name="profileId">The character profile identifier to record.</param>
        /// <param name="catalog">Optional character catalog (defaults to <see cref="CharacterCatalog.DefaultProfiles"/>).</param>
        /// <returns>The resolved <see cref="SelectedProfileId"/>.</returns>
        public string SetSelectedProfileId(string? profileId, IReadOnlyList<CharacterRigProfile>? catalog = null)
        {
            CharacterCatalog.TryResolveProfileById(profileId, catalog, out CharacterRigProfile resolved);
            this.SelectedProfileId = resolved.ProfileId;
            this.SelectedCharacterVariant = resolved.Variant;
            string result = this.SelectedProfileId;
            return result;
        }
        #endregion SetSelectedProfileId

        #region SetSelectedCharacterVariant
        /// <summary>
        /// Updates <see cref="SelectedCharacterVariant"/> and <see cref="SelectedProfileId"/>
        /// to a normalized <see cref="CharacterModelVariant"/>.
        /// </summary>
        /// <param name="variant">The character model variant to record.</param>
        /// <returns>The normalized <see cref="SelectedCharacterVariant"/>.</returns>
        public CharacterModelVariant SetSelectedCharacterVariant(CharacterModelVariant variant)
        {
            CharacterModelVariant result = CharacterModelVariant.Female;
            string profileId = CharacterCatalog.FemaleProfile.ProfileId;

            if (variant == CharacterModelVariant.Male)
            {
                result = CharacterModelVariant.Male;
                profileId = CharacterCatalog.MaleProfile.ProfileId;
            }
            else
            {
                //Do nothing
            }

            this.SelectedCharacterVariant = result;
            this.SelectedProfileId = profileId;
            return result;
        }
        #endregion SetSelectedCharacterVariant

        #region CycleSelectedCharacterVariant
        /// <summary>
        /// Cycles <see cref="SelectedCharacterVariant"/> between <see cref="CharacterModelVariant.Female"/>
        /// and <see cref="CharacterModelVariant.Male"/>.
        /// </summary>
        /// <returns>The updated <see cref="SelectedCharacterVariant"/>.</returns>
        public CharacterModelVariant CycleSelectedCharacterVariant()
        {
            CharacterModelVariant nextVariant = FirstPersonKinematics.CycleCharacterVariant(this.SelectedCharacterVariant);
            CharacterModelVariant result = this.SetSelectedCharacterVariant(nextVariant);
            return result;
        }
        #endregion CycleSelectedCharacterVariant

        #region FormatCharacterOptionLabel
        /// <summary>
        /// Formats the legacy Pause Menu character selector button label for the specified <see cref="CharacterModelVariant"/>.
        /// </summary>
        /// <param name="variant">The character model variant to format.</param>
        /// <returns><c>"Character: Female"</c> or <c>"Character: Male"</c>.</returns>
        public static string FormatCharacterOptionLabel(CharacterModelVariant variant)
        {
            string result = string.Concat(PauseMenuState.CharacterOptionPrefix, FirstPersonKinematics.FemaleDisplayName);

            if (variant == CharacterModelVariant.Male)
            {
                result = string.Concat(PauseMenuState.CharacterOptionPrefix, FirstPersonKinematics.MaleDisplayName);
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion FormatCharacterOptionLabel

        #region FormatCharacterMenuEntryLabel
        /// <summary>
        /// Formats the Pause Menu character selection entry button label opening <c>ScrCharacterSelect</c>.
        /// </summary>
        /// <param name="activeProfile">The currently active character rig profile.</param>
        /// <param name="activeIndex">Zero-based index of <paramref name="activeProfile"/> in the roster.</param>
        /// <param name="totalAvailable">Total number of available profiles in the roster.</param>
        /// <returns>Formatted button label (for example, <c>"Character: Female..."</c>).</returns>
        public static string FormatCharacterMenuEntryLabel(
            CharacterRigProfile activeProfile,
            int activeIndex,
            int totalAvailable)
        {
            string displayName = string.IsNullOrWhiteSpace(activeProfile.DisplayName)
                ? CharacterCatalog.DefaultProfile.DisplayName
                : activeProfile.DisplayName.Trim();
            string result = $"{PauseMenuState.CharacterOptionPrefix}{displayName}...";
            return result;
        }
        #endregion FormatCharacterMenuEntryLabel

        #region ShouldCaptureMouse
        /// <summary>
        /// Determines whether the OS mouse cursor should be locked in first-person <c>Captured</c> mode
        /// for a given pause menu state.
        /// </summary>
        /// <param name="isPauseMenuOpen">Whether the Pause Menu (or system pause) is currently active.</param>
        /// <returns><c>true</c> when gameplay is unpaused; <c>false</c> when the Pause Menu is open.</returns>
        public static bool ShouldCaptureMouse(bool isPauseMenuOpen)
        {
            bool result = false;

            if (!isPauseMenuOpen)
            {
                result = true;
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ShouldCaptureMouse

        #endregion Methods
    }
}
