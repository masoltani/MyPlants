using MyPlants.Interfaces.IRepositories;
using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

public class SyncStatusServiceTests
{
    private sealed class FakeLocalWaterings : ILocalWateringRepository
    {
        public List<Watering> Items { get; } = [];

        public bool Throw { get; set; }

        public Task<IReadOnlyList<Watering>> GetAllAsync() =>
            Throw ? throw new InvalidOperationException("IndexedDB indisponible") : Task.FromResult<IReadOnlyList<Watering>>(Items);

        public Task MarkAsSyncedAsync(IEnumerable<Guid> ids) => Task.CompletedTask;

        public Task UpsertManyFromCloudAsync(IEnumerable<Watering> waterings) => Task.CompletedTask;
    }

    private static (SyncStatusService Status, FakePlantRepository Plants, FakeLocalWaterings Waterings, StubPreferences Preferences, StubUserSession Session) Create()
    {
        var plants = new FakePlantRepository();
        var waterings = new FakeLocalWaterings();
        var preferences = new StubPreferences();
        var session = new StubUserSession { IsLoggedIn = true, UserId = "user-1", ProfileId = "account:user-1" };

        return (new SyncStatusService(preferences, session, plants, waterings), plants, waterings, preferences, session);
    }

    [Fact]
    public async Task RefreshAsync_counts_unsynced_plants_and_waterings()
    {
        var (status, plants, waterings, _, _) = Create();
        plants.Plants.Add(new Plant { Name = "A", IsSynced = false });
        plants.Plants.Add(new Plant { Name = "B", IsSynced = true });
        waterings.Items.Add(new Watering { IsSynced = false });
        waterings.Items.Add(new Watering { IsSynced = true });

        await status.RefreshAsync();

        Assert.Equal(2, status.PendingChanges);
        Assert.Null(status.LastSuccessUtc);
    }

    [Fact]
    public async Task RecordSuccessAsync_remembers_the_time_and_clears_the_failure()
    {
        var (status, _, _, preferences, session) = Create();
        status.RecordFailure(SyncFailureKind.Network);

        await status.RecordSuccessAsync();

        Assert.Null(status.LastFailure);
        Assert.NotNull(status.LastSuccessUtc);

        // Un nouvel objet (rechargement de la page) retrouve l'heure mémorisée pour ce profil.
        var reloaded = new SyncStatusService(preferences, session, new FakePlantRepository(), new FakeLocalWaterings());
        await reloaded.RefreshAsync();

        Assert.NotNull(reloaded.LastSuccessUtc);
        Assert.True((reloaded.LastSuccessUtc!.Value - status.LastSuccessUtc!.Value).Duration() < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task The_last_success_is_kept_per_profile()
    {
        var (status, plants, waterings, preferences, session) = Create();
        await status.RecordSuccessAsync();

        session.ProfileId = "account:user-2";
        var other = new SyncStatusService(preferences, session, plants, waterings);
        await other.RefreshAsync();

        Assert.Null(other.LastSuccessUtc);
    }

    [Fact]
    public void RecordFailure_keeps_the_kind_and_raises_Changed()
    {
        var (status, _, _, _, _) = Create();
        var raised = 0;
        status.Changed += () => raised++;

        status.RecordFailure(SyncFailureKind.Offline);

        Assert.Equal(SyncFailureKind.Offline, status.LastFailure);
        Assert.Equal(1, raised);
    }

    // Un stockage local en panne ne doit jamais transformer une synchronisation réussie en échec.
    [Fact]
    public async Task A_counting_error_does_not_throw()
    {
        var (status, _, waterings, _, _) = Create();
        waterings.Throw = true;

        await status.RecordSuccessAsync();
        await status.RefreshAsync();

        Assert.NotNull(status.LastSuccessUtc);
        Assert.Equal(0, status.PendingChanges);
    }
}
