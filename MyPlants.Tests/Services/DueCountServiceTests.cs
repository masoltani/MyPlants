using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

public class DueCountServiceTests
{
    private static (DueCountService Service, FakePlantRepository Plants, StubUserSession Session) Create()
    {
        var js = new FakeJsRuntime();
        var plants = new FakePlantRepository();
        var session = new StubUserSession();
        var preferences = new StubPreferences();

        var autoSync = new AutoSyncService(js, new StubPlantSync(), session, preferences);
        var reminders = new ReminderService(preferences, plants, session, js, new LocalizationService(js));

        return (new DueCountService(plants, js, autoSync, session, reminders), plants, session);
    }

    // Intervalle de 3 jours : arrosée il y a 5 jours, elle est en retard ; arrosée aujourd'hui, elle ne l'est pas.
    private static Plant Overdue() =>
        new() { Name = "En retard", WateringInterval = 3, LastWatered = DateTime.Today.AddDays(-5) };

    private static Plant UpToDate() =>
        new() { Name = "À jour", WateringInterval = 3, LastWatered = DateTime.Today };

    [Fact]
    public async Task InitializeAsync_counts_the_plants_to_water()
    {
        var (service, plants, _) = Create();
        plants.Plants.Add(Overdue());
        plants.Plants.Add(UpToDate());

        await service.InitializeAsync();

        Assert.Equal(1, service.Count);
    }

    // A2 : un changement de profil (connexion, déconnexion) met le décompte à jour sans navigation.
    [Fact]
    public async Task A_session_change_refreshes_the_count()
    {
        var (service, plants, session) = Create();
        await service.InitializeAsync();
        Assert.Equal(0, service.Count);

        plants.Plants.Add(Overdue());
        session.RaiseSessionChanged();

        Assert.Equal(1, service.Count);
    }

    // A2 : initialiser deux fois ne doit pas créer deux abonnements (deux rafraîchissements par événement).
    [Fact]
    public async Task Initializing_twice_does_not_subscribe_twice()
    {
        var (service, plants, session) = Create();
        await service.InitializeAsync();
        await service.InitializeAsync();

        var readsBefore = plants.GetAllCalls;
        session.RaiseSessionChanged();

        Assert.Equal(readsBefore + 1, plants.GetAllCalls);
    }

    [Fact]
    public async Task Disposing_stops_the_refreshes()
    {
        var (service, plants, session) = Create();
        await service.InitializeAsync();

        service.Dispose();

        var readsBefore = plants.GetAllCalls;
        session.RaiseSessionChanged();

        Assert.Equal(readsBefore, plants.GetAllCalls);
    }
}
