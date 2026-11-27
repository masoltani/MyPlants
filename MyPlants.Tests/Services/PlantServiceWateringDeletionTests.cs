using MyPlants.Businesses;
using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

// D3 et D4 : supprimer un arrosage, et recalculer le dernier arrosage d'après l'historique restant.
public class PlantServiceWateringDeletionTests
{
    private static readonly DateTime Older = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Local);
    private static readonly DateTime Newer = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Local);

    private static (PlantService Service, FakePlantRepository Repository, CountingDueCountRefresher Refresher) Create()
    {
        var repository = new FakePlantRepository();
        var refresher = new CountingDueCountRefresher();
        var session = new StubUserSession { IsLoggedIn = false, ProfileId = "guest" };

        return (new PlantService(repository, new PlantBusiness(), session, refresher), repository, refresher);
    }

    private static (Plant Plant, Watering Older, Watering Newer) PlantWithTwoWaterings(FakePlantRepository repository)
    {
        var plant = new Plant { Name = "Monstera", LastWatered = Newer, WateringInterval = 7, IsSynced = true };
        repository.Plants.Add(plant);
        var older = new Watering { PlantId = plant.Id, Date = Older };
        var newer = new Watering { PlantId = plant.Id, Date = Newer };
        repository.Waterings.AddRange([older, newer]);

        return (plant, older, newer);
    }

    [Fact]
    public async Task Deleting_the_latest_watering_moves_the_last_watering_back_to_the_previous_one()
    {
        var (service, repository, refresher) = Create();
        var (plant, older, newer) = PlantWithTwoWaterings(repository);

        Assert.True(await service.DeleteWateringAsync(plant.Id, newer.Id));

        Assert.Equal(Older, plant.LastWatered);
        Assert.NotNull(newer.DeletedAt);
        Assert.Null(older.DeletedAt);
        Assert.False(plant.IsSynced, "la date corrigée doit repartir vers le cloud");
        Assert.Equal(1, refresher.Requests);
    }

    [Fact]
    public async Task Deleting_an_older_watering_does_not_touch_the_plant()
    {
        var (service, repository, _) = Create();
        var (plant, older, _) = PlantWithTwoWaterings(repository);
        plant.IsSynced = true;

        await service.DeleteWateringAsync(plant.Id, older.Id);

        Assert.Equal(Newer, plant.LastWatered);
        Assert.True(plant.IsSynced);
    }

    [Fact]
    public async Task Deleting_the_only_watering_clears_the_last_watering()
    {
        var (service, repository, _) = Create();
        var plant = new Plant { Name = "Ficus", LastWatered = Newer };
        repository.Plants.Add(plant);
        var only = new Watering { PlantId = plant.Id, Date = Newer };
        repository.Waterings.Add(only);

        await service.DeleteWateringAsync(plant.Id, only.Id);

        Assert.Null(plant.LastWatered);
    }

    [Fact]
    public async Task A_deleted_watering_disappears_from_the_history()
    {
        var (service, repository, _) = Create();
        var (plant, _, newer) = PlantWithTwoWaterings(repository);

        await service.DeleteWateringAsync(plant.Id, newer.Id);

        var history = await service.GetWateringHistoryAsync(plant.Id);
        Assert.Equal(Older, Assert.Single(history).Date);
    }

    [Fact]
    public async Task Deleting_for_an_unknown_plant_changes_nothing()
    {
        var (service, repository, refresher) = Create();
        var watering = new Watering { PlantId = Guid.NewGuid(), Date = Newer };
        repository.Waterings.Add(watering);

        Assert.False(await service.DeleteWateringAsync(Guid.NewGuid(), watering.Id));

        Assert.Null(watering.DeletedAt);
        Assert.Equal(0, refresher.Requests);
    }

    [Fact]
    public async Task Watering_again_after_a_deletion_gives_a_fresh_last_watering()
    {
        var (service, repository, _) = Create();
        var (plant, _, newer) = PlantWithTwoWaterings(repository);
        await service.DeleteWateringAsync(plant.Id, newer.Id);

        await service.WaterPlantAsync(plant.Id, Newer.AddDays(3));

        Assert.Equal(Newer.AddDays(3), plant.LastWatered);
    }
}
