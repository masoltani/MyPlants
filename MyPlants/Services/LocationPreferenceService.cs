using MyPlants.Interfaces.IServices;

namespace MyPlants.Services;

/// <summary>
/// Ville de l'utilisateur, pour la météo des plantes d'extérieur (G1). Saisie à la main, sans GPS, et mémorisée
/// uniquement sur cet appareil : elle n'est jamais envoyée au cloud.
/// </summary>
public sealed class LocationPreferenceService
{
    public const string PreferenceKey = "location-city";
    public const int MaxCityLength = 100;

    private readonly IPreferencesService _preferences;

    public LocationPreferenceService(IPreferencesService preferences)
    {
        _preferences = preferences;
    }

    /// <summary>La ville enregistrée ; null si aucune.</summary>
    public async Task<string?> GetCityAsync() => Clean(await _preferences.GetAsync(PreferenceKey));

    /// <summary>Enregistre la ville (espaces retirés, longueur limitée). Une saisie vide efface la ville.</summary>
    public async Task SetCityAsync(string? city) =>
        await _preferences.SetAsync(PreferenceKey, Clean(city) ?? string.Empty);

    /// <summary>Espaces retirés, longueur limitée ; null si vide.</summary>
    public static string? Clean(string? city)
    {
        var trimmed = city?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return null;

        return trimmed.Length > MaxCityLength ? trimmed[..MaxCityLength].TrimEnd() : trimmed;
    }
}
