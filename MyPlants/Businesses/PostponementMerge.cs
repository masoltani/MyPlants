using MyPlants.Models;

namespace MyPlants.Businesses;

/// <summary>
/// Synchronisation du report d'arrosage (E3). Tant que la colonne « postponed_until » n'existe pas dans le cloud,
/// une plante reçue n'a jamais de report : sans précaution, elle effacerait celui qui est en cours sur cet appareil.
/// Classe pure, simple à tester.
/// </summary>
public static class PostponementMerge
{
    /// <summary>
    /// Garde le report local quand le cloud n'en a pas et qu'aucun arrosage n'a eu lieu depuis
    /// (un arrosage fait ailleurs annule légitimement le report).
    /// </summary>
    public static void KeepLocalWhenCloudHasNone(Plant cloud, Plant? local)
    {
        if (local?.PostponedUntil is null || cloud.PostponedUntil is not null)
            return;

        if (WateringHistory.IsSameInstant(cloud.LastWatered, local.LastWatered))
            cloud.PostponedUntil = local.PostponedUntil;
    }
}
