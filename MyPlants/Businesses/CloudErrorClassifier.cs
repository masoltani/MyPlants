using System.Text.RegularExpressions;

using Microsoft.JSInterop;

namespace MyPlants.Businesses;

/// <summary>Type d'une erreur venue du cloud (Supabase).</summary>
public enum CloudErrorKind
{
    /// <summary>
    /// Erreur non reconnue : un bug ou une réponse inattendue.
    /// Elle n'est jamais prise pour une panne réseau, afin de ne pas être masquée.
    /// </summary>
    Unknown,

    /// <summary>Réseau coupé ou serveur injoignable : l'utilisateur continue en local et réessaie plus tard.</summary>
    Network,

    /// <summary>Session absente ou expirée : une nouvelle connexion est nécessaire.</summary>
    Auth,

    /// <summary>Accès refusé par les règles de sécurité du serveur (RLS).</summary>
    Rls
}

/// <summary>
/// Classe les erreurs du cloud par type. Remplace la recherche de mots dans les messages d'erreur.
/// Classe pure (aucun accès réseau ni stockage), comme <see cref="PlantSyncPlanner"/>.
///
/// Contrat avec wwwroot/js/cloudErrors.js : les fonctions JavaScript qui parlent à Supabase lèvent des
/// erreurs dont le message contient une étiquette « [cloud:network] », « [cloud:auth] », « [cloud:rls] »
/// ou « [cloud:unknown] ». Une exception JavaScript sans étiquette est donc de type inconnu.
/// </summary>
public static class CloudErrorClassifier
{
    private static readonly Regex Tag = new(
        @"\[cloud:(?<kind>network|auth|rls|unknown)\]",
        RegexOptions.CultureInvariant);

    public static CloudErrorKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            HttpRequestException => CloudErrorKind.Network,
            JSException => FromMessage(exception.Message),
            _ => CloudErrorKind.Unknown
        };
    }

    public static bool IsNetworkError(Exception exception) =>
        Classify(exception) == CloudErrorKind.Network;

    // L'étiquette est cherchée partout dans le message : selon le navigateur, il peut être précédé de « Error: ».
    private static CloudErrorKind FromMessage(string? message)
    {
        if (string.IsNullOrEmpty(message))
            return CloudErrorKind.Unknown;

        var match = Tag.Match(message);

        if (!match.Success)
            return CloudErrorKind.Unknown;

        return match.Groups["kind"].Value switch
        {
            "network" => CloudErrorKind.Network,
            "auth" => CloudErrorKind.Auth,
            "rls" => CloudErrorKind.Rls,
            _ => CloudErrorKind.Unknown
        };
    }
}
