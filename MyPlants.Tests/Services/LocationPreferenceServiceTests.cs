using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

// G1 : la ville est saisie à la main, nettoyée, et gardée uniquement dans les préférences de l'appareil.
public class LocationPreferenceServiceTests
{
    [Fact]
    public async Task There_is_no_city_at_first()
    {
        var service = new LocationPreferenceService(new StubPreferences());

        Assert.Null(await service.GetCityAsync());
    }

    [Fact]
    public async Task The_city_is_trimmed_and_saved_under_the_device_preference_key()
    {
        var preferences = new StubPreferences();
        var service = new LocationPreferenceService(preferences);

        await service.SetCityAsync("  Lyon ");

        Assert.Equal("Lyon", await service.GetCityAsync());
        Assert.Equal("Lyon", await preferences.GetAsync(LocationPreferenceService.PreferenceKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task An_empty_entry_clears_the_city(string? input)
    {
        var service = new LocationPreferenceService(new StubPreferences());
        await service.SetCityAsync("Lyon");

        await service.SetCityAsync(input);

        Assert.Null(await service.GetCityAsync());
    }

    [Fact]
    public void A_too_long_city_is_cut()
    {
        var cleaned = LocationPreferenceService.Clean(new string('a', LocationPreferenceService.MaxCityLength + 40));

        Assert.Equal(LocationPreferenceService.MaxCityLength, cleaned!.Length);
    }
}
