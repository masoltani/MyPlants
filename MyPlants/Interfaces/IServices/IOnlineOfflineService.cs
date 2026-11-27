namespace MyPlants.Interfaces.IServices;

/// <summary>État du réseau de l'appareil, simulable dans les tests.</summary>
public interface IOnlineOfflineService
{
    bool IsOnline { get; }

    event Action<bool>? OnStatusChanged;
}
