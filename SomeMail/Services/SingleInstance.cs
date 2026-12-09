namespace SomeMail.Services;

public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\SomeMail.Instance";
    private const string ActivateEventName = @"Local\SomeMail.Activate";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _registration;

    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
            return false;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        return true;
    }

    public static void SignalExistingInstance()
    {
        if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var handle))
        {
            using (handle)
            {
                WindowActivation.AllowOtherProcessToActivate();
                handle.Set();
            }
        }
    }

    // El callback llega en un hilo del ThreadPool
    public void ListenForActivation(Action onActivate)
    {
        if (_activateEvent is null)
        {
            return;
        }

        _registration = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _activateEvent?.Dispose();
        if (_mutex is not null)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
    }
}
