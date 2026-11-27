using Microsoft.JSInterop;

using MyPlants.Interfaces.IServices;

namespace MyPlants.Services;

/// <summary>
/// Verrou entre onglets via navigator.locks (wwwroot/js/crossTabLock.js).
/// Si l'API n'existe pas, ou si l'appel JavaScript échoue, la méthode renvoie tout de suite un verrou
/// sans effet : la synchronisation reste protégée dans l'onglet par le verrou interne de <see cref="PlantSyncService"/>.
/// </summary>
public sealed class BrowserLockService : ICrossTabLock
{
    private readonly IJSRuntime _js;

    public BrowserLockService(IJSRuntime js)
    {
        _js = js;
    }

    public async Task<IAsyncDisposable> AcquireAsync(string name)
    {
        try
        {
            var token = await _js.InvokeAsync<int>("myPlantsLocks.acquire", name);

            return token > 0 ? new Lease(_js, token) : NoCrossTabLock.Lease;
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException)
        {
            return NoCrossTabLock.Lease;
        }
    }

    private sealed class Lease : IAsyncDisposable
    {
        private readonly IJSRuntime _js;
        private readonly int _token;
        private int _released;

        public Lease(IJSRuntime js, int token)
        {
            _js = js;
            _token = token;
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) == 1)
                return;

            try
            {
                await _js.InvokeVoidAsync("myPlantsLocks.release", _token);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException)
            {
                // Page en cours de fermeture : le navigateur libère lui-même le verrou.
            }
        }
    }
}

/// <summary>Verrou sans effet, pour les cas sans API de verrou partagé et pour les tests.</summary>
public sealed class NoCrossTabLock : ICrossTabLock
{
    internal static readonly IAsyncDisposable Lease = new EmptyLease();

    public Task<IAsyncDisposable> AcquireAsync(string name) => Task.FromResult(Lease);

    private sealed class EmptyLease : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
