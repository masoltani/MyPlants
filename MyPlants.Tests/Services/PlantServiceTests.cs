using MyPlants.Businesses;
using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

public class PlantServiceTests
{
    private static (PlantService Service, FakePlantRepository Repository, CountingDueCountRefresher Refresher) Create(
        bool loggedIn = false)
    {
        var repository = new FakePlantRepository();
        var refresher = new CountingDueCountRefresher();
        var session = new StubUserSession
        {
            IsLoggedIn = loggedIn,
            UserId = loggedIn ? "user-1" : null,
            ProfileId = loggedIn ? "account:user-1" : "guest"
        };

        var service = new PlantService(repository, new PlantBusiness(), session, refresher);

        return (service, repository, refresher);
    }

    // A1 : la liste vient toujours de l'appareil, connecté ou non ; les modifications locales
    // non encore synchronisées doivent donc y apparaître.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetPlantsAsync_returns_local_plants_including_unsynced_changes(bool loggedIn)
    {
        var (service, repository, _) = Create(loggedIn);
        repository.Plants.Add(new Plant { Name = "Monstera", IsSynced = false });
        repository.Plants.Add(new Plant { Name = "Ficus", IsSynced = true });

        var plants = await service.GetPlantsAsync();

        Assert.Equal(2, plants.Count);
        Assert.Contains(plants, plant => plant.Name == "Monstera");
        Assert.Contains(plants, plant => plant.Name == "Ficus");
    }

    // D1 : la plante disparaît des listes et de la fiche, mais reste « à envoyer » pour que la
    // suppression parte au cloud ; le badge est recalculé.
    [Fact]
    public async Task DeletePlantAsync_hides_the_plant_and_queues_the_deletion_for_sync()
    {
        var (service, repository, refresher) = Create(loggedIn: true);
        var plant = new Plant { Name = "Monstera", IsSynced = true };
        repository.Plants.Add(plant);

        await service.DeletePlantAsync(plant.Id);

        Assert.Empty(await service.GetPlantsAsync());
        Assert.Null(await service.GetPlantAsync(plant.Id));
        Assert.NotNull(plant.DeletedAt);
        Assert.False(plant.IsSynced);
        Assert.Equal(1, refresher.Requests);
    }

    [Fact]
    public async Task DeletePlantAsync_keeps_the_other_plants()
    {
        var (service, repository, _) = Create();
        var deleted = new Plant { Name = "Ficus" };
        var kept = new Plant { Name = "Aloe" };
        repository.Plants.Add(deleted);
        repository.Plants.Add(kept);

        await service.DeletePlantAsync(deleted.Id);

        var remaining = Assert.Single(await service.GetPlantsAsync());
        Assert.Equal("Aloe", remaining.Name);
    }

    // A1 : même si la source renvoyait une plante supprimée, elle n'est jamais affichée.
    [Fact]
    public async Task GetPlantsAsync_never_returns_deleted_plants()
    {
        var (service, repository, _) = Create(loggedIn: true);
        repository.ReturnDeletedPlants = true;
        repository.Plants.Add(new Plant { Name = "Visible" });
        repository.Plants.Add(new Plant { Name = "Supprimée", DeletedAt = DateTime.UtcNow });

        var plants = await service.GetPlantsAsync();

        var plant = Assert.Single(plants);
        Assert.Equal("Visible", plant.Name);
    }

    // A5 : arroser « maintenant » passe par le même chemin que l'arrosage daté.
    [Fact]
    public async Task WaterPlantAsync_without_date_records_a_watering_and_updates_last_watered()
    {
        var (service, repository, refresher) = Create();
        var plant = new Plant { Name = "Monstera" };
        repository.Plants.Add(plant);
        var before = DateTime.Now;

        Assert.True(await service.WaterPlantAsync(plant.Id));

        var watering = Assert.Single(repository.Waterings);
        Assert.Equal(plant.Id, watering.PlantId);
        Assert.True(watering.Date >= before);
        Assert.Equal(watering.Date, plant.LastWatered);
        Assert.Equal(1, refresher.Requests);
    }

    // A5 : un arrosage saisi avec une date plus ancienne est gardé dans l'historique,
    // mais ne fait pas reculer LastWatered.
    [Fact]
    public async Task WaterPlantAsync_with_an_older_date_does_not_change_last_watered()
    {
        var (service, repository, _) = Create();
        var recent = new DateTime(2026, 11, 20, 8, 0, 0);
        var plant = new Plant { Name = "Ficus", LastWatered = recent };
        repository.Plants.Add(plant);

        Assert.True(await service.WaterPlantAsync(plant.Id, recent.AddDays(-10)));

        Assert.Single(repository.Waterings);
        Assert.Equal(recent, plant.LastWatered);
    }

    // A5 : une plante archivée n'est pas arrosée.
    [Fact]
    public async Task WaterPlantAsync_returns_false_for_an_archived_plant()
    {
        var (service, repository, refresher) = Create();
        var plant = new Plant { Name = "Cactus", IsArchived = true };
        repository.Plants.Add(plant);

        Assert.False(await service.WaterPlantAsync(plant.Id));

        Assert.Empty(repository.Waterings);
        Assert.Equal(0, refresher.Requests);
    }
}
