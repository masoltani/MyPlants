using MyPlants.Interfaces.IRepositories;
using MyPlants.Models;

namespace MyPlants.Tests.Fakes;

/// <summary>
/// Dépôt de plantes en mémoire, pour tester les services sans navigateur.
/// Reproduit les règles de indexedDb.js : une plante supprimée n'est plus visible,
/// et toute écriture la marque « à envoyer » (IsSynced = false).
/// </summary>
public sealed class FakePlantRepository : IPlantRepository
{
    public List<Plant> Plants { get; } = [];

    public List<Watering> Waterings { get; } = [];

    /// <summary>Vrai pour simuler une source qui renverrait aussi les plantes supprimées.</summary>
    public bool ReturnDeletedPlants { get; set; }

    /// <summary>Identifiants « déjà pris » dans le stockage (autre profil, plante supprimée) : AddAsync et AddWateringAsync les refusent.</summary>
    public HashSet<Guid> TakenIds { get; } = [];

    /// <summary>Nombre de lectures de la liste, pour vérifier qu'un rafraîchissement a eu lieu.</summary>
    public int GetAllCalls { get; private set; }

    public Task<IReadOnlyList<Plant>> GetAllAsync()
    {
        GetAllCalls++;

        var visible = Plants.Where(plant => ReturnDeletedPlants || plant.DeletedAt is null).ToList();

        return Task.FromResult<IReadOnlyList<Plant>>(visible);
    }

    public Task<Plant?> GetByIdAsync(Guid id) =>
        Task.FromResult(Plants.FirstOrDefault(plant => plant.Id == id && plant.DeletedAt is null));

    public Task AddAsync(Plant plant)
    {
        if (TakenIds.Contains(plant.Id))
            throw new InvalidOperationException("Identifiant déjà utilisé.");

        plant.IsSynced = false;
        Plants.Add(plant);

        return Task.CompletedTask;
    }

    public Task UpdateAsync(Plant plant)
    {
        var index = Plants.FindIndex(existing => existing.Id == plant.Id);

        if (index >= 0)
        {
            plant.UpdatedAt = DateTime.UtcNow;
            plant.IsSynced = false;
            Plants[index] = plant;
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id)
    {
        var plant = Plants.FirstOrDefault(existing => existing.Id == id);

        if (plant is not null)
        {
            var now = DateTime.UtcNow;

            plant.DeletedAt = now;
            plant.UpdatedAt = now;
            plant.IsSynced = false;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Plant>> GetUnsyncedAsync() =>
        Task.FromResult<IReadOnlyList<Plant>>(Plants.Where(plant => !plant.IsSynced).ToList());

    public Task MarkAsSyncedAsync(Guid id, DateTime? expectedUpdatedAt = null)
    {
        var plant = Plants.FirstOrDefault(existing => existing.Id == id);

        if (plant is not null && (expectedUpdatedAt is null || plant.UpdatedAt == expectedUpdatedAt))
            plant.IsSynced = true;

        return Task.CompletedTask;
    }

    public Task UpsertFromCloudAsync(Plant plant, DateTime? expectedLocalUpdatedAt = null)
    {
        plant.IsSynced = true;

        var index = Plants.FindIndex(existing => existing.Id == plant.Id);

        if (index >= 0)
            Plants[index] = plant;
        else
            Plants.Add(plant);

        return Task.CompletedTask;
    }

    // Comme indexedDb.js : les arrosages supprimés (suppression logique) ne sont plus renvoyés.
    public Task<IReadOnlyList<Watering>> GetWateringHistoryAsync(Guid plantId) =>
        Task.FromResult<IReadOnlyList<Watering>>(
            Waterings.Where(watering => watering.PlantId == plantId && watering.DeletedAt is null).ToList());

    public Task DeleteWateringAsync(Guid wateringId)
    {
        var watering = Waterings.FirstOrDefault(entry => entry.Id == wateringId);

        if (watering is not null && watering.DeletedAt is null)
        {
            watering.DeletedAt = DateTime.UtcNow;
            watering.UpdatedAt = DateTime.UtcNow;
            watering.IsSynced = false;
        }

        return Task.CompletedTask;
    }

    public Task AddWateringAsync(Watering watering)
    {
        if (TakenIds.Contains(watering.Id))
            throw new InvalidOperationException("Identifiant déjà utilisé.");

        Waterings.Add(watering);

        return Task.CompletedTask;
    }

    public Task<int> ImportGuestPlantsAsync(string targetProfileId) => Task.FromResult(0);

    public Task<bool> HasGuestPlantsAsync() => Task.FromResult(false);
}
