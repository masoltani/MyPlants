using System.Globalization;

using MyPlants.Interfaces.IRepositories;
using MyPlants.Interfaces.IServices;
using MyPlants.Models;

namespace MyPlants.Services;

/// <summary>
/// État de la synchronisation, pour l'afficher : heure de la dernière synchronisation réussie (mémorisée
/// par profil sur l'appareil), dernier échec et nombre de modifications encore à envoyer.
/// Mis à jour par <see cref="PlantSyncService"/> ; ne lève jamais d'exception.
/// </summary>
public sealed class SyncStatusService
{
    private const string LAST_SUCCESS_KEY = "sync-last-success";

    private readonly IPreferencesService _preferences;
    private readonly IUserSessionService _session;
    private readonly IPlantRepository _plants;
    private readonly ILocalWateringRepository _waterings;

    public SyncStatusService(
        IPreferencesService preferences,
        IUserSessionService session,
        IPlantRepository plants,
        ILocalWateringRepository waterings)
    {
        _preferences = preferences;
        _session = session;
        _plants = plants;
        _waterings = waterings;
    }

    /// <summary>Instant (UTC) de la dernière synchronisation réussie de ce profil ; null si jamais.</summary>
    public DateTime? LastSuccessUtc { get; private set; }

    /// <summary>Cause de l'échec de la dernière tentative ; null si elle a réussi ou si rien n'a été tenté.</summary>
    public SyncFailureKind? LastFailure { get; private set; }

    /// <summary>Plantes (suppressions comprises) et arrosages pas encore envoyés au cloud.</summary>
    public int PendingChanges { get; private set; }

    /// <summary>Levé à chaque changement de l'état.</summary>
    public event Action? Changed;

    /// <summary>Relit l'heure mémorisée et recompte les modifications en attente (profil courant).</summary>
    public async Task RefreshAsync()
    {
        LastSuccessUtc = await ReadLastSuccessAsync();
        PendingChanges = await CountPendingAsync(PendingChanges);

        Changed?.Invoke();
    }

    public async Task RecordSuccessAsync()
    {
        var now = DateTime.UtcNow;

        LastSuccessUtc = now;
        LastFailure = null;

        try
        {
            await _preferences.SetAsync(Key(), now.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (Exception)
        {
            // Stockage indisponible : l'heure reste affichée pendant cette session.
        }

        PendingChanges = await CountPendingAsync(PendingChanges);

        Changed?.Invoke();
    }

    public void RecordFailure(SyncFailureKind kind)
    {
        LastFailure = kind;

        Changed?.Invoke();
    }

    private string Key() => $"{LAST_SUCCESS_KEY}:{_session.ProfileId ?? "guest"}";

    private async Task<DateTime?> ReadLastSuccessAsync()
    {
        try
        {
            var saved = await _preferences.GetAsync(Key());

            return DateTime.TryParse(saved, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
                ? value.ToUniversalTime()
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<int> CountPendingAsync(int fallback)
    {
        try
        {
            var plants = await _plants.GetUnsyncedAsync();
            var waterings = await _waterings.GetAllAsync();

            return plants.Count + waterings.Count(watering => !watering.IsSynced);
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
