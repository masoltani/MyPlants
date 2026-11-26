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
}
