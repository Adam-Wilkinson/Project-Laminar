using Laminar.Domain;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Provides functionality for installing plugins from directories on the file system.
/// </summary>
public interface IPluginInstaller
{
    /// <summary>
    /// Installs a plugin from the specified directory
    /// </summary>
    /// <param name="directory">The directory containing the plugin files, including its <c>manifest.json</c>.</param>
    /// <param name="pluginId">The versioned identifier to associate with the plugin installation.</param>
    /// <param name="context">The modification context used by the plugin installation.</param>
    /// <param name="cancellationToken">A token used to request cancellation of the installation operation.</param>
    /// <returns>
    /// A <see cref="MayError{T}"/> containing the resulting <see cref="IPluginInstallation"/>
    /// on success, or an error describing why the installation failed.
    /// </returns>
    /// <remarks>
    /// Plugin types that cannot be instantiated because they lack a public parameterless
    /// constructor are skipped. If no valid plugin implementations are discovered,
    /// the installation fails.
    /// </remarks>
    public Task<MayError<IPluginInstallation>> InstallFromFolder(
        FileSystemPath directory,
        VersionedPluginId pluginId,
        IPluginModificationContext context,
        CancellationToken cancellationToken = default);
}