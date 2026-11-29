using MyPlants.Businesses;
using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

// E5 : arroser (et annuler) plusieurs plantes d'un coup, avec un seul rafraîchissement du badge.
public class PlantServiceBatchWateringTests
{
    private static readonly DateTime Before = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Local);
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Local);

    private static (PlantService Service, FakePlantRepository Repository, CountingDueCountRefresher Refresher) Create()
    {
        var repository = new FakePlantRepository();
        var refresher = new CountingDueCountRefresher();
        var session = new StubUserSession { IsLoggedIn = false, ProfileId = "guest" };

        return (new PlantService(repository, new PlantBusiness(), session, refresher), repository, refresher);
    }

    private static Plant AddPlant(FakePlantRepository repository, string name, bool archived = false)
    {
        var plant = new Plant { Name = name, LastWatered = Before, WateringInterval = 7, IsArchived = archived };
        repository.Plants.Add(plant);

        return plant;
    }

    [Fact]
    public async Task Every_selected_plant_gets_a_watering_and_the_badge_is_refreshed_once()
    {
        var (service, repository, refresher) = Create();
        var a = AddPlant(repository, "A");
        var b = AddPlant(repository, "B");
        var c = AddPlant(repository, "C");

        var receipts = await service.RecordWateringsAsync([a.Id, b.Id, c.Id], Now);

        Assert.Equal(3, receipts.Count);
        Assert.Equal(3, repository.Waterings.Count);
        Assert.All(repository.Plants, plant => Assert.Equal(Now, plant.LastWatered));
        Assert.Equal(1, refresher.Requests);
    }

    [Fact]
    public async Task Archived_and_unknown_plants_are_skipped()
    {
        var (service, repository, _) = Create();
        var active = AddPlant(repository, "A");
        var archived = AddPlant(repository, "B", archived: true);

        var receipts = await service.RecordWateringsAsync([active.Id, archived.Id, Guid.NewGuid()], Now);

        Assert.Equal(active.Id, Assert.Single(receipts).PlantId);
        Assert.Equal(Before, archived.LastWatered);
        Assert.Single(repository.Waterings);
    }

    [Fact]
    public async Task A_plant_listed_twice_is_watered_once()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, "A");

        var receipts = await service.RecordWateringsAsync([plant.Id, plant.Id], Now);

        Assert.Single(receipts);
        Assert.Single(repository.Waterings);
    }

    [Fact]
    public async Task Nothing_to_water_does_not_refresh_the_badge()
    {
        var (service, _, refresher) = Create();

        var receipts = await service.RecordWateringsAsync([Guid.NewGuid()], Now);

        Assert.Empty(receipts);
        Assert.Equal(0, refresher.Requests);
    }

    [Fact]
    public async Task Undo_of_the_whole_selection_restores_every_plant_with_one_refresh()
    {
        var (service, repository, refresher) = Create();
        var a = AddPlant(repository, "A");
        var b = AddPlant(repository, "B");
        var receipts = await service.RecordWateringsAsync([a.Id, b.Id], Now);
        var requestsBefore = refresher.Requests;

        var undone = await service.UndoWateringsAsync(receipts);

        Assert.Equal(2, undone);
        Assert.All(repository.Plants, plant => Assert.Equal(Before, plant.LastWatered));
        Assert.All(repository.Waterings, watering => Assert.NotNull(watering.DeletedAt));
        Assert.Equal(requestsBefore + 1, refresher.Requests);
    }

    [Fact]
    public async Task Undo_of_a_selection_whose_plants_are_gone_reports_zero_and_does_not_refresh()
    {
        var (service, _, refresher) = Create();

        var undone = await service.UndoWateringsAsync([new WateringReceipt(Guid.NewGuid(), Guid.NewGuid(), Now, null)]);

        Assert.Equal(0, undone);
        Assert.Equal(0, refresher.Requests);
    }
}
