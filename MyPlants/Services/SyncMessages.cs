using MyPlants.Businesses;
using MyPlants.Models;
using MyPlants.Resources;

namespace MyPlants.Services;

/// <summary>Message traduit (langue courante) à afficher pour un échec de synchronisation.</summary>
public static class SyncMessages
{
    public static string For(Exception exception) => For(SyncFailureClassifier.Classify(exception));

    public static string For(SyncFailureKind kind) => kind switch
    {
        SyncFailureKind.Offline => SharedResource.Sync_Error_Offline,
        SyncFailureKind.NotSignedIn => SharedResource.Sync_Error_NotSignedIn,
        SyncFailureKind.Network => SharedResource.Sync_Error_Network,
        _ => SharedResource.Sync_Error_Server
    };
}
