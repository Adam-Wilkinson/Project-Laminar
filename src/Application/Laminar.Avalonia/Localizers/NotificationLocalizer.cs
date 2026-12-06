using Laminar.Avalonia.Controls;
using Laminar.Avalonia.Translations;
using Laminar.Domain.Notifications;
using Laminar.Domain.Notifications.Resolutions;
using Laminar.Domain.ValueObjects;

namespace Laminar.Avalonia.Localizers;

public static class NotificationLocalizer
{
    public static NotificationDisplayItem Localize(INotification notification) => notification.Type switch
    {
        NotificationType.NodeSourcePluginMissing when notification is IResolvableNotification<VersionedPluginId, NodePluginNotInstalledResolution> n 
            => n.Localize(string.Format(Strings.MissingPlugin.CurrentValue, n.Data.Localize()), 
            0, 
            (Strings.InstallPlugin.CurrentValue, NodePluginNotInstalledResolution.InstallPlugin), 
            (Strings.DeleteNode.CurrentValue, NodePluginNotInstalledResolution.DeleteNode)),
        NotificationType.PluginDoesNotContainNode when notification is IDismissableNotification<VersionedPluginId> n 
            => n.Localize(string.Format(Strings.PluginDoesNotContainNode.CurrentValue, n.Data.Localize()), Strings.DeleteNode.CurrentValue),
        NotificationType.RuntimeLoadingPlugin when notification is INotification<VersionedPluginId> n 
            => n.Localize(string.Format(Strings.RuntimeLoadingPlugin.CurrentValue, n.Data.Localize())),
        NotificationType.RuntimePluginNotFound when notification is IDismissableNotification<VersionedPluginId> n 
            => n.Localize(string.Format(Strings.RuntimePluginNotFound.CurrentValue, n.Data.Localize())),
        NotificationType.LoadingFolderContents when notification is INotification n
            => n.Localize(Strings.LoadingFolderContents.CurrentValue),
        NotificationType.ErrorCreatingNode when notification is INotification<string> n
            => n.Localize(string.Format(Strings.ErrorCreatingNode.CurrentValue, n.Data)),
        _ => throw new ArgumentOutOfRangeException()
    };

    private static NotificationDisplayItem Localize<T>(this IResolvableNotification<T> resolvable, string message, int autoResolveIndex, params ReadOnlySpan<(string, T)> resolutions)
    {
        List<NotificationResolution> notificationResolutions = new(resolutions.Length);
        foreach (var (text, parameter) in resolutions)
        {
            notificationResolutions.Add(new NotificationResolution(text, () => resolvable.Resolve(parameter)));
        }

        return new NotificationDisplayItem(resolvable.Severity, message, notificationResolutions, null, autoResolveIndex);
    }

    private static NotificationDisplayItem Localize(this IDismissableNotification dismissable, string message, string? dismissMessage = null) 
        => dismissMessage is null 
            ? new(dismissable.Severity, message, [], dismissable.Dismiss)
            : new(dismissable.Severity, message, [new NotificationResolution(dismissMessage, dismissable.Dismiss)], null, 0);

    private static NotificationDisplayItem Localize(this INotification lifetimeControlled, string message)
        => new(lifetimeControlled.Severity, message, []);
}