using MyPlants.Interfaces.IRepositories;
using MyPlants.Interfaces.IServices;
using MyPlants.Models;

namespace MyPlants.Tests.Fakes;

/// <summary>Plantes du cloud en mémoire. Renvoie les plantes modifiées après « since », comme le vrai dépôt.</summary>
public sealed class FakeCloudPlants : ISupabasePlantRepository
{
    public List<Plant> Items { get; } = [];

    /// <summary>Point de reprise renvoyé avec chaque lecture ; null = le plus récent UpdatedAt vu.</summary>
    public DateTime? Cursor { get; set; }

    /// <summary>Valeur « since » reçue à chaque lecture.</summary>
    public List<DateTime?> SinceCalls { get; } = [];

    public List<Plant> Upserted { get; } = [];

    public Exception? FailOnRead { get; set; }

    public Exception? FailOnUpsert { get; set; }

    /// <summary>Appelé pendant l'envoi d'une plante : simule l'utilisateur qui la modifie à ce moment.</summary>
    public Action<Plant>? OnUpsert { get; set; }

    public Task<IReadOnlyList<Plant>> GetAllAsync() => Task.FromResult<IReadOnlyList<Plant>>(Items.ToList());

    public Task UpsertAsync(Plant plant)
    {
        if (FailOnUpsert is not null)
            throw FailOnUpsert;

        OnUpsert?.Invoke(plant);

        Upserted.Add(plant);
        Items.RemoveAll(existing => existing.Id == plant.Id);
        Items.Add(plant);

        return Task.CompletedTask;
    }

    public Task<CloudChanges<Plant>> GetChangesAsync(DateTime? since)
    {
        SinceCalls.Add(since);

        if (FailOnRead is not null)
            throw FailOnRead;

        var changed = Items.Where(plant => since is null || plant.UpdatedAt.ToUniversalTime() > since.Value).ToList();
        var cursor = Cursor ?? (Items.Count > 0 ? Items.Max(plant => plant.UpdatedAt.ToUniversalTime()) : null);

        return Task.FromResult(new CloudChanges<Plant>(changed, cursor));
    }
}

/// <summary>Arrosages du cloud en mémoire.</summary>
public sealed class FakeCloudWaterings : ISupabaseWateringRepository
{
    public List<Watering> Items { get; } = [];

    public DateTime? Cursor { get; set; }

    public List<DateTime?> SinceCalls { get; } = [];

    public List<Watering> Pushed { get; } = [];

    public Exception? FailOnRead { get; set; }

    public Exception? FailOnUpsert { get; set; }

    public Task<IReadOnlyList<Watering>> GetAllAsync() => Task.FromResult<IReadOnlyList<Watering>>(Items.ToList());

    public Task UpsertAsync(Watering watering) => UpsertManyAsync([watering]);

    public Task UpsertManyAsync(IReadOnlyList<Watering> waterings)
    {
        if (FailOnUpsert is not null)
            throw FailOnUpsert;

        foreach (var watering in waterings)
        {
            Pushed.Add(watering);
            Items.RemoveAll(existing => existing.Id == watering.Id);
            Items.Add(watering);
        }

        return Task.CompletedTask;
    }

    public Task<CloudChanges<Watering>> GetChangesAsync(DateTime? since)
    {
        SinceCalls.Add(since);

        if (FailOnRead is not null)
            throw FailOnRead;

        var changed = Items.Where(watering => since is null || watering.UpdatedAt.ToUniversalTime() > since.Value).ToList();
        var cursor = Cursor ?? (Items.Count > 0 ? Items.Max(watering => watering.UpdatedAt.ToUniversalTime()) : null);

        return Task.FromResult(new CloudChanges<Watering>(changed, cursor));
    }
}

/// <summary>Arrosages locaux en mémoire (IndexedDB simulé).</summary>
public sealed class FakeLocalWateringRepository : ILocalWateringRepository
{
    /// <summary>
    /// « shared » : liste partagée avec FakePlantRepository.Waterings, comme IndexedDB où le dépôt des plantes et
    /// celui des arrosages lisent le même magasin.
    /// </summary>
    public FakeLocalWateringRepository(List<Watering>? shared = null)
    {
        Items = shared ?? [];
    }

    public List<Watering> Items { get; }

    public Task<IReadOnlyList<Watering>> GetAllAsync() => Task.FromResult<IReadOnlyList<Watering>>(Items.ToList());

    public Task MarkAsSyncedAsync(IEnumerable<Guid> ids)
    {
        var wanted = ids.ToHashSet();

        foreach (var watering in Items.Where(watering => wanted.Contains(watering.Id)))
            watering.IsSynced = true;

        return Task.CompletedTask;
    }

    public Task UpsertManyFromCloudAsync(IEnumerable<Watering> waterings)
    {
        foreach (var watering in waterings)
        {
            watering.IsSynced = true;
            Items.RemoveAll(existing => existing.Id == watering.Id);
            Items.Add(watering);
        }

        return Task.CompletedTask;
    }
}

/// <summary>État du réseau réglable à la main.</summary>
public sealed class FakeOnlineStatus : IOnlineOfflineService
{
    public bool IsOnline { get; set; } = true;

    public event Action<bool>? OnStatusChanged;

    public void Raise() => OnStatusChanged?.Invoke(IsOnline);
}

/// <summary>Verrou entre onglets qui compte ses prises et ses libérations.</summary>
public sealed class RecordingCrossTabLock : ICrossTabLock
{
    public int Acquired { get; private set; }

    public int Released { get; private set; }

    public List<string> Names { get; } = [];

    public Task<IAsyncDisposable> AcquireAsync(string name)
    {
        Acquired++;
        Names.Add(name);

        return Task.FromResult<IAsyncDisposable>(new Lease(this));
    }

    private sealed class Lease(RecordingCrossTabLock owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Released++;

            return ValueTask.CompletedTask;
        }
    }
}
