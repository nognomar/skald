namespace Skald.DependencyInjection.Tests;

/// <summary>
/// Tests containers that the build of this project generated.
/// </summary>
public sealed class ContainerTests
{
    private static readonly string[] Construction = ["+Device", "+Renderer", "+SoundFactory", "Create", "+Sound", "+Game"];
    private static readonly string[] Disposal = ["-Game", "-Sound", "-SoundFactory", "-Renderer", "-Device"];

    private readonly Journal _journal = new();

    [Fact]
    public void ServicesAreConstructedOnceInDependencyOrder()
    {
        using var settings = new Settings(_journal);
        using var container = new GameContainer(_journal, settings);

        Assert.Equal(Construction, _journal.Entries);
        Assert.Same(settings, container.Device.Settings);
        Assert.Same(container.Device, container.Renderer.Device);
        Assert.Same(container.Renderer, Assert.IsType<Sound>(container.Sound).Renderer);
        Assert.Same(container.Renderer, container.Game.Renderer);
        Assert.Same(container.Sound, container.Game.Sound);
    }

    [Fact]
    public void ContainersHaveSeparateServices()
    {
        using var settings = new Settings(_journal);
        using var first = new GameContainer(_journal, settings);
        using var second = new GameContainer(_journal, settings);

        Assert.NotSame(first.Device, second.Device);
        Assert.NotSame(first.Sound, second.Sound);
        Assert.Same(first.Device.Settings, second.Device.Settings);
    }

    [Fact]
    public void OwnedServicesAreDisposedOnceInReverseOrder()
    {
        using var settings = new Settings(_journal);
        var container = new GameContainer(_journal, settings);
        _journal.Entries.Clear();

        container.Dispose();
        container.Dispose();

        // The factory and its product are included, the supplied settings are not.
        Assert.Equal(Disposal, _journal.Entries);
    }

    [Fact]
    public void AliasesShareTheInstanceAndItsOwnership()
    {
        var container = new AliasContainer(_journal);
        using (container)
        {
            Assert.Same(container.SteamClient, container.Achievements);
            Assert.Same(container.SteamClient, container.Friends);
            Assert.Same(container.ProfileSource, container.Profile);
            Assert.Equal([container.SteamClient, container.SteamClient, container.ProfileSource], container.SocialPanel.Dependencies);
        }

        Assert.Equal(["+SteamClient", "+ProfileSource", "-ProfileSource", "-SteamClient"], _journal.Entries);
    }

    [Fact]
    public void ExplicitNamesDoNotAffectIdentityAndOwnership()
    {
        using var settings = new Settings(_journal);
        var container = new NamedContainer(_journal, settings);
        using (container)
        {
            Assert.Same(container.ProfileInstance, container.ProfileSource);
            Assert.Same(container.ProfileInstance, container.PublicProfile);
            Assert.Same(container.Gpu, container.Renderer.Device);
            Assert.Same(container.Renderer, Assert.IsType<Sound>(container.Audio).Renderer);
        }

        Assert.Equal(
            ["+ProfileSource", "+Device", "+Renderer", "+SoundFactory", "Create", "+Sound", "-Sound", "-SoundFactory", "-Renderer", "-Device", "-ProfileSource"],
            _journal.Entries);
    }

    [Fact]
    public void RegistrationsOfOneImplementationHaveDistinctInstances()
    {
        var container = new DistinctContainer(_journal);
        using (container)
        {
            Assert.NotSame(container.SteamClient, container.Achievements);
            Assert.NotSame(container.SteamClient, container.Friends);
            Assert.NotSame(container.Achievements, container.Friends);
        }

        Assert.Equal(3, _journal.Entries.Count(entry => entry == "+SteamClient"));
        Assert.Equal(3, _journal.Entries.Count(entry => entry == "-SteamClient"));
    }

    [Theory]
    [InlineData("+Device", new string[0])]
    [InlineData("+Renderer", new[] { "-Device" })]
    [InlineData("+SoundFactory", new[] { "-Renderer", "-Device" })]
    [InlineData("Create", new[] { "-SoundFactory", "-Renderer", "-Device" })]
    [InlineData("+Sound", new[] { "-SoundFactory", "-Renderer", "-Device" })]
    [InlineData("+Game", new[] { "-Sound", "-SoundFactory", "-Renderer", "-Device" })]
    public void FailedConstructionDisposesWhatWasConstructed(string failingEntry, string[] expectedDisposal)
    {
        using var settings = new Settings(_journal);
        var failure = _journal.FailAt(failingEntry);

        var exception = Assert.Throws<InvalidOperationException>(CreateContainer);

        Assert.Same(failure, exception);
        Assert.Contains(nameof(Journal.Record), exception.StackTrace);
        Assert.Equal([.. Construction.TakeWhile(entry => entry != failingEntry), failingEntry, .. expectedDisposal], _journal.Entries);

        void CreateContainer()
        {
            _ = new GameContainer(_journal, settings);
        }
    }

    [Fact]
    public void CleanupFailuresArePreservedTogetherWithTheConstructionFailure()
    {
        using var settings = new Settings(_journal);
        var construction = _journal.FailAt("+Game");
        var firstCleanup = _journal.FailAt("-Sound");
        var secondCleanup = _journal.FailAt("-Renderer");

        var exception = Assert.Throws<AggregateException>(CreateContainer);

        Assert.Equal([construction, firstCleanup, secondCleanup], exception.InnerExceptions);
        Assert.Equal([.. Construction, "-Sound", "-SoundFactory", "-Renderer", "-Device"], _journal.Entries);

        void CreateContainer()
        {
            _ = new GameContainer(_journal, settings);
        }
    }

    [Fact]
    public void FailedDisposalDoesNotPreventOtherDisposals()
    {
        using var settings = new Settings(_journal);
        var container = new GameContainer(_journal, settings);
        _journal.Entries.Clear();
        var first = _journal.FailAt("-Game");
        var second = _journal.FailAt("-Device");

        var exception = Assert.Throws<AggregateException>(container.Dispose);
        container.Dispose();

        Assert.Equal([first, second], exception.InnerExceptions);
        Assert.Equal(Disposal, _journal.Entries);
    }

    [Fact]
    public void AsyncOnlyProductIsRejectedAtRuntime()
    {
        using var settings = new Settings(_journal);

        var exception = Assert.Throws<InvalidOperationException>(CreateContainer);

        Assert.Contains(nameof(AsyncOnlySound), exception.Message);
        Assert.Equal(["+Device", "-Device"], _journal.Entries);

        void CreateContainer()
        {
            _ = new AsyncOnlyContainer(_journal, settings);
        }
    }

    [Fact]
    public void ServiceMayDisposeTheContainerDuringDisposal()
    {
        var disposals = 0;
        var owned = new OwnedServices(2);
        owned.Add(new CallbackService(() => disposals++));
        owned.Add(new CallbackService(() =>
        {
            disposals++;
            owned.Dispose();
        }));

        owned.Dispose();

        Assert.Equal(2, disposals);
    }

    [Fact]
    public void ContainerWithoutRegistrationsCanBeUsed()
    {
        var container = new EmptyContainer();

        container.Dispose();
        container.Dispose();
    }

    private sealed class CallbackService(Action callback) : IDisposable
    {
        public void Dispose()
        {
            callback();
        }
    }
}
