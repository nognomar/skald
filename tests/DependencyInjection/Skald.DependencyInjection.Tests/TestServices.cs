namespace Skald.DependencyInjection.Tests;

/// <summary>
/// Records the lifecycle of the services of one container.
/// </summary>
internal sealed class Journal
{
    private readonly Dictionary<string, Exception> _failures = [];

    public List<string> Entries
    {
        get;
    } = [];

    /// <summary>
    /// Makes the given event throw after it has been recorded.
    /// </summary>
    public Exception FailAt(string entry)
    {
        return _failures[entry] = new InvalidOperationException(entry);
    }

    public void Record(string entry)
    {
        Entries.Add(entry);
        if (_failures.TryGetValue(entry, out var failure))
        {
            throw failure;
        }
    }
}

/// <summary>
/// An externally owned dependency.
/// </summary>
internal sealed class Settings(Journal journal) : IDisposable
{
    public void Dispose()
    {
        journal.Record("-Settings");
    }
}

internal abstract class TrackedService : IDisposable
{
    private readonly Journal _journal;

    protected TrackedService(Journal journal)
    {
        _journal = journal;
        journal.Record("+" + GetType().Name);
    }

    public void Dispose()
    {
        _journal.Record("-" + GetType().Name);
    }
}

internal sealed class Device(Journal journal, Settings settings) : TrackedService(journal)
{
    public Settings Settings
    {
        get;
    } = settings;
}

internal sealed class Renderer(Journal journal, Device device) : TrackedService(journal)
{
    public Device Device
    {
        get;
    } = device;
}

/// <summary>
/// Not disposable according to its contract.
/// </summary>
internal interface ISound;

internal sealed class Sound(Journal journal, Renderer renderer) : TrackedService(journal), ISound
{
    public Renderer Renderer
    {
        get;
    } = renderer;
}

internal sealed class SoundFactory(Journal journal, Renderer renderer) : TrackedService(journal), IServiceFactory<ISound>
{
    private readonly Journal _journal = journal;

    public ISound Create()
    {
        _journal.Record("Create");
        return new Sound(_journal, renderer);
    }
}

internal sealed class Game(Journal journal, ISound sound, Renderer renderer) : TrackedService(journal)
{
    public Renderer Renderer
    {
        get;
    } = renderer;

    public ISound Sound
    {
        get;
    } = sound;
}

/// <summary>
/// Declares consumers before their dependencies.
/// </summary>
[Singleton<Game>]
[Factory<ISound, SoundFactory>]
[Singleton<Renderer>]
[Singleton<Device>]
internal sealed partial class GameContainer : IApplicationContainer
{
    public partial GameContainer(Journal journal, Settings settings);
}

internal interface IAchievements;

internal interface IFriends;

internal interface IProfile;

internal sealed class SteamClient(Journal journal) : TrackedService(journal), IAchievements, IFriends;

internal sealed class SocialPanel(IAchievements achievements, IFriends friends, IProfile profile)
{
    public object[] Dependencies
    {
        get;
    } = [achievements, friends, profile];
}

internal interface IProfileSource : IProfile;

internal sealed class ProfileSource(Journal journal) : TrackedService(journal), IProfileSource;

internal sealed class ProfileSourceFactory(Journal journal) : IServiceFactory<IProfileSource>
{
    public IProfileSource Create()
    {
        return new ProfileSource(journal);
    }
}

[Singleton<SocialPanel>]
[Alias<IAchievements, SteamClient>]
[Alias<IFriends, SteamClient>]
[Alias<IProfile, IProfileSource>]
[Factory<IProfileSource, ProfileSourceFactory>]
[Singleton<SteamClient>]
internal sealed partial class AliasContainer : IApplicationContainer
{
    public partial AliasContainer(Journal journal);
}

/// <summary>
/// Registers one implementation under several contracts.
/// </summary>
[Singleton<SteamClient>]
[Singleton<IAchievements, SteamClient>]
[Singleton<IFriends, SteamClient>]
internal sealed partial class DistinctContainer : IApplicationContainer
{
    public partial DistinctContainer(Journal journal);
}

internal sealed class AsyncOnlySound : ISound, IAsyncDisposable
{
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}

internal sealed class AsyncOnlySoundFactory(Device device) : IServiceFactory<ISound>
{
    public Device Device
    {
        get;
    } = device;

    public ISound Create()
    {
        return new AsyncOnlySound();
    }
}

[Factory<ISound, AsyncOnlySoundFactory>]
[Singleton<Device>]
internal sealed partial class AsyncOnlyContainer : IApplicationContainer
{
    public partial AsyncOnlyContainer(Journal journal, Settings settings);
}

internal sealed partial class EmptyContainer : IApplicationContainer
{
    public partial EmptyContainer();
}

/// <summary>
/// Exposes a class and its conventionally named interface.
/// </summary>
[Singleton<ProfileSource>("ProfileInstance")]
[Alias<IProfileSource, ProfileSource>]
[Alias<IProfile, IProfileSource>("PublicProfile")]
[Factory<ISound, SoundFactory>("Audio")]
[Singleton<Renderer>]
[Singleton<Device>("Gpu")]
internal sealed partial class NamedContainer : IApplicationContainer
{
    public partial NamedContainer(Journal journal, Settings settings);
}
