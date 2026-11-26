using MyPlants.Interfaces.IServices;
using MyPlants.Models;

namespace MyPlants.Tests.Fakes;

/// <summary>Session minimale pour les tests : l'état de connexion se règle directement.</summary>
public sealed class StubUserSession : IUserSessionService
{
    public bool IsLoggedIn { get; set; }

    public string? UserId { get; set; }

    public string? Email { get; set; }

    public string? ProfileId { get; set; } = "guest";

    public string? LastError { get; set; }

    public AuthLinkStatus AuthLink { get; set; } = AuthLinkStatus.None;

    public event Action? OnSessionChanged;

    /// <summary>Simule une connexion, une déconnexion ou un changement de profil.</summary>
    public void RaiseSessionChanged() => OnSessionChanged?.Invoke();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task<bool> LoginAsync(string username, string password) => Task.FromResult(false);

    public Task LogoutAsync() => Task.CompletedTask;

    public Task<bool> RequestPasswordResetAsync(string email) => Task.FromResult(false);

    public Task<bool> UpdatePasswordAsync(string newPassword) => Task.FromResult(false);

    public Task<SignUpResult> SignUpAsync(string email, string password) => Task.FromResult(SignUpResult.Failed);
}

/// <summary>Préférences en mémoire.</summary>
public sealed class StubPreferences : IPreferencesService
{
    private readonly Dictionary<string, string> _values = [];

    public Task<string?> GetAsync(string key) =>
        Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);

    public Task SetAsync(string key, string value)
    {
        _values[key] = value;

        return Task.CompletedTask;
    }
}

/// <summary>Synchronisation factice : ne fait rien et indique qu'aucune donnée locale n'a changé.</summary>
public sealed class StubPlantSync : IPlantSyncService
{
    public Task<SyncResult> SyncAsync() => Task.FromResult(new SyncResult(false));
}

/// <summary>Compte les demandes de mise à jour du badge.</summary>
public sealed class CountingDueCountRefresher : IDueCountRefresher
{
    public int Requests { get; private set; }

    public void RequestRefresh() => Requests++;
}
