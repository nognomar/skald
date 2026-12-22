namespace Skald.DependencyInjection.Tests;

/// <summary>
/// Tests modules and parent containers that the build of this project generated.
/// </summary>
public sealed class CompositionTests
{
    private static readonly string[] EngineConstruction = ["+Clock", "+PacketPool", "+Network", "+Matchmaker"];
    private static readonly string[] EngineDisposal = ["-Matchmaker", "-Network", "-PacketPool", "-Clock"];
    private static readonly string[] SessionConstruction = ["+Quest", "+TimeSource"];
    private static readonly string[] SessionDisposal = ["-TimeSource", "-Quest"];

    private readonly Journal _journal = new();

    [Fact]
    public void ModulesAreConstructedOnceInDependencyOrder()
    {
        using var engine = new EngineContainer(_journal);

        Assert.Equal(EngineConstruction, _journal.Entries);
        Assert.Same(engine.Connection, engine.Matchmaker.Network);
        Assert.Same(engine.Clock, Assert.IsType<Network>(engine.Connection).Clock);
    }

    [Fact]
    public void ModulesAreDisposedOnceInReverseOrder()
    {
        var engine = new EngineContainer(_journal);
        _journal.Entries.Clear();

        engine.Dispose();
        engine.Dispose();

        Assert.Equal(EngineDisposal, _journal.Entries);
    }

    [Theory]
    [InlineData("+Clock", new string[0])]
    [InlineData("+PacketPool", new[] { "-Clock" })]
    [InlineData("+Network", new[] { "-PacketPool", "-Clock" })]
    [InlineData("+Matchmaker", new[] { "-Network", "-PacketPool", "-Clock" })]
    public void FailedModuleConstructionDisposesWhatWasConstructed(string failingEntry, string[] expectedDisposal)
    {
        var failure = _journal.FailAt(failingEntry);

        var exception = Assert.Throws<InvalidOperationException>(CreateContainer);

        Assert.Same(failure, exception);
        Assert.Equal([.. EngineConstruction.TakeWhile(entry => entry != failingEntry), failingEntry, .. expectedDisposal], _journal.Entries);

        void CreateContainer()
        {
            _ = new EngineContainer(_journal);
        }
    }

    [Fact]
    public void CleanupFailuresInsideAndOutsideAModuleArePreserved()
    {
        var construction = _journal.FailAt("+Network");
        var insideModule = _journal.FailAt("-PacketPool");
        var outsideModule = _journal.FailAt("-Clock");

        var exception = Assert.Throws<AggregateException>(CreateContainer);

        Assert.Equal([construction, insideModule, outsideModule], exception.Flatten().InnerExceptions.OrderBy(failure => Array.IndexOf([construction, insideModule, outsideModule], failure)));
        Assert.Equal(["+Clock", "+PacketPool", "+Network", "-PacketPool", "-Clock"], _journal.Entries);

        void CreateContainer()
        {
            _ = new EngineContainer(_journal);
        }
    }

    [Fact]
    public void FailedModuleDisposalDoesNotPreventOtherDisposals()
    {
        var engine = new EngineContainer(_journal);
        _journal.Entries.Clear();
        var first = _journal.FailAt("-Matchmaker");
        var second = _journal.FailAt("-Network");

        var exception = Assert.Throws<AggregateException>(engine.Dispose);

        Assert.Equal([first, second], exception.Flatten().InnerExceptions);
        Assert.Equal(EngineDisposal, _journal.Entries);
    }

    [Fact]
    public void ChildrenShareTheServicesOfTheirParent()
    {
        using var engine = new EngineContainer(_journal);
        using var first = new SessionContainer(_journal, engine);
        using var second = new SessionContainer(_journal, engine);

        Assert.Same(engine.Clock, first.Clock);
        Assert.Same(engine.Clock, second.Clock);
        Assert.Same(engine.Connection, first.Connection);
        Assert.Same(engine.Matchmaker, first.CurrentQuest.Matchmaker);
        Assert.Same(engine.Connection, first.CurrentQuest.Network);
        Assert.Same(engine.Clock, Assert.IsType<TimeSource>(first.TimeSource).Clock);
        Assert.NotSame(first.CurrentQuest, second.CurrentQuest);
        Assert.NotSame(first.TimeSource, second.TimeSource);
        Assert.Equal([.. EngineConstruction, .. SessionConstruction, .. SessionConstruction], _journal.Entries);
    }

    [Fact]
    public void RecreatingAChildLeavesTheParentIntact()
    {
        var engine = new EngineContainer(_journal);
        var session = new SessionContainer(_journal, engine);
        var clock = engine.Clock;
        _journal.Entries.Clear();

        session.Dispose();
        Assert.Equal(SessionDisposal, _journal.Entries);

        session = new SessionContainer(_journal, engine);
        Assert.Same(clock, session.Clock);
        session.Dispose();
        Assert.Equal([.. SessionDisposal, .. SessionConstruction, .. SessionDisposal], _journal.Entries);

        _journal.Entries.Clear();
        engine.Dispose();
        Assert.Equal(EngineDisposal, _journal.Entries);
    }

    [Fact]
    public void FailedChildConstructionLeavesTheParentIntact()
    {
        using var engine = new EngineContainer(_journal);
        _journal.Entries.Clear();
        var failure = _journal.FailAt("+TimeSource");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(CreateChild));

        Assert.Equal(["+Quest", "+TimeSource", "-Quest"], _journal.Entries);

        void CreateChild()
        {
            _ = new SessionContainer(_journal, engine);
        }
    }

    [Fact]
    public void GrandchildrenReceiveInheritedServices()
    {
        using var engine = new EngineContainer(_journal);
        using var session = new SessionContainer(_journal, engine);
        var level = new LevelContainer(_journal, session);
        _journal.Entries.Clear();

        Assert.Same(engine.Clock, level.Level.Clock);
        Assert.Same(engine.Clock, level.SharedClock);
        Assert.Same(engine.Connection, level.Connection);
        Assert.Same(session.CurrentQuest, level.Level.Quest);
        Assert.Same(session.CurrentQuest, level.Quest);
        Assert.Same(session.TimeSource, level.TimeSource);

        level.Dispose();
        Assert.Equal(["-Level"], _journal.Entries);
    }
}
