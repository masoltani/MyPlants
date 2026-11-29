using MyPlants.Models;

namespace MyPlants.Businesses;

/// <summary>Ce qui manque à une plante pour qu'on puisse calculer son prochain arrosage (E4).</summary>
public enum MissingScheduleInfo
{
    /// <summary>Rien ne manque (ou la plante est archivée : elle n'a pas à être complétée).</summary>
    None,

    /// <summary>Aucun intervalle d'arrosage.</summary>
    WateringInterval,

    /// <summary>Ni dernier arrosage, ni date de plantation : il n'y a pas de point de départ.</summary>
    FirstWatering
}

/// <summary>
/// Explique pourquoi une plante n'a pas d'échéance. Suit exactement les conditions où
/// <see cref="PlantSorter.GetDaysUntilWatering"/> ne renvoie rien. Classe pure, simple à tester.
/// </summary>
public static class WateringDiagnosis
{
    public static MissingScheduleInfo Diagnose(Plant plant)
    {
        ArgumentNullException.ThrowIfNull(plant);

        if (plant.IsArchived)
            return MissingScheduleInfo.None;

        if (plant.WateringInterval is null)
            return MissingScheduleInfo.WateringInterval;

        if (plant.LastWatered is null && plant.DatePlanted is null)
            return MissingScheduleInfo.FirstWatering;

        return MissingScheduleInfo.None;
    }
}
