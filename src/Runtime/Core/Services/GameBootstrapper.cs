#nullable enable
using Core.Services.Contracts;
using Core.Services.Implementations;
using Godot;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Services
{
    /// <summary>
    /// Responsible for registering core application services into the dependency injection container.
    /// </summary>
    public static class GameBootstrapper
    {
        #region Methods

        #region RegisterServices
        /// <summary>
        /// Registers all core services for the showcase into the provided service collection.
        /// </summary>
        /// <param name="services">The DI service collection to populate.</param>
        /// <param name="sceneTree">Optional active <see cref="SceneTree"/> instance.</param>
        public static void RegisterServices(IServiceCollection services, SceneTree? sceneTree = null)
        {
            if (services != null)
            {
                if (sceneTree != null)
                {
                    services.AddSingleton<SceneTree>(sceneTree);
                }
                else
                {
                    //Do nothing
                }

                services.AddSingleton<ILogService, Log4NetLogService>();
                services.AddSingleton<IGameVersionService, GameVersionService>();
                services.AddSingleton<ISettingsService>(provider =>
                    new SettingsService(provider.GetService<ILogService>()));
                services.AddSingleton<IFeatureService>(provider =>
                    new FeatureService(provider.GetService<ISettingsService>()));
                services.AddSingleton<IPauseService>(provider =>
                    new PauseService(
                        sceneTree,
                        provider.GetService<ILogService>(),
                        provider.GetService<IFeatureService>()));
                services.AddSingleton<ICharacterSelectionService>(provider =>
                    new CharacterSelectionService(
                        provider.GetService<IFeatureService>(),
                        provider.GetService<ISettingsService>(),
                        provider.GetService<ILogService>(),
                        null,
                        null,
                        null,
                        path => ResourceLoader.Exists(path)));
            }
            else
            {
                //Do nothing
            }
        }
        #endregion RegisterServices

        #endregion Methods
    }
}
