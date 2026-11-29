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
    /// <summary>
    /// Enregistre un arrosage et met à jour le dernier arrosage de la plante. Renvoie de quoi l'annuler tout de
    /// suite (<see cref="UndoWateringAsync"/>), ou null si la plante est introuvable ou archivée.
    /// La note est facultative : elle est nettoyée (espaces) et limitée à <see cref="Watering.MaxNoteLength"/> caractères.
    /// </summary>
    Task<WateringReceipt?> RecordWateringAsync(Guid id, DateTime date, string? note = null);

    /// <summary>
    /// Annule un arrosage enregistré par erreur : il est supprimé (comme D3) et le dernier arrosage de la plante
    /// retrouve sa valeur d'avant, sauf si la plante a été arrosée entre-temps.
    /// </summary>
    Task<bool> UndoWateringAsync(WateringReceipt receipt);

    /// <summary>
    /// Arrose plusieurs plantes à la même date (E5). Les plantes introuvables ou archivées sont ignorées, une plante
    /// citée deux fois n'est arrosée qu'une fois, et le badge n'est rafraîchi qu'une seule fois à la fin.
    /// Renvoie un reçu par plante arrosée.
    /// </summary>
    Task<IReadOnlyList<WateringReceipt>> RecordWateringsAsync(IEnumerable<Guid> ids, DateTime date);

    /// <summary>Annule plusieurs arrosages d'un coup (un seul rafraîchissement du badge). Renvoie le nombre annulé.</summary>
    Task<int> UndoWateringsAsync(IEnumerable<WateringReceipt> receipts);

    /// <summary>Longueur maximale d'un report d'arrosage, en jours.</summary>
    const int MaxPostponeDays = 3;

    /// <summary>
    /// Reporte l'arrosage d'une plante de 1 à <see cref="MaxPostponeDays"/> jours à partir d'aujourd'hui (E3).
    /// L'historique n'est pas touché. Renvoie false si la plante est introuvable ou archivée, ou si la durée est hors limites.
    /// </summary>
    Task<bool> PostponeWateringAsync(Guid id, int days);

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
