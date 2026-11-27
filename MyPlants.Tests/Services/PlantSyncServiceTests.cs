using Microsoft.JSInterop;

using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

public class PlantSyncServiceTests
{
    private sealed class Context
    {
        public FakePlantRepository LocalPlants { get; } = new();
        public FakeLocalWateringRepository LocalWaterings { get; }
        public FakeCloudPlants CloudPlants { get; } = new();
        public FakeCloudWaterings CloudWaterings { get; } = new();
        public StubUserSession Session { get; } = new() { IsLoggedIn = true, UserId = "user-1", ProfileId = "account:user-1" };
        public StubPreferences Preferences { get; } = new();
        public FakeOnlineStatus Online { get; } = new();
        public RecordingCrossTabLock Lock { get; } = new();
        public SyncCursorStore Cursors { get; }
        public SyncStatusService Status { get; }
        public PlantSyncService Service { get; }

        public Context()
        {
            LocalWaterings = new FakeLocalWateringRepository(LocalPlants.Waterings);
            Cursors = new SyncCursorStore(Preferences, Session);
            Status = new SyncStatusService(Preferences, Session, LocalPlants, LocalWaterings);
            Service = new PlantSyncService(
                LocalPlants, CloudPlants, LocalWaterings, CloudWaterings,
                Session, Online, Cursors, Status, Lock);
        }
    }

    private static readonly DateTime T0 = new(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);

    private static Plant PlantAt(string name, DateTime updatedAt, bool synced) =>
        new() { Name = name, UpdatedAt = updatedAt, IsSynced = synced };

    // ---------------------------------------------------------------- première synchronisation

    [Fact]
    public async Task First_sync_pushes_local_plants_and_pulls_cloud_plants()
    {
        var ctx = new Context();
        var local = PlantAt("Locale", T0, synced: false);
        var remote = PlantAt("Distante", T0, synced: true);
        ctx.LocalPlants.Plants.Add(local);
        ctx.CloudPlants.Items.Add(remote);

        var result = await ctx.Service.SyncAsync();

        Assert.True(result.LocalDataChanged);
        Assert.Contains(ctx.CloudPlants.Items, plant => plant.Id == local.Id);
        Assert.True(local.IsSynced);
        Assert.Contains(ctx.LocalPlants.Plants, plant => plant.Id == remote.Id);
        Assert.Equal(new DateTime?[] { null }, ctx.CloudPlants.SinceCalls);
    }

    [Fact]
    public async Task First_sync_pushes_waterings_of_plants_that_exist_in_the_cloud()
    {
        var ctx = new Context();
        var plant = PlantAt("Monstera", T0, synced: false);
        ctx.LocalPlants.Plants.Add(plant);
        var watering = new Watering { PlantId = plant.Id, UpdatedAt = T0, IsSynced = false };
        ctx.LocalWaterings.Items.Add(watering);

        await ctx.Service.SyncAsync();

        Assert.Single(ctx.CloudWaterings.Pushed);
        Assert.True(watering.IsSynced);
    }

    [Fact]
    public async Task A_watering_whose_plant_is_not_in_the_cloud_stays_local()
    {
        var ctx = new Context();
        var orphan = new Watering { PlantId = Guid.NewGuid(), IsSynced = false };
        ctx.LocalWaterings.Items.Add(orphan);

        await ctx.Service.SyncAsync();

        Assert.Empty(ctx.CloudWaterings.Pushed);
        Assert.False(orphan.IsSynced);
    }

    // ---------------------------------------------------------------- synchronisation incrémentale

    [Fact]
    public async Task Second_sync_reads_only_from_the_saved_cursor_minus_the_five_minute_overlap()
    {
        var ctx = new Context();
        ctx.LocalPlants.Plants.Add(PlantAt("A", T0, synced: true));
        ctx.CloudPlants.Items.Add(PlantAt("A", T0, synced: true));
        ctx.CloudPlants.Cursor = T0.AddHours(1);

        await ctx.Service.SyncAsync();
        await ctx.Service.SyncAsync();

        Assert.Equal(2, ctx.CloudPlants.SinceCalls.Count);
        Assert.Null(ctx.CloudPlants.SinceCalls[0]);
        Assert.Equal(T0.AddHours(1).AddMinutes(-5), ctx.CloudPlants.SinceCalls[1]);
    }

    [Fact]
    public async Task The_cursor_is_never_moved_backwards()
    {
        var ctx = new Context();
        ctx.LocalPlants.Plants.Add(PlantAt("A", T0, synced: true));
        ctx.CloudPlants.Cursor = T0.AddHours(2);
        await ctx.Service.SyncAsync();

        ctx.CloudPlants.Cursor = T0.AddHours(1);
        await ctx.Service.SyncAsync();

        Assert.Equal(T0.AddHours(2), await ctx.Cursors.GetAsync(SyncCursorStore.Plants));
    }

    [Fact]
    public async Task Without_local_data_the_cursor_is_ignored_and_everything_is_read_again()
    {
        var ctx = new Context();
        await ctx.Cursors.SetAsync(SyncCursorStore.Plants, T0);
        ctx.CloudPlants.Items.Add(PlantAt("Distante", T0.AddDays(-30), synced: true));

        await ctx.Service.SyncAsync();

        Assert.Null(ctx.CloudPlants.SinceCalls[0]);
        Assert.Single(ctx.LocalPlants.Plants);
    }

    // ---------------------------------------------------------------- modification pendant la synchronisation

    [Fact]
    public async Task A_plant_edited_during_the_push_stays_pending()
    {
        var ctx = new Context();
        var plant = PlantAt("Avant", T0, synced: false);
        ctx.LocalPlants.Plants.Add(plant);

        // Pendant l'envoi, l'utilisateur modifie la plante dans le stockage local. Le service travaille sur
        // la copie lue avant la synchronisation (comme avec IndexedDB) : la version du stockage change, pas la copie.
        ctx.CloudPlants.OnUpsert = _ => ctx.LocalPlants.Plants[0] = new Plant
        {
            Id = plant.Id,
            Name = "Après",
            UpdatedAt = T0.AddSeconds(30),
            IsSynced = false
        };

        await ctx.Service.SyncAsync();

        var stored = Assert.Single(ctx.LocalPlants.Plants);
        Assert.Equal("Après", stored.Name);
        Assert.False(stored.IsSynced, "la modification faite pendant l'envoi ne doit pas être déclarée envoyée");
    }

    // ---------------------------------------------------------------- pannes

    [Fact]
    public async Task A_network_error_midway_is_reported_as_a_Network_failure_and_the_cursor_is_not_saved()
    {
        var ctx = new Context();
        ctx.LocalPlants.Plants.Add(PlantAt("A", T0, synced: false));
        ctx.CloudPlants.Cursor = T0.AddHours(1);
        ctx.CloudPlants.FailOnUpsert = new JSException("[cloud:network] Failed to fetch");

        var failure = await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        Assert.Equal(SyncFailureKind.Network, failure.Kind);
        Assert.IsType<JSException>(failure.InnerException);
        Assert.Null(await ctx.Cursors.GetAsync(SyncCursorStore.Plants));
        Assert.Equal(SyncFailureKind.Network, ctx.Status.LastFailure);
    }

    [Fact]
    public async Task A_failure_while_syncing_waterings_does_not_advance_the_watering_cursor()
    {
        var ctx = new Context();
        var plant = PlantAt("A", T0, synced: false);
        ctx.LocalPlants.Plants.Add(plant);
        ctx.LocalWaterings.Items.Add(new Watering { PlantId = plant.Id, IsSynced = false });
        ctx.CloudWaterings.Cursor = T0.AddHours(1);
        ctx.CloudWaterings.FailOnUpsert = new HttpRequestException("coupure");

        await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        Assert.Null(await ctx.Cursors.GetAsync(SyncCursorStore.Waterings));
    }

    [Fact]
    public async Task An_unexpected_error_is_a_Server_failure_never_a_network_one()
    {
        var ctx = new Context();
        ctx.CloudPlants.FailOnRead = new InvalidOperationException("bug");

        var failure = await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        Assert.Equal(SyncFailureKind.Server, failure.Kind);
    }

    [Fact]
    public async Task Offline_fails_fast_without_touching_the_cloud_or_taking_the_lock()
    {
        var ctx = new Context();
        ctx.Online.IsOnline = false;

        var failure = await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        Assert.Equal(SyncFailureKind.Offline, failure.Kind);
        Assert.Empty(ctx.CloudPlants.SinceCalls);
        Assert.Equal(0, ctx.Lock.Acquired);
    }

    [Fact]
    public async Task Without_an_account_the_sync_is_refused_with_NotSignedIn()
    {
        var ctx = new Context();
        ctx.Session.IsLoggedIn = false;

        var failure = await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        Assert.Equal(SyncFailureKind.NotSignedIn, failure.Kind);
        Assert.Empty(ctx.CloudPlants.SinceCalls);
    }

    // ---------------------------------------------------------------- verrou entre onglets et état

    [Fact]
    public async Task The_cross_tab_lock_is_taken_and_released_on_success()
    {
        var ctx = new Context();

        await ctx.Service.SyncAsync();

        Assert.Equal(1, ctx.Lock.Acquired);
        Assert.Equal(1, ctx.Lock.Released);
    }

    [Fact]
    public async Task The_cross_tab_lock_is_released_even_when_the_sync_fails()
    {
        var ctx = new Context();
        ctx.CloudPlants.FailOnRead = new JSException("[cloud:rls] refusé");

        await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        Assert.Equal(1, ctx.Lock.Acquired);
        Assert.Equal(1, ctx.Lock.Released);
    }

    [Fact]
    public async Task A_successful_sync_records_the_time_and_clears_the_previous_failure()
    {
        var ctx = new Context();
        ctx.CloudPlants.FailOnRead = new HttpRequestException("coupure");
        await Assert.ThrowsAsync<SyncException>(() => ctx.Service.SyncAsync());

        ctx.CloudPlants.FailOnRead = null;
        await ctx.Service.SyncAsync();

        Assert.Null(ctx.Status.LastFailure);
        Assert.NotNull(ctx.Status.LastSuccessUtc);
    }

    [Fact]
    public async Task Two_syncs_started_together_run_one_after_the_other()
    {
        var ctx = new Context();
        ctx.LocalPlants.Plants.Add(PlantAt("A", T0, synced: false));

        await Task.WhenAll(ctx.Service.SyncAsync(), ctx.Service.SyncAsync());

        // La plante n'est envoyée qu'une fois : la seconde synchronisation la trouve déjà à jour.
        Assert.Single(ctx.CloudPlants.Upserted);
        Assert.Equal(2, ctx.Lock.Acquired);
        Assert.Equal(2, ctx.Lock.Released);
    }

    // ---------------------------------------------------------------- suppression d'arrosages (D3, D4)

    [Fact]
    public async Task A_watering_deleted_locally_is_pushed_as_a_deletion_and_marked_synced()
    {
        var ctx = new Context();
        var plant = PlantAt("A", T0, synced: true);
        ctx.LocalPlants.Plants.Add(plant);
        ctx.CloudPlants.Items.Add(new Plant { Id = plant.Id, Name = "A", UpdatedAt = T0, IsSynced = true });
        var watering = new Watering { PlantId = plant.Id, UpdatedAt = T0, IsSynced = false, DeletedAt = T0.AddHours(1) };
        ctx.LocalWaterings.Items.Add(watering);
        ctx.CloudWaterings.Items.Add(new Watering { Id = watering.Id, PlantId = plant.Id, UpdatedAt = T0 });

        await ctx.Service.SyncAsync();

        var pushed = Assert.Single(ctx.CloudWaterings.Pushed);
        Assert.NotNull(pushed.DeletedAt);
        Assert.True(watering.IsSynced);
    }

    [Fact]
    public async Task A_deletion_received_from_the_cloud_recalculates_the_last_watering_of_the_plant()
    {
        var ctx = new Context();
        var older = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
        var newer = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        var plant = new Plant { Name = "A", UpdatedAt = T0, IsSynced = true, LastWatered = newer };
        ctx.LocalPlants.Plants.Add(plant);
        ctx.CloudPlants.Items.Add(new Plant { Id = plant.Id, Name = "A", UpdatedAt = T0, IsSynced = true, LastWatered = newer });
        var keep = new Watering { PlantId = plant.Id, Date = older, UpdatedAt = T0, IsSynced = true };
        var removed = new Watering { PlantId = plant.Id, Date = newer, UpdatedAt = T0, IsSynced = true };
        ctx.LocalWaterings.Items.AddRange([keep, removed]);
        // Un autre appareil a supprimé l'arrosage le plus récent.
        ctx.CloudWaterings.Items.Add(new Watering
        {
            Id = removed.Id, PlantId = plant.Id, Date = newer, UpdatedAt = T0.AddHours(1), DeletedAt = T0.AddHours(1)
        });

        var result = await ctx.Service.SyncAsync();

        Assert.True(result.LocalDataChanged);
        var stored = Assert.Single(ctx.LocalPlants.Plants);
        Assert.Equal(older, stored.LastWatered);
        Assert.False(stored.IsSynced, "la date corrigée doit repartir vers le cloud");
        Assert.NotNull(ctx.LocalWaterings.Items.Single(entry => entry.Id == removed.Id).DeletedAt);
    }

    [Fact]
    public async Task A_deletion_that_does_not_change_the_last_watering_leaves_the_plant_untouched()
    {
        var ctx = new Context();
        var older = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
        var newer = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        var plant = new Plant { Name = "A", UpdatedAt = T0, IsSynced = true, LastWatered = newer };
        ctx.LocalPlants.Plants.Add(plant);
        ctx.CloudPlants.Items.Add(new Plant { Id = plant.Id, Name = "A", UpdatedAt = T0, IsSynced = true, LastWatered = newer });
        var keep = new Watering { PlantId = plant.Id, Date = newer, UpdatedAt = T0, IsSynced = true };
        var removed = new Watering { PlantId = plant.Id, Date = older, UpdatedAt = T0, IsSynced = true };
        ctx.LocalWaterings.Items.AddRange([keep, removed]);
        ctx.CloudWaterings.Items.Add(new Watering
        {
            Id = removed.Id, PlantId = plant.Id, Date = older, UpdatedAt = T0.AddHours(1), DeletedAt = T0.AddHours(1)
        });

        await ctx.Service.SyncAsync();

        Assert.Equal(newer, plant.LastWatered);
        Assert.True(plant.IsSynced, "aucune modification inutile : pas d'aller-retour entre appareils");
    }

    [Fact]
    public async Task A_deletion_received_for_the_last_remaining_watering_clears_the_last_watering()
    {
        var ctx = new Context();
        var date = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        var plant = new Plant { Name = "A", UpdatedAt = T0, IsSynced = true, LastWatered = date };
        ctx.LocalPlants.Plants.Add(plant);
        ctx.CloudPlants.Items.Add(new Plant { Id = plant.Id, Name = "A", UpdatedAt = T0, IsSynced = true, LastWatered = date });
        var only = new Watering { PlantId = plant.Id, Date = date, UpdatedAt = T0, IsSynced = true };
        ctx.LocalWaterings.Items.Add(only);
        ctx.CloudWaterings.Items.Add(new Watering
        {
            Id = only.Id, PlantId = plant.Id, Date = date, UpdatedAt = T0.AddHours(1), DeletedAt = T0.AddHours(1)
        });

        await ctx.Service.SyncAsync();

        Assert.Null(plant.LastWatered);
    }
}
