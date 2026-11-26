namespace MyPlants.Models;

/// <summary>Pourquoi une synchronisation a échoué. L'interface en déduit un message traduit.</summary>
public enum SyncFailureKind
{
    /// <summary>L'appareil est hors ligne : rien n'a été tenté.</summary>
    Offline,

    /// <summary>Aucun compte connecté, ou session expirée : une connexion est nécessaire.</summary>
    NotSignedIn,

    /// <summary>Le serveur est injoignable (réseau coupé en cours de route).</summary>
    Network,

    /// <summary>Le serveur a refusé ou n'a pas pu traiter la demande, ou erreur inattendue.</summary>
    Server
}

/// <summary>
/// Échec de synchronisation, avec un code (<see cref="Kind"/>) au lieu d'une phrase destinée à l'utilisateur.
/// Le texte de <see cref="Exception.Message"/> est technique (journaux) : l'interface affiche
/// le message des ressources correspondant au code (voir SyncMessages).
/// Dérive de <see cref="InvalidOperationException"/>, comme les erreurs levées auparavant.
/// </summary>
public sealed class SyncException : InvalidOperationException
{
    public SyncFailureKind Kind { get; }

    public SyncException(SyncFailureKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }
}
