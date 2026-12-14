#nullable enable
using System;
using Core.Services.Contracts;
using Godot;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Services
{
    /// <summary>
    /// Autoload service locator hosting the <see cref="IServiceProvider"/> built during <see cref="_EnterTree"/>.
    /// </summary>
    public partial class ServiceLocator : Node
    {
        #region Properties

        /// <summary>
        /// Singleton autoload instance reference.
        /// </summary>
        private static ServiceLocator? _instance;

        /// <summary>
        /// Optional fallback host node that initialized <see cref="Provider"/> when running without autoloads.
        /// </summary>
        private static Node? _fallbackOwner;

        /// <summary>
        /// Gets the global service provider built from all registered core services.
        /// </summary>
        public static IServiceProvider? Provider { get; private set; }

        #endregion Properties

        #region Methods

        #region _EnterTree
        /// <summary>
        /// Called when the autoload node enters the scene tree.
        /// Ensures input actions are registered and builds the DI container before any scene's <c>_Ready</c>.
        /// </summary>
        public override void _EnterTree()
        {
            if (!Engine.IsEditorHint())
            {
                if (ServiceLocator._instance == null)
                {
                    ServiceLocator._instance = this;
                    InputActions.EnsureRegistered();

                    ServiceCollection services = new ServiceCollection();
                    GameBootstrapper.RegisterServices(services, this.GetTree());

                    ServiceLocator.Provider = services.BuildServiceProvider();

                    ILogService? logService = ServiceLocator.Provider.GetService<ILogService>();
                    IGameVersionService? versionService = ServiceLocator.Provider.GetService<IGameVersionService>();
                    if (logService != null)
                    {
                        string versionText = versionService != null ? versionService.FullVersion : "unknown";
                        logService.Info<ServiceLocator>($"ServiceLocator initialized ({versionText}).");
                    }
                    else
                    {
                        //Do nothing
                    }
                }
                else
                {
                    this.QueueFree();
                }
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _EnterTree

        #region _ExitTree
        /// <summary>
        /// Clears static references when the singleton autoload leaves the scene tree.
        /// </summary>
        public override void _ExitTree()
        {
            if (ServiceLocator._instance == this)
            {
                if (ServiceLocator.Provider is IDisposable disposableProvider)
                {
                    disposableProvider.Dispose();
                }
                else
                {
                    //Do nothing
                }

                ServiceLocator.Provider = null;
                ServiceLocator._instance = null;
                ServiceLocator._fallbackOwner = null;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion _ExitTree

        #region EnsureFallbackProvider
        /// <summary>
        /// Initializes <see cref="Provider"/> for standalone or custom <see cref="SceneTree"/> launches where
        /// autoloads are skipped, recording <paramref name="owner"/> for deterministic disposal on tree exit.
        /// </summary>
        /// <param name="owner">The root host node requesting fallback DI initialization.</param>
        /// <param name="sceneTree">Optional active <see cref="SceneTree"/> instance.</param>
        public static void EnsureFallbackProvider(Node owner, SceneTree? sceneTree)
        {
            if (!Engine.IsEditorHint() && owner != null && ServiceLocator.Provider == null)
            {
                InputActions.EnsureRegistered();
                ServiceCollection services = new ServiceCollection();
                GameBootstrapper.RegisterServices(services, sceneTree);
                ServiceLocator.Provider = services.BuildServiceProvider();
                ServiceLocator._fallbackOwner = owner;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion EnsureFallbackProvider

        #region ReleaseFallbackProvider
        /// <summary>
        /// Disposes <see cref="Provider"/> if it was created via <see cref="EnsureFallbackProvider"/> by <paramref name="owner"/>.
        /// </summary>
        /// <param name="owner">The host node leaving the scene tree.</param>
        public static void ReleaseFallbackProvider(Node owner)
        {
            if (owner != null &&
                ServiceLocator._instance == null &&
                ReferenceEquals(ServiceLocator._fallbackOwner, owner))
            {
                if (ServiceLocator.Provider is IDisposable disposableProvider)
                {
                    disposableProvider.Dispose();
                }
                else
                {
                    //Do nothing
                }

                ServiceLocator.Provider = null;
                ServiceLocator._fallbackOwner = null;
            }
            else
            {
                //Do nothing
            }
        }
        #endregion ReleaseFallbackProvider

        #endregion Methods
    }
}
