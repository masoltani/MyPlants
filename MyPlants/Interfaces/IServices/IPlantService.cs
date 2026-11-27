using MyPlants.Models;

namespace MyPlants.Interfaces.IServices;

public interface IPlantService
{
    Task<IReadOnlyList<Plant>> GetPlantsAsync();
    Task<Plant?> GetPlantAsync(Guid id);
    Task AddPlantAsync(Plant plant);
    Task UpdatePlantAsync(Plant plant);
    Task ArchivePlantAsync(Guid id);
    Task DeletePlantAsync(Guid id);
    Task<bool> WaterPlantAsync(Guid id);
    Task<IReadOnlyList<Watering>> GetWateringHistoryAsync(Guid plantId);

    /// <summary>
    /// Supprime un arrosage de l'historique (suppression logique, fonctionne hors ligne) et recalcule la date du
    /// dernier arrosage de la plante d'après les arrosages restants. Renvoie false si la plante est introuvable.
    /// </summary>
    Task<bool> DeleteWateringAsync(Guid plantId, Guid wateringId);
    Task<bool> WaterPlantAsync(Guid id, DateTime date);
    Task<int> ImportGuestPlantsAsync();
    Task<bool> HasGuestPlantsAsync();
}
