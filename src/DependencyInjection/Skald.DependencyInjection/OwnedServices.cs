using System.ComponentModel;

namespace Skald.DependencyInjection;

/// <summary>
/// Supports generated containers and is not meant to be used directly. Records owned objects in construction order
/// and disposes them in reverse.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class OwnedServices
{
    private readonly IDisposable[] _disposables;
    private int _count;

    /// <param name="capacity">The number of objects the container owns. Reserved up front so that recording an
    /// object that has just been constructed cannot fail for lack of space.</param>
    public OwnedServices(int capacity)
    {
        _disposables = new IDisposable[capacity];
    }

    /// <summary>
    /// Takes ownership of an object. Its actual type decides whether it needs disposal.
    /// </summary>
    /// <exception cref="InvalidOperationException">The object can only be disposed asynchronously.</exception>
    public void Add(object instance)
    {
        if (instance is IDisposable disposable)
        {
            _disposables[_count++] = disposable;
        }
        else if (instance is IAsyncDisposable)
        {
            throw new InvalidOperationException($"'{instance.GetType()}' implements IAsyncDisposable but not IDisposable. Containers dispose their services synchronously and cannot release it.");
        }
    }

    /// <summary>
    /// Disposes every recorded object, continuing after failures. Later calls have no effect.
    /// </summary>
    /// <exception cref="AggregateException">At least one object failed to dispose.</exception>
    public void Dispose()
    {
        var failures = DisposeAll(null);
        if (failures is not null)
        {
            throw new AggregateException("One or more services failed to dispose.", failures);
        }
    }

    /// <summary>
    /// Disposes every recorded object after construction failed. Returns normally if that succeeds, so that the
    /// caller can rethrow the original exception.
    /// </summary>
    /// <exception cref="AggregateException">At least one object failed to dispose. The first inner exception is
    /// <paramref name="constructionFailure"/>.</exception>
    public void DisposeAfterFailure(Exception constructionFailure)
    {
        var failures = DisposeAll(constructionFailure);
        if (failures is not null)
        {
            throw new AggregateException("Container construction failed, and one or more services failed to dispose.", failures);
        }
    }

    private List<Exception>? DisposeAll(Exception? precedingFailure)
    {
        List<Exception>? failures = null;
        while (_count > 0)
        {
            // Removed before the call, so that neither a failure nor a nested call can dispose it again.
            var disposable = _disposables[--_count];
            try
            {
                disposable.Dispose();
            }
            catch (Exception exception)
            {
                failures ??= precedingFailure is null ? [] : [precedingFailure];
                failures.Add(exception);
            }
        }

        return failures;
    }
}
