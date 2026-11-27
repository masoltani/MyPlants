using MyPlants.Businesses;
using MyPlants.Interfaces.IBusinesses;
using MyPlants.Interfaces.IRepositories;
using MyPlants.Interfaces.IServices;
using MyPlants.Models;

namespace MyPlants.Services;

public sealed class PlantService : IPlantService
{
    private readonly IPlantRepository _repository;
    private readonly IPlantBusiness _business;
    private readonly IUserSessionService _userSessionService;
    private readonly IDueCountRefresher _dueCount;

    public PlantService(
        IPlantRepository repository,
        IPlantBusiness business,
        IUserSessionService userSessionService,
        IDueCountRefresher dueCount)
    {
        _repository = repository;
        _business = business;
        _userSessionService = userSessionService;
        _dueCount = dueCount;
    }

    /// <summary>
    /// Plantes de l'appareil (IndexedDB) pour le profil courant. Le cloud n'est jamais lu ici : seule la
    /// synchronisation (PlantSyncService) l'interroge. Ainsi les modifications locales en attente restent
    /// visibles et l'affichage ne dépend pas du réseau.
    /// </summary>
    public async Task<IReadOnlyList<Plant>> GetPlantsAsync()
    {
        var plants = await _repository.GetAllAsync();

        // Filet de sécurité : une plante supprimée n'est jamais affichée, quelle que soit la source.
        return plants.Where(plant => plant.DeletedAt is null).ToList();
    }

    public Task<Plant?> GetPlantAsync(Guid id)
    {
        return _repository.GetByIdAsync(id);
    }

    public async Task AddPlantAsync(Plant plant)
    {
        if (plant.Id == Guid.Empty)
        {
            plant.Id = Guid.NewGuid();
        }

        await _repository.AddAsync(plant);

        _dueCount.RequestRefresh();
    }

    public async Task UpdatePlantAsync(Plant plant)
    {
        await _repository.UpdateAsync(plant);

        _dueCount.RequestRefresh();
    }

    public async Task ArchivePlantAsync(Guid id)
    {
        var plant = await _repository.GetByIdAsync(id);

        if (plant is null)
        {
            return;
        }

        plant.IsArchived = true;

        await _repository.UpdateAsync(plant);

        _dueCount.RequestRefresh();
    }

    /// <summary>
    /// Supprime la plante (suppression logique : elle reste en base, marquée supprimée et « à envoyer »,
    /// pour que la suppression parte au cloud puis aux autres appareils à la prochaine synchronisation).
    /// </summary>
    public async Task DeletePlantAsync(Guid id)
    {
        await _repository.DeleteAsync(id);

        _dueCount.RequestRefresh();
    }

    public Task<bool> WaterPlantAsync(Guid id) => WaterPlantAsync(id, DateTime.Now);

    public async Task<bool> WaterPlantAsync(Guid id, DateTime date)
    {
        var plant = await _repository.GetByIdAsync(id);
        if (plant is null || plant.IsArchived)
            return false;
        var watering = new Watering
        {
            PlantId = plant.Id,
            Date = date
        };
        await _repository.AddWateringAsync(watering);
        _business.SetLastWateringDate(plant, date);
        await _repository.UpdateAsync(plant);

        _dueCount.RequestRefresh();

        return true;
    }

    public Task<IReadOnlyList<Watering>> GetWateringHistoryAsync(Guid plantId)
    {
        return _repository.GetWateringHistoryAsync(plantId);
    }

    public async Task<bool> DeleteWateringAsync(Guid plantId, Guid wateringId)
    {
        var plant = await _repository.GetByIdAsync(plantId);

        if (plant is null)
            return false;

        await _repository.DeleteWateringAsync(wateringId);

        // Le dernier arrosage est toujours le plus récent de l'historique restant (nul s'il n'y en a plus).
        var history = await _repository.GetWateringHistoryAsync(plantId);
        var latest = _business.GetLastWateringDate(history);

        if (!WateringHistory.IsSameInstant(plant.LastWatered, latest))
        {
            plant.LastWatered = latest;

            await _repository.UpdateAsync(plant);
        }

        _dueCount.RequestRefresh();

        return true;
    }

    public async Task<int> ImportGuestPlantsAsync()
    {
        await _userSessionService.InitializeAsync();

        if (!_userSessionService.IsLoggedIn)
        {
            throw new InvalidOperationException(
                "Il faut être connecté pour importer les plantes invitées.");
        }

        var imported = await _repository.ImportGuestPlantsAsync(_userSessionService.ProfileId);

        if (imported > 0)
            _dueCount.RequestRefresh();

        return imported;
    }

    public async Task<bool> HasGuestPlantsAsync()
    {
        await _userSessionService.InitializeAsync();

        if (!_userSessionService.IsLoggedIn)
            return false;

        return await _repository.HasGuestPlantsAsync();
    }
}