using System.Diagnostics.CodeAnalysis;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.Observables.Collections;
using Laminar.Domain.Observables.Value;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Extensions;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginInfo(string id) : IPluginInfo
{
    private static readonly Comparer<SemanticVersion> ReverseDirectionComparer =
        Comparer<SemanticVersion>.Create((x, y) => y.CompareTo(x)); 
    
    private readonly SortedList<SemanticVersion, IList<IPluginSource>> _sortedVersions = new(ReverseDirectionComparer);
    private readonly ObservableList<SemanticVersion> _allVersions = [];
    private readonly ObservableValue<SemanticVersion?> _latestVersion = new(null);
    
    public string Id { get; } = id;

    public IReadOnlyObservableList<SemanticVersion> AllVersions => _allVersions;

    public IReadOnlyObservableValue<SemanticVersion?> LatestVersion => _latestVersion;

    public bool HasVersion(SemanticVersion version, [NotNullWhen(true)] out IReadOnlyList<IPluginSource>? sources)
    {
        if (!_sortedVersions.TryGetValue(version, out var sourcesList))
        {
            sources = null;
            return false;
        }

        sources = sourcesList.AsReadOnly();
        return true;
    }

    public void AddVersion(SemanticVersion version, IPluginSource source)
    {
        if (_sortedVersions.TryGetValue(version, out var sources))
        {
            sources.AddWithoutDuplicating(source);
            return;
        }

        _sortedVersions.Add(version, [source]);
        _allVersions.Insert(_sortedVersions.IndexOfKey(version), version);
        UpdateLatestVersion();
    }

    public void RemoveVersion(SemanticVersion version, IPluginSource source)
    {
        if (!_sortedVersions.TryGetValue(version, out var sources))
        {
            return;
        }
        
        sources.Remove(source);
        if (sources.Count != 0) return;
        
        var versionIndex = _sortedVersions.IndexOfKey(version);
        _sortedVersions.Remove(version);
        _allVersions.RemoveAt(versionIndex);
        UpdateLatestVersion();
    }

    private void UpdateLatestVersion()
    {
        _latestVersion.Value = _sortedVersions.Count > 0 ? _sortedVersions.GetKeyAtIndex(0) : null;
    }
}