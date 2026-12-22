namespace Skald.DependencyInjection.Tests;

public sealed class Clock(Journal journal) : TrackedService(journal);

public interface INetwork;

internal sealed class PacketPool(Journal journal) : TrackedService(journal);

internal sealed class Network(Journal journal, Clock clock, PacketPool pool) : TrackedService(journal), INetwork
{
    public Clock Clock
    {
        get;
    } = clock;

    public PacketPool Pool
    {
        get;
    } = pool;
}

/// <summary>
/// Exposes a public contract of an internal class and keeps another service internal.
/// </summary>
[Singleton<INetwork, Network>("Connection")]
[Singleton<PacketPool>]
public sealed partial class NetworkModule : IApplicationContainerModule
{
    public partial NetworkModule(Journal journal, Clock clock);
}

public sealed class Matchmaker(Journal journal, INetwork network) : TrackedService(journal)
{
    public INetwork Network
    {
        get;
    } = network;
}

[Singleton<Matchmaker>]
public sealed partial class MatchmakingModule : IApplicationContainerModule
{
    public partial MatchmakingModule(Journal journal, INetwork network);
}

/// <summary>
/// Declares every import before what it depends on, and one of them twice.
/// </summary>
[Import<MatchmakingModule>]
[Import<NetworkModule>]
[Import<NetworkModule>]
[Singleton<Clock>]
public sealed partial class EngineContainer : IApplicationContainer
{
    public partial EngineContainer(Journal journal);
}

public interface IQuest;

public sealed class Quest(Journal journal, Matchmaker matchmaker, INetwork network) : TrackedService(journal), IQuest
{
    public Matchmaker Matchmaker
    {
        get;
    } = matchmaker;

    public INetwork Network
    {
        get;
    } = network;
}

public interface ITimeSource;

/// <summary>
/// Requires a service of the parent.
/// </summary>
public sealed class TimeSource(Journal journal, Clock clock) : TrackedService(journal), ITimeSource
{
    public Clock Clock
    {
        get;
    } = clock;
}

[Singleton<ITimeSource, TimeSource>]
public sealed partial class TimeModule : IApplicationContainerModule
{
    public partial TimeModule(Journal journal, Clock clock);
}

[Singleton<Quest>("CurrentQuest")]
[Alias<IQuest, Quest>]
[Import<TimeModule>]
public sealed partial class SessionContainer : IApplicationContainer
{
    public partial SessionContainer(Journal journal, EngineContainer engine);
}

public sealed class Level(Journal journal, Clock clock, IQuest quest) : TrackedService(journal)
{
    public Clock Clock
    {
        get;
    } = clock;

    public IQuest Quest
    {
        get;
    } = quest;
}

[Singleton<Level>]
[Alias<object, Clock>("SharedClock")]
public sealed partial class LevelContainer : IApplicationContainer
{
    public partial LevelContainer(Journal journal, SessionContainer session);
}
