#nullable enable
using Core.Services;
using Core.Services.Contracts;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Scripts.Core;

namespace UI.Crosshair
{
    /// <summary>
    /// Center-screen first-person HUD crosshair widget displaying <c>res://assets/ui/IcnCrosshair.png</c>
    /// (<c>32x32</c> bottom-to-center and right-to-center lines) without intercepting mouse input.
    /// </summary>
    public partial class UiCrosshair : TextureRect
    {
        #region Properties

        /// <summary>
        /// Canonical Godot resource path to the <c>32x32</c> RGBA crosshair icon.
        /// </summary>
        private const string DefaultCrosshairTexturePath = "res://assets/ui/IcnCrosshair.png";

        /// <summary>
        /// Gets or sets a value indicating whether the crosshair hides automatically when mouse capture is released.
        /// </summary>
        [Export]
        public bool HideWhenMouseVisible { get; set; } = true;

        /// <summary>
        /// Optional feature toggle service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private IFeatureService? _featureService;

        /// <summary>
        /// Optional pause service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private IPauseService? _pauseService;

        /// <summary>
        /// Optional structured log service resolved from <see cref="ServiceLocator"/>.
        /// </summary>
        private ILogService? _logService;

        /// <summary>
        /// Cached viewport reference used to detach the <see cref="Viewport.SizeChanged"/> handler cleanly.
        /// </summary>
        private Viewport? _boundViewport;

        #endregion Properties

        #region Construction

        #region UiCrosshair
        /// <summary>
        /// Initializes a new instance of the <see cref="UiCrosshair"/> class.
        /// </summary>
        public UiCrosshair()
        {
        }
        #endregion UiCrosshair

        #endregion Construction

        #region Methods

        #region _Ready
        /// <summary>
        /// Configures pixel-exact <c>Nearest</c> presentation, mouse input pass-through, centered bounds,
        /// and initial feature/capture visibility when entering the scene tree.
        /// </summary>
        public override void _Ready()
        {
            this.MouseFilter = Control.MouseFilterEnum.Ignore;
            this.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
            this.ExpandMode = TextureRect.ExpandModeEnum.KeepSize;
            this.StretchMode = TextureRect.StretchModeEnum.KeepCentered;

            if (this.Texture == null && ResourceLoader.Exists(UiCrosshair.DefaultCrosshairTexturePath))
            {
                this.Texture = ResourceLoader.Load<Texture2D>(UiCrosshair.DefaultCrosshairTexturePath);
            }
            else
            {
                //Do nothing
            }

            this.ApplyCenteredAnchors();

            if (!Engine.IsEditorHint())
            {
                this._featureService = ServiceLocator.Provider?.GetService<IFeatureService>();
                this._pauseService = ServiceLocator.Provider?.GetService<IPauseService>();
                this._logService = ServiceLocator.Provider?.GetService<ILogService>();

                Viewport? viewport = this.GetViewport();
                if (viewport != null)
                {
                    this._boundViewport = viewport;
                    this._boundViewport.SizeChanged += this.OnViewportSizeChanged;
                }
                else
                {
                    //Do nothing
                }

                if (this._pauseService != null)
                {
                    this._pauseService.PauseStateChanged += this.OnPauseStateChanged;
                }
                else
                {
                    //Do nothing
                }

                this.RefreshVisibility();
                this._logService?.Info<UiCrosshair>("UiCrosshair initialized at viewport center.");
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Ready

        #region _ExitTree
        /// <summary>
        /// Disconnects viewport resize and pause state subscriptions cleanly when leaving the scene tree.
        /// </summary>
        public override void _ExitTree()
        {
            if (this._boundViewport != null && GodotObject.IsInstanceValid(this._boundViewport))
            {
                this._boundViewport.SizeChanged -= this.OnViewportSizeChanged;
            }
            else
            {
                //Do nothing
            }

            if (this._pauseService != null)
            {
                this._pauseService.PauseStateChanged -= this.OnPauseStateChanged;
            }
            else
            {
                //Do nothing
            }

            this._boundViewport = null;
            base._ExitTree();
        }
        #endregion _ExitTree

        #region _Notification
        /// <summary>
        /// Refreshes crosshair visibility when the application window gains or loses OS focus.
        /// </summary>
        /// <param name="what">The Godot notification identifier.</param>
        public override void _Notification(int what)
        {
            base._Notification(what);

            if (!Engine.IsEditorHint() &&
                (what == (int)Node.NotificationApplicationFocusIn ||
                 what == (int)Node.NotificationApplicationFocusOut))
            {
                this.RefreshVisibility();
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _Notification

        #region OnPauseStateChanged
        /// <summary>
        /// Refreshes crosshair visibility immediately whenever system or tactical pause transitions occur.
        /// </summary>
        /// <param name="isSystemPaused">Whether modal system pause is active.</param>
        /// <param name="isTacticalPaused">Whether tactical gameplay pause is active.</param>
        private void OnPauseStateChanged(bool isSystemPaused, bool isTacticalPaused)
        {
            this.RefreshVisibility();
        }
        #endregion OnPauseStateChanged

        #region OnViewportSizeChanged
        /// <summary>
        /// Re-applies centered anchor offsets and refreshes visibility when the active viewport dimensions change.
        /// </summary>
        private void OnViewportSizeChanged()
        {
            this.ApplyCenteredAnchors();
            this.RefreshVisibility();
        }
        #endregion OnViewportSizeChanged

        #region ApplyCenteredAnchors
        /// <summary>
        /// Positions the <c>32x32</c> crosshair widget so its <c>(16, 16)</c> midpoint aligns with the exact viewport center.
        /// </summary>
        private void ApplyCenteredAnchors()
        {
            float iconWidth = CrosshairLayout.DefaultIconWidth;
            float iconHeight = CrosshairLayout.DefaultIconHeight;

            if (this.Texture != null)
            {
                Vector2 texSize = this.Texture.GetSize();
                if (texSize.X > 0.0f && texSize.Y > 0.0f)
                {
                    iconWidth = texSize.X;
                    iconHeight = texSize.Y;
                }
                else
                {
                    //Do nothing
                }
            }
            else
            {
                //Do nothing
            }

            CrosshairBounds zeroOriginBounds = CrosshairLayout.ComputeCenteredBounds(0.0f, 0.0f, iconWidth, iconHeight);
            float halfWidth = zeroOriginBounds.Width * 0.5f;
            float halfHeight = zeroOriginBounds.Height * 0.5f;

            this.AnchorLeft = 0.5f;
            this.AnchorTop = 0.5f;
            this.AnchorRight = 0.5f;
            this.AnchorBottom = 0.5f;
            this.OffsetLeft = -halfWidth;
            this.OffsetTop = -halfHeight;
            this.OffsetRight = halfWidth;
            this.OffsetBottom = halfHeight;
            this.CustomMinimumSize = new Vector2(zeroOriginBounds.Width, zeroOriginBounds.Height);
        }
        #endregion ApplyCenteredAnchors

        #region RefreshVisibility
        /// <summary>
        /// Evaluates <see cref="CrosshairLayout.ShouldBeVisibleDuringGameplay"/> and updates <see cref="CanvasItem.Visible"/> only on transitions.
        /// </summary>
        public void RefreshVisibility()
        {
            bool isFeatureEnabled = this._featureService != null
                ? this._featureService.IsCrosshairEnabled
                : true;
            bool isMouseCaptured = Input.MouseMode == Input.MouseModeEnum.Captured;
            bool isSystemPaused = (this._pauseService != null && this._pauseService.IsSystemPaused) ||
                                  (this.IsInsideTree() && (this.GetTree()?.Paused ?? false));
            bool shouldShow = CrosshairLayout.ShouldBeVisibleDuringGameplay(
                isFeatureEnabled,
                isMouseCaptured,
                this.HideWhenMouseVisible,
                isSystemPaused);

            if (this.Visible != shouldShow)
            {
                this.Visible = shouldShow;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RefreshVisibility

        #endregion Methods
    }
}
