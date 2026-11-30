using System.Threading;

namespace SettVpn.Ui.Lifecycle;

/// <summary>
/// Same single-instance contract as the old launcher: named mutex plus an activation
/// event so a second launch brings the existing window back.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private EventWaitHandle? _activate;
    private Thread? _listener;
    private volatile bool _stopping;

    public SingleInstance(string mutexName, string activateEventName)
    {
        _mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        IsFirstInstance = createdNew;

        if (createdNew)
        {
            try
            {
                _activate = new EventWaitHandle(false, EventResetMode.AutoReset, activateEventName);
            }
            catch (Exception)
            {
                _activate = null;
            }
        }
        else
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(activateEventName);
                existing.Set();
            }
            catch (Exception)
            {
                // First instance may still be starting; nothing else to do.
            }
        }
    }

    public bool IsFirstInstance { get; }

    public void ListenForActivation(Action onActivate)
    {
        if (_activate is null)
        {
            return;
        }

        _listener = new Thread(() =>
        {
            while (!_stopping)
            {
                try
                {
                    if (_activate.WaitOne(500))
                    {
                        onActivate();
                    }
                }
                catch (Exception)
                {
                    return;
                }
            }
        })
        {
            IsBackground = true,
            Name = "SettVPN activation listener",
        };

        _listener.Start();
    }

    public void Dispose()
    {
        _stopping = true;

        try
        {
            _activate?.Set();
        }
        catch (Exception)
        {
            // Best-effort wake-up.
        }

        _listener?.Join(1000);
        _activate?.Dispose();
        _activate = null;

        try
        {
            if (IsFirstInstance)
            {
                _mutex.ReleaseMutex();
            }
        }
        catch (Exception)
        {
            // Not the owner anymore.
        }

        _mutex.Dispose();
    }
}
