using MyPlants.Models;

namespace MyPlants.Businesses;

/// <summary>
/// Champs récents que le cloud peut ne pas encore connaître (colonne absente, ou plante écrite par une ancienne
/// version de l'application) : une plante reçue ne doit pas effacer la valeur déjà présente sur cet appareil.
/// Classe pure, simple à tester.
/// </summary>
public static class CloudFieldsMerge
{
    public static void KeepLocalValuesTheCloudLacks(Plant cloud, Plant? local)
    {
        ArgumentNullException.ThrowIfNull(cloud);

        PostponementMerge.KeepLocalWhenCloudHasNone(cloud, local);

        // « Intérieur / extérieur » (G1) : null côté cloud veut dire « inconnu », pas « intérieur ».
        if (cloud.IsOutdoor is null && local?.IsOutdoor is not null)
            cloud.IsOutdoor = local.IsOutdoor;
    }
}
