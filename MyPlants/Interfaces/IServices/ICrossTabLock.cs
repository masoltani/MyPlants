namespace MyPlants.Interfaces.IServices;

/// <summary>
/// Verrou partagé entre tous les onglets de l'application. <see cref="AcquireAsync"/> attend son tour ;
/// le verrou est relâché en libérant (Dispose) la valeur renvoyée.
/// </summary>
public interface ICrossTabLock
{
    Task<IAsyncDisposable> AcquireAsync(string name);
}
