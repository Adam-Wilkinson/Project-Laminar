using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests;

public static class PluginInfoTests
{
    private const string PluginId = "plugin.test";

    public class Constructor
    {
        [Fact]
        public void ShouldSetPluginId()
        {
            var sut = CreateFactory();

            sut.Id.Should().Be(PluginId);
        }

        [Fact]
        public void ShouldInitializeWithNoVersions()
        {
            var sut = CreateFactory();

            sut.AllVersions.Should().BeEmpty();
        }

        [Fact]
        public void ShouldInitializeLatestVersionAsNull()
        {
            var sut = CreateFactory();

            sut.LatestVersion.Value.Should().BeNull();
        }
    }

    public class HasVersion
    {
        [Fact]
        public void ShouldReturnTrueWhenVersionExists()
        {
            var version = CreateVersion("1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, source);

            var result = sut.HasVersion(version, out var sources);

            result.Should().BeTrue();
            sources.Should().ContainSingle().Which.Should().BeSameAs(source);
        }

        [Fact]
        public void ShouldReturnFalseWhenVersionDoesNotExist()
        {
            var sut = CreateFactory();

            var result = sut.HasVersion(CreateVersion("1.0.0"), out var sources);

            result.Should().BeFalse();
            sources.Should().BeNull();
        }

        [Fact]
        public void ShouldReturnAllSourcesForVersion()
        {
            var version = CreateVersion("1.0.0");
            var firstSource = CreateSource();
            var secondSource = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, firstSource);
            sut.AddVersion(version, secondSource);

            sut.HasVersion(version, out var sources).Should().BeTrue();
            sources.Should().HaveCount(2);
            sources.Should().Contain(firstSource);
            sources.Should().Contain(secondSource);
        }
    }

    public class AddVersion
    {
        [Fact]
        public void ShouldAddVersion()
        {
            var version = CreateVersion("1.0.0");
            var sut = CreateFactory();

            sut.AddVersion(version, CreateSource());

            sut.AllVersions.Should().ContainSingle().Which.Should().Be(version);
        }

        [Fact]
        public void ShouldAddSourceToExistingVersion()
        {
            var version = CreateVersion("1.0.0");
            var firstSource = CreateSource();
            var secondSource = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, firstSource);
            sut.AddVersion(version, secondSource);

            sut.HasVersion(version, out var sources).Should().BeTrue();
            sources.Should().HaveCount(2);
        }

        [Fact]
        public void ShouldNotAddDuplicateSource()
        {
            var version = CreateVersion("1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, source);
            sut.AddVersion(version, source);

            sut.HasVersion(version, out var sources).Should().BeTrue();
            sources.Should().ContainSingle().Which.Should().BeSameAs(source);
        }

        [Fact]
        public void ShouldSortVersionsInDescendingOrder()
        {
            var first = CreateVersion("1.0.0");
            var second = CreateVersion("3.0.0");
            var third = CreateVersion("2.0.0");
            var sut = CreateFactory();

            sut.AddVersion(first, CreateSource());
            sut.AddVersion(second, CreateSource());
            sut.AddVersion(third, CreateSource());

            sut.AllVersions.Should().Equal(second, third, first);
        }

        [Fact]
        public void ShouldSetLatestVersionWhenFirstVersionIsAdded()
        {
            var version = CreateVersion("1.0.0");
            var sut = CreateFactory();

            sut.AddVersion(version, CreateSource());

            sut.LatestVersion.Value.Should().Be(version);
        }

        [Fact]
        public void ShouldUpdateLatestVersionWhenNewerVersionIsAdded()
        {
            var first = CreateVersion("1.0.0");
            var newer = CreateVersion("2.0.0");
            var sut = CreateFactory();

            sut.AddVersion(first, CreateSource());
            sut.AddVersion(newer, CreateSource());

            sut.LatestVersion.Value.Should().Be(newer);
        }

        [Fact]
        public void ShouldNotUpdateLatestVersionWhenOlderVersionIsAdded()
        {
            var latest = CreateVersion("2.0.0");
            var older = CreateVersion("1.0.0");
            var sut = CreateFactory();

            sut.AddVersion(latest, CreateSource());
            sut.AddVersion(older, CreateSource());

            sut.LatestVersion.Value.Should().Be(latest);
        }

        [Fact]
        public void ShouldNotChangeLatestVersionWhenSourceIsAddedToExistingVersion()
        {
            var version = CreateVersion("1.0.0");
            var sut = CreateFactory();

            sut.AddVersion(version, CreateSource());
            sut.AddVersion(version, CreateSource());

            sut.LatestVersion.Value.Should().Be(version);
        }
    }

    public class RemoveVersion
    {
        [Fact]
        public void ShouldDoNothingWhenVersionDoesNotExist()
        {
            var sut = CreateFactory();

            sut.RemoveVersion(CreateVersion("1.0.0"), CreateSource());

            sut.AllVersions.Should().BeEmpty();
            sut.LatestVersion.Value.Should().BeNull();
        }

        [Fact]
        public void ShouldRemoveSourceFromExistingVersion()
        {
            var version = CreateVersion("1.0.0");
            var firstSource = CreateSource();
            var secondSource = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, firstSource);
            sut.AddVersion(version, secondSource);

            sut.RemoveVersion(version, firstSource);

            sut.HasVersion(version, out var sources).Should().BeTrue();
            sources.Should().ContainSingle().Which.Should().BeSameAs(secondSource);
        }

        [Fact]
        public void ShouldKeepVersionWhenOtherSourcesRemain()
        {
            var version = CreateVersion("1.0.0");
            var sut = CreateFactory();
            var firstSource = CreateSource();
            var secondSource = CreateSource();

            sut.AddVersion(version, firstSource);
            sut.AddVersion(version, secondSource);

            sut.RemoveVersion(version, firstSource);

            sut.AllVersions.Should().ContainSingle().Which.Should().Be(version);
        }

        [Fact]
        public void ShouldRemoveVersionWhenLastSourceIsRemoved()
        {
            var version = CreateVersion("1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, source);

            sut.RemoveVersion(version, source);

            sut.AllVersions.Should().BeEmpty();
            sut.HasVersion(version, out _).Should().BeFalse();
        }

        [Fact]
        public void ShouldClearLatestVersionWhenLastVersionIsRemoved()
        {
            var version = CreateVersion("1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, source);
            sut.RemoveVersion(version, source);

            sut.LatestVersion.Value.Should().BeNull();
        }

        [Fact]
        public void ShouldUpdateLatestVersionWhenLatestVersionIsRemoved()
        {
            var older = CreateVersion("1.0.0");
            var latest = CreateVersion("2.0.0");
            var latestSource = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(older, CreateSource());
            sut.AddVersion(latest, latestSource);

            sut.RemoveVersion(latest, latestSource);

            sut.LatestVersion.Value.Should().Be(older);
        }

        [Fact]
        public void ShouldKeepLatestVersionWhenOlderVersionIsRemoved()
        {
            var older = CreateVersion("1.0.0");
            var latest = CreateVersion("2.0.0");
            var sut = CreateFactory();
            var olderSource = CreateSource();

            sut.AddVersion(older, olderSource);
            sut.AddVersion(latest, CreateSource());

            sut.RemoveVersion(older, olderSource);

            sut.LatestVersion.Value.Should().Be(latest);
        }

        [Fact]
        public void ShouldDoNothingWhenSourceDoesNotExist()
        {
            var version = CreateVersion("1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(version, source);

            sut.RemoveVersion(version, CreateSource());

            sut.AllVersions.Should().ContainSingle().Which.Should().Be(version);
            sut.HasVersion(version, out var sources).Should().BeTrue();
            sources.Should().ContainSingle().Which.Should().BeSameAs(source);
            sut.LatestVersion.Value.Should().Be(version);
        }

        [Fact]
        public void ShouldRemoveCorrectVersionWhenRemovingMiddleVersion()
        {
            var first = CreateVersion("1.0.0");
            var middle = CreateVersion("2.0.0");
            var latest = CreateVersion("3.0.0");
            var middleSource = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(first, CreateSource());
            sut.AddVersion(middle, middleSource);
            sut.AddVersion(latest, CreateSource());

            sut.RemoveVersion(middle, middleSource);

            sut.AllVersions.Should().Equal(latest, first);
            sut.LatestVersion.Value.Should().Be(latest);
        }

        [Fact]
        public void ShouldRemoveCorrectVersionWhenRemovingLatestVersion()
        {
            var first = CreateVersion("1.0.0");
            var latest = CreateVersion("2.0.0");
            var latestSource = CreateSource();
            var sut = CreateFactory();

            sut.AddVersion(first, CreateSource());
            sut.AddVersion(latest, latestSource);

            sut.RemoveVersion(latest, latestSource);

            sut.AllVersions.Should().ContainSingle().Which.Should().Be(first);
            sut.LatestVersion.Value.Should().Be(first);
        }
    }

    private static PluginInfo CreateFactory() => new(PluginId);

    private static SemanticVersion CreateVersion(string version) => new(version);

    private static IPluginSource CreateSource() => Substitute.For<IPluginSource>();
}
