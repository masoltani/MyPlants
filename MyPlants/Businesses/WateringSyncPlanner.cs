using MyPlants.Models;

namespace MyPlants.Businesses;

/// <summary>Résultat d'une comparaison entre les arrosages locaux et ceux du cloud.</summary>
public sealed record WateringSyncPlan(
    IReadOnlyList<Watering> ToPush,
    IReadOnlyList<Watering> ToPull,
    IReadOnlyList<Watering> ToMarkSynced);

/// <summary>
/// Décide quels arrosages envoyer au cloud et lesquels récupérer.
/// Classe pure (aucun accès réseau ni stockage), comme <see cref="PlantSyncPlanner"/>.
///
/// Un arrosage n'est jamais modifié, sauf pour être supprimé (suppression logique : DeletedAt renseigné).
/// Il suffit donc de comparer les identifiants et l'état « supprimé » : il n'y a aucun conflit à résoudre,
/// car une suppression l'emporte toujours, d'où qu'elle vienne.
/// </summary>
public static class WateringSyncPlanner
{
    public static WateringSyncPlan Plan(
        IEnumerable<Watering> localWaterings,
        IEnumerable<Watering> cloudWaterings,
        IReadOnlySet<Guid> cloudPlantIds)
    {
        var local = localWaterings.ToList();
        var cloud = cloudWaterings.ToList();

        var localById = local.ToDictionary(watering => watering.Id);
        var cloudById = cloud.ToDictionary(watering => watering.Id);

        var toPush = new List<Watering>();
        var toMarkSynced = new List<Watering>();

        foreach (var watering in local.Where(watering => !watering.IsSynced))
        {
            if (!cloudById.TryGetValue(watering.Id, out var remote))
            {
                if (watering.DeletedAt is not null)
                {
                    // Supprimé avant d'avoir été envoyé : le cloud ne l'a jamais connu, rien à propager.
                    toMarkSynced.Add(watering);
                }
                else if (cloudPlantIds.Contains(watering.PlantId))
                {
                    toPush.Add(watering);
                }

                // Sinon, la plante n'existe pas dans le cloud (par exemple, supprimée avant
                // d'avoir été envoyée) : l'arrosage reste local, il serait refusé par le serveur.
            }
            else if (remote.DeletedAt is not null)
            {
                // Supprimé aussi dans le cloud : rien à envoyer. Si l'arrosage local est encore actif,
                // la suppression du cloud l'emporte (voir « toPull » plus bas).
                if (watering.DeletedAt is not null)
                    toMarkSynced.Add(watering);
            }
            else if (watering.DeletedAt is not null)
            {
                // Supprimé ici, encore actif dans le cloud : propager la suppression.
                toPush.Add(watering);
            }
            else
            {
                // Déjà présent dans le cloud (envoi réussi mais non enregistré localement).
                toMarkSynced.Add(watering);
            }
        }

        var toPull = cloud
            .Where(remote => localById.TryGetValue(remote.Id, out var existing)
                // Connu ici : on ne reprend que la suppression venue du cloud, sur un arrosage encore actif.
                ? remote.DeletedAt is not null && existing.DeletedAt is null
                // Inconnu ici : on récupère l'arrosage, sauf s'il est déjà supprimé (rien à afficher).
                : remote.DeletedAt is null)
            .ToList();

        return new WateringSyncPlan(toPush, toPull, toMarkSynced);
    }
}
