using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

using MyPlants;
using MyPlants.Businesses;
using MyPlants.Interfaces.IBusinesses;
using MyPlants.Interfaces.IRepositories;
using MyPlants.Interfaces.IServices;
using MyPlants.Repositories;
using MyPlants.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// Repositories
builder.Services
    .AddScoped<IPlantRepository, IndexedDbPlantRepository>()
    .AddScoped<ISupabasePlantRepository, SupabasePlantRepository>()
    .AddScoped<ISupabaseWateringRepository, SupabaseWateringRepository>()
    .AddScoped<ILocalWateringRepository, IndexedDbWateringRepository>();

// Businesses
builder.Services.AddScoped<IPlantBusiness, PlantBusiness>();

// Services
builder.Services
    .AddScoped<IPlantService, PlantService>()
    .AddSingleton<AppInfoService>()
    .AddSingleton<LocalizationService>()
    .AddSingleton<OnlineOfflineService>()
    .AddSingleton<IOnlineOfflineService>(sp => sp.GetRequiredService<OnlineOfflineService>())
    .AddScoped<IUserSessionService, UserSessionService>()
    .AddScoped<IPlantSyncService, PlantSyncService>()
    .AddScoped<IChangelogService, ChangelogService>()
    .AddScoped<IPreferencesService, PreferencesService>()
    .AddScoped<DateDisplayService>()
    .AddScoped<AutoSyncService>()
    .AddScoped<SyncCursorStore>()
    .AddScoped<SyncStatusService>()
    .AddScoped<ICrossTabLock, BrowserLockService>()
    .AddScoped<DueCountService>()
    .AddScoped<IDueCountRefresher>(sp => sp.GetRequiredService<DueCountService>())
    .AddScoped<BackupService>()
    .AddScoped<LocationPreferenceService>()
    .AddScoped<ReminderService>(); ;

var app = builder.Build();

await app.Services.GetRequiredService<LocalizationService>().InitializeAsync();
await app.Services.GetRequiredService<OnlineOfflineService>().InitializeAsync();
await app.Services.GetRequiredService<DateDisplayService>().InitializeAsync();
await app.Services.GetRequiredService<IUserSessionService>().InitializeAsync();
await app.Services.GetRequiredService<AutoSyncService>().InitializeAsync();
await app.Services.GetRequiredService<ReminderService>().InitializeAsync();
await app.Services.GetRequiredService<DueCountService>().InitializeAsync();

await app.RunAsync();
