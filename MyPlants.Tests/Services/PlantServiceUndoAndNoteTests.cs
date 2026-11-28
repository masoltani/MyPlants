using MyPlants.Businesses;
using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

// D2 : annuler l'arrosage qu'on vient de faire. D5 : note facultative sur un arrosage.
public class PlantServiceUndoAndNoteTests
{
    private static readonly DateTime Before = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Local);
    private static readonly DateTime Now = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Local);

    private static (PlantService Service, FakePlantRepository Repository, CountingDueCountRefresher Refresher) Create()
    {
        var repository = new FakePlantRepository();
        var refresher = new CountingDueCountRefresher();
        var session = new StubUserSession { IsLoggedIn = false, ProfileId = "guest" };

        return (new PlantService(repository, new PlantBusiness(), session, refresher), repository, refresher);
    }

    private static Plant AddPlant(FakePlantRepository repository, DateTime? lastWatered)
    {
        var plant = new Plant { Name = "Monstera", LastWatered = lastWatered, WateringInterval = 7 };
        repository.Plants.Add(plant);

        return plant;
    }

    [Fact]
    public async Task Recording_a_watering_returns_a_receipt_with_the_previous_last_watering()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, Before);

        var receipt = await service.RecordWateringAsync(plant.Id, Now);

        Assert.NotNull(receipt);
        Assert.Equal(plant.Id, receipt.PlantId);
        Assert.Equal(Now, receipt.Date);
        Assert.Equal(Before, receipt.PreviousLastWatered);
        Assert.Equal(Now, plant.LastWatered);
        Assert.Equal(receipt.WateringId, Assert.Single(repository.Waterings).Id);
    }

    [Fact]
    public async Task Recording_a_watering_for_an_unknown_or_archived_plant_returns_null()
    {
        var (service, repository, _) = Create();
        var archived = AddPlant(repository, Before);
        archived.IsArchived = true;

        Assert.Null(await service.RecordWateringAsync(Guid.NewGuid(), Now));
        Assert.Null(await service.RecordWateringAsync(archived.Id, Now));
        Assert.Empty(repository.Waterings);
    }

    [Fact]
    public async Task WaterPlantAsync_still_works_and_reports_success()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, null);

        Assert.True(await service.WaterPlantAsync(plant.Id, Now));
        Assert.False(await service.WaterPlantAsync(Guid.NewGuid(), Now));
        Assert.Equal(Now, plant.LastWatered);
    }

    [Fact]
    public async Task Undo_deletes_the_watering_and_restores_the_previous_last_watering()
    {
        var (service, repository, refresher) = Create();
        var plant = AddPlant(repository, Before);
        var receipt = await service.RecordWateringAsync(plant.Id, Now);
        var requestsBefore = refresher.Requests;

        Assert.True(await service.UndoWateringAsync(receipt!));

        Assert.Equal(Before, plant.LastWatered);
        Assert.NotNull(Assert.Single(repository.Waterings).DeletedAt);
        Assert.False(plant.IsSynced, "la date restaurée doit repartir vers le cloud");
        Assert.True(refresher.Requests > requestsBefore);
    }

    [Fact]
    public async Task Undo_of_the_very_first_watering_clears_the_last_watering()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, null);
        var receipt = await service.RecordWateringAsync(plant.Id, Now);

        await service.UndoWateringAsync(receipt!);

        Assert.Null(plant.LastWatered);
    }

    [Fact]
    public async Task Undo_keeps_the_last_watering_when_the_plant_was_watered_later()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, Before);
        var receipt = await service.RecordWateringAsync(plant.Id, Now);
        var later = Now.AddDays(1);
        await service.RecordWateringAsync(plant.Id, later);

        await service.UndoWateringAsync(receipt!);

        Assert.Equal(later, plant.LastWatered);
    }

    [Fact]
    public async Task Undo_of_a_backdated_watering_does_not_touch_the_last_watering()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, Now);
        var receipt = await service.RecordWateringAsync(plant.Id, Before);

        await service.UndoWateringAsync(receipt!);

        Assert.Equal(Now, plant.LastWatered);
        Assert.NotNull(Assert.Single(repository.Waterings).DeletedAt);
    }

    [Fact]
    public async Task Undo_returns_false_when_the_plant_no_longer_exists()
    {
        var (service, _, _) = Create();

        Assert.False(await service.UndoWateringAsync(new WateringReceipt(Guid.NewGuid(), Guid.NewGuid(), Now, null)));
    }

    // ------------------------------------------------------------------ E3 : reporter un arrosage

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Postponing_sets_the_date_without_touching_the_history(int days)
    {
        var (service, repository, refresher) = Create();
        var plant = AddPlant(repository, Before);
        plant.IsSynced = true;

        Assert.True(await service.PostponeWateringAsync(plant.Id, days));

        Assert.Equal(DateTime.Today.AddDays(days), plant.PostponedUntil);
        Assert.Equal(Before, plant.LastWatered);
        Assert.Empty(repository.Waterings);
        Assert.False(plant.IsSynced, "le report doit partir vers le cloud");
        Assert.Equal(1, refresher.Requests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    public async Task Postponing_outside_one_to_three_days_is_refused(int days)
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, Before);

        Assert.False(await service.PostponeWateringAsync(plant.Id, days));
        Assert.Null(plant.PostponedUntil);
    }

    [Fact]
    public async Task Postponing_an_unknown_or_archived_plant_is_refused()
    {
        var (service, repository, _) = Create();
        var archived = AddPlant(repository, Before);
        archived.IsArchived = true;

        Assert.False(await service.PostponeWateringAsync(Guid.NewGuid(), 1));
        Assert.False(await service.PostponeWateringAsync(archived.Id, 1));
    }

    [Fact]
    public async Task Watering_clears_the_postponement_and_undo_puts_it_back()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, Before);
        await service.PostponeWateringAsync(plant.Id, 2);
        var postponed = plant.PostponedUntil;

        var receipt = await service.RecordWateringAsync(plant.Id, Now);

        Assert.Null(plant.PostponedUntil);

        await service.UndoWateringAsync(receipt!);

        Assert.Equal(postponed, plant.PostponedUntil);
        Assert.Equal(Before, plant.LastWatered);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  Engrais ajouté  ", "Engrais ajouté")]
    public async Task The_note_is_trimmed_and_an_empty_note_is_not_stored(string? input, string? expected)
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, null);

        await service.RecordWateringAsync(plant.Id, Now, input);

        Assert.Equal(expected, Assert.Single(repository.Waterings).Note);
    }

    [Fact]
    public async Task A_too_long_note_is_truncated()
    {
        var (service, repository, _) = Create();
        var plant = AddPlant(repository, null);

        await service.RecordWateringAsync(plant.Id, Now, new string('x', Watering.MaxNoteLength + 50));

        Assert.Equal(Watering.MaxNoteLength, Assert.Single(repository.Waterings).Note!.Length);
    }
}
