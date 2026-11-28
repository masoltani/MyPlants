namespace MyPlants.Models;

public class Watering
{
    public string ProfileId { get; set; } = "guest";
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    public string? Note { get; set; }

    /// <summary>Longueur maximale d'une note d'arrosage.</summary>
    public const int MaxNoteLength = 500;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Suppression logique : l'arrosage reste en base pour que la suppression soit synchronisée.</summary>
    public DateTime? DeletedAt { get; set; }

    public bool IsSynced { get; set; } = false;
}
