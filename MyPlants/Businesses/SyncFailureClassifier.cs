using MyPlants.Models;

namespace MyPlants.Businesses;

/// <summary>
/// Déduit le code d'échec d'une synchronisation à partir d'une exception quelconque.
/// Classe pure (aucun accès réseau ni stockage), comme <see cref="CloudErrorClassifier"/>.
/// </summary>
public static class SyncFailureClassifier
{
    public static SyncFailureKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is SyncException sync)
            return sync.Kind;

        return CloudErrorClassifier.Classify(exception) switch
        {
            CloudErrorKind.Network => SyncFailureKind.Network,
            CloudErrorKind.Auth => SyncFailureKind.NotSignedIn,
            // Droits refusés (RLS) ou erreur non reconnue : jamais présentés comme une simple panne réseau.
            _ => SyncFailureKind.Server
        };
    }
}
