using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

public class BackupServiceTests
{
    private static (BackupService Service, FakePlantRepository Repository, CountingDueCountRefresher Refresher) Create()
    {
        var repository = new FakePlantRepository();
        var refresher = new CountingDueCountRefresher();

        return (new BackupService(repository, refresher), repository, refresher);
    }

    private static BackupFile Backup(IEnumerable<Plant>? plants = null, IEnumerable<Watering>? waterings = null) => new()
    {
        Plants = plants?.ToList() ?? [],
        Waterings = waterings?.ToList() ?? []
    };

    // ------------------------------------------------------------------ validité du fichier

    [Fact]
    public void A_regular_backup_is_valid()
    {
        Assert.True(BackupService.IsValid(Backup([new Plant { Name = "A" }])));
    }

    [Fact]
    public void Null_is_invalid()
    {
        Assert.False(BackupService.IsValid(null));
    }

    [Fact]
    public void A_file_from_another_application_is_invalid()
    {
        var backup = Backup();
        backup.App = "AutreApplication";

        Assert.False(BackupService.IsValid(backup));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(BackupFile.CurrentFormatVersion + 1)]
    public void An_unknown_format_version_is_invalid(int version)
    {
        var backup = Backup();
        backup.FormatVersion = version;

        Assert.False(BackupService.IsValid(backup));
    }

    [Fact]
    public void The_plant_limit_is_inclusive()
    {
        Assert.True(BackupService.IsValid(Backup(Enumerable.Range(0, BackupService.MaxPlants).Select(_ => new Plant()))));
        Assert.False(BackupService.IsValid(Backup(Enumerable.Range(0, BackupService.MaxPlants + 1).Select(_ => new Plant()))));
    }

    [Fact]
    public void The_watering_limit_is_inclusive()
    {
        Assert.True(BackupService.IsValid(Backup(waterings: Enumerable.Range(0, BackupService.MaxWaterings).Select(_ => new Watering()))));
        Assert.False(BackupService.IsValid(Backup(waterings: Enumerable.Range(0, BackupService.MaxWaterings + 1).Select(_ => new Watering()))));
    }

    [Fact]
    public async Task Importing_an_invalid_file_throws_and_changes_nothing()
    {
        var (service, repository, refresher) = Create();
        var backup = Backup([new Plant { Name = "A" }]);
        backup.App = "AutreApplication";

        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportAsync(backup));

        Assert.Empty(repository.Plants);
        Assert.Equal(0, refresher.Requests);
    }

    // ------------------------------------------------------------------ import

    [Fact]
    public async Task Import_adds_plants_and_their_waterings_as_pending_and_refreshes_the_badge()
    {
        var (service, repository, refresher) = Create();
        var plant = new Plant { Name = "  Monstera  " };
        var watering = new Watering { PlantId = plant.Id, IsSynced = true };

        var result = await service.ImportAsync(Backup([plant], [watering]));

        Assert.Equal(new BackupImportResult(1, 0, 1), result);
        Assert.Equal("Monstera", Assert.Single(repository.Plants).Name);
        Assert.False(Assert.Single(repository.Waterings).IsSynced, "l'arrosage importé doit partir au cloud");
        Assert.Equal(1, refresher.Requests);
    }

    [Fact]
    public async Task Import_keeps_the_indoor_outdoor_choice()
    {
        var (service, repository, _) = Create();

        await service.ImportAsync(Backup([
            new Plant { Name = "Tomato", IsOutdoor = true },
            new Plant { Name = "Ficus", IsOutdoor = false },
            new Plant { Name = "Old plant" }]));

        var byName = repository.Plants.ToDictionary(plant => plant.Name!);

        Assert.True(byName["Tomato"].IsOutdoor);
        Assert.False(byName["Ficus"].IsOutdoor);
        Assert.Null(byName["Old plant"].IsOutdoor);
    }

    [Fact]
    public async Task Import_keeps_the_note_of_a_watering()
    {
        var (service, repository, _) = Create();
        var plant = new Plant { Name = "Monstera" };
        var watering = new Watering { PlantId = plant.Id, Note = "Engrais ajouté" };

        await service.ImportAsync(Backup([plant], [watering]));

        Assert.Equal("Engrais ajouté", Assert.Single(repository.Waterings).Note);
    }

    [Fact]
    public async Task An_already_present_plant_is_left_untouched_but_its_missing_waterings_are_added()
    {
        var (service, repository, _) = Create();
        var existing = new Plant { Name = "Version locale" };
        repository.Plants.Add(existing);
        var knownWatering = new Watering { PlantId = existing.Id };
        repository.Waterings.Add(knownWatering);

        var fromFile = new Plant { Id = existing.Id, Name = "Version du fichier" };
        var duplicate = new Watering { Id = knownWatering.Id, PlantId = existing.Id };
        var missing = new Watering { PlantId = existing.Id };

        var result = await service.ImportAsync(Backup([fromFile], [duplicate, missing]));

        Assert.Equal(new BackupImportResult(0, 1, 1), result);
        Assert.Equal("Version locale", Assert.Single(repository.Plants).Name);
        Assert.Equal(2, repository.Waterings.Count);
    }

    [Fact]
    public async Task Importing_the_same_file_twice_adds_nothing_the_second_time()
    {
        var (service, repository, _) = Create();
        var plant = new Plant { Name = "Ficus" };
        var watering = new Watering { PlantId = plant.Id };
        var backup = Backup([plant], [watering]);

        await service.ImportAsync(backup);
        var second = await service.ImportAsync(Backup(
            [new Plant { Id = plant.Id, Name = "Ficus" }],
            [new Watering { Id = watering.Id, PlantId = plant.Id }]));

        Assert.Equal(new BackupImportResult(0, 1, 0), second);
        Assert.Single(repository.Plants);
        Assert.Single(repository.Waterings);
    }

    [Fact]
    public async Task A_plant_id_already_taken_elsewhere_gets_a_new_id_and_keeps_its_waterings()
    {
        var (service, repository, _) = Create();
        var plant = new Plant { Name = "Cactus" };
        var originalId = plant.Id;
        repository.TakenIds.Add(originalId); // pris par un autre profil ou une plante supprimée
        var watering = new Watering { PlantId = originalId };

        var result = await service.ImportAsync(Backup([plant], [watering]));

        Assert.Equal(1, result.PlantsAdded);
        var stored = Assert.Single(repository.Plants);
        Assert.NotEqual(originalId, stored.Id);
        Assert.Equal(stored.Id, Assert.Single(repository.Waterings).PlantId);
    }

    [Fact]
    public async Task A_watering_id_already_taken_gets_a_new_id()
    {
        var (service, repository, _) = Create();
        var plant = new Plant { Name = "Aloès" };
        var watering = new Watering { PlantId = plant.Id };
        var originalId = watering.Id;
        repository.TakenIds.Add(originalId);

        var result = await service.ImportAsync(Backup([plant], [watering]));

        Assert.Equal(1, result.WateringsAdded);
        Assert.NotEqual(originalId, Assert.Single(repository.Waterings).Id);
    }

    [Fact]
    public async Task An_orphan_watering_is_ignored()
    {
        var (service, repository, _) = Create();
        var plant = new Plant { Name = "Orchidée" };
        var orphan = new Watering { PlantId = Guid.NewGuid() };

        var result = await service.ImportAsync(Backup([plant], [orphan]));

        Assert.Equal(0, result.WateringsAdded);
        Assert.Empty(repository.Waterings);
    }

    [Fact]
    public async Task A_plant_without_a_name_is_ignored_with_its_waterings()
    {
        var (service, repository, _) = Create();
        var nameless = new Plant { Name = "   " };
        var watering = new Watering { PlantId = nameless.Id };

        var result = await service.ImportAsync(Backup([nameless], [watering]));

        Assert.Equal(new BackupImportResult(0, 0, 0), result);
        Assert.Empty(repository.Plants);
    }

    // ------------------------------------------------------------------ export

    [Fact]
    public async Task Export_contains_visible_plants_and_their_waterings_but_not_deleted_plants()
    {
        var (service, repository, _) = Create();
        var kept = new Plant { Name = "Gardée" };
        var archived = new Plant { Name = "Archivée", IsArchived = true };
        var deleted = new Plant { Name = "Supprimée", DeletedAt = DateTime.UtcNow };
        repository.Plants.AddRange([kept, archived, deleted]);
        repository.Waterings.Add(new Watering { PlantId = kept.Id });
        repository.Waterings.Add(new Watering { PlantId = deleted.Id });

        var backup = await service.ExportAsync();

        Assert.Equal(new[] { "Gardée", "Archivée" }, backup.Plants.Select(plant => plant.Name).ToArray());
        Assert.Single(backup.Waterings);
        Assert.True(BackupService.IsValid(backup));
    }
}
