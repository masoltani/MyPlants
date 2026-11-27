using MyPlants.Models;

namespace MyPlants.Businesses;

/// <summary>
/// Calculs sur l'historique d'arrosage d'une plante. Classe pure (aucun accès réseau ni stockage).
/// </summary>
public static class WateringHistory
{
    /// <summary>
    /// Date du dernier arrosage : la plus récente parmi les arrosages non supprimés ; null s'il n'y en a plus.
    /// </summary>
    public static DateTime? LatestDate(IEnumerable<Watering> waterings)
    {
        ArgumentNullException.ThrowIfNull(waterings);

        DateTime? latest = null;

        foreach (var watering in waterings)
        {
            if (watering.DeletedAt is not null)
                continue;

            if (latest is null || watering.Date > latest)
                latest = watering.Date;
        }

        return latest;
    }

    /// <summary>
    /// Deux dates désignent-elles le même instant (à la seconde près) ? Évite de « corriger » une date qui n'a
    /// pas changé quand elle arrive du cloud avec un fuseau différent, ce qui provoquerait des allers-retours
    /// de synchronisation inutiles entre appareils.
    /// </summary>
    public static bool IsSameInstant(DateTime? first, DateTime? second)
    {
        if (first is null || second is null)
            return first is null && second is null;

        return Math.Abs((first.Value.ToUniversalTime() - second.Value.ToUniversalTime()).TotalSeconds) < 1;
    }
}
