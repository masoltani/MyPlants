using MyPlants.Models;
using MyPlants.Services;
using MyPlants.Tests.Fakes;

namespace MyPlants.Tests.Services;

public class ReminderServiceTests
{
    private sealed class Context
    {
        public ScriptedJsRuntime Js { get; } = new();
        public StubPreferences Preferences { get; } = new();
        public FakePlantRepository Plants { get; } = new();
        public StubUserSession Session { get; } = new() { ProfileId = "account:user-1" };
        public ReminderService Service { get; }

        public Context()
        {
            Service = new ReminderService(Preferences, Plants, Session, Js, new LocalizationService(Js));
        }

        public void ReturnFromEnable(string result) => Js.Handlers["myPlantsReminders.enable"] = _ => result;

        public void Throw(string function) =>
            Js.Handlers[function] = _ => throw new InvalidOperationException("JavaScript indisponible");
    }

    // ------------------------------------------------------------------ heure

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    [InlineData(100)]
    public async Task An_hour_out_of_range_is_ignored(int hour)
    {
        var ctx = new Context();

        await ctx.Service.SetHourAsync(hour);

        Assert.Equal(ReminderService.DefaultHour, ctx.Service.Hour);
        Assert.Null(await ctx.Preferences.GetAsync("reminders-local-hour"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(23)]
    public async Task A_valid_hour_is_kept_and_remembered(int hour)
    {
        var ctx = new Context();

        await ctx.Service.SetHourAsync(hour);

        Assert.Equal(hour, ctx.Service.Hour);
        Assert.Equal(hour.ToString(), await ctx.Preferences.GetAsync("reminders-local-hour"));
    }

    [Fact]
    public async Task Changing_the_hour_rewrites_the_settings_only_when_reminders_are_enabled()
    {
        var ctx = new Context();
        await ctx.Service.SetHourAsync(8);
        Assert.Equal(0, ctx.Js.CountOf("myPlantsReminders.saveSettings"));

        ctx.ReturnFromEnable("ok");
        await ctx.Service.EnableAsync();
        var before = ctx.Js.CountOf("myPlantsReminders.saveSettings");

        await ctx.Service.SetHourAsync(18);

        Assert.Equal(before + 1, ctx.Js.CountOf("myPlantsReminders.saveSettings"));
    }

    [Theory]
    [InlineData("99")]
    [InlineData("-3")]
    [InlineData("abc")]
    public async Task A_corrupted_saved_hour_falls_back_to_the_default(string saved)
    {
        var ctx = new Context();
        await ctx.Preferences.SetAsync("reminders-local-hour", saved);

        await ctx.Service.InitializeAsync();

        Assert.Equal(ReminderService.DefaultHour, ctx.Service.Hour);
    }

    [Fact]
    public async Task Initialize_restores_the_saved_state()
    {
        var ctx = new Context();
        await ctx.Preferences.SetAsync("reminders-local-enabled", "1");
        await ctx.Preferences.SetAsync("reminders-local-hour", "6");

        await ctx.Service.InitializeAsync();

        Assert.True(ctx.Service.Enabled);
        Assert.Equal(6, ctx.Service.Hour);
        await ctx.Service.DisposeAsync();
    }

    // ------------------------------------------------------------------ activation

    [Theory]
    [InlineData("denied", ReminderEnableResult.Denied)]
    [InlineData("unsupported", ReminderEnableResult.Unsupported)]
    [InlineData("n'importe quoi", ReminderEnableResult.Failed)]
    public async Task A_refused_activation_leaves_reminders_disabled(string jsResult, ReminderEnableResult expected)
    {
        var ctx = new Context();
        ctx.ReturnFromEnable(jsResult);

        var result = await ctx.Service.EnableAsync();

        Assert.Equal(expected, result);
        Assert.False(ctx.Service.Enabled);
        Assert.Null(await ctx.Preferences.GetAsync("reminders-local-enabled"));
        Assert.Equal(0, ctx.Js.CountOf("myPlantsReminders.saveSettings"));
    }

    [Fact]
    public async Task A_JavaScript_error_during_activation_is_a_failure_not_an_exception()
    {
        var ctx = new Context();
        ctx.Throw("myPlantsReminders.enable");

        Assert.Equal(ReminderEnableResult.Failed, await ctx.Service.EnableAsync());
        Assert.False(ctx.Service.Enabled);
    }

    [Fact]
    public async Task A_successful_activation_saves_the_settings_and_the_snapshot()
    {
        var ctx = new Context();
        ctx.ReturnFromEnable("ok");
        ctx.Plants.Plants.Add(new Plant { Name = "A", WateringInterval = 7, LastWatered = DateTime.Today.AddDays(-10) });

        var result = await ctx.Service.EnableAsync();

        Assert.Equal(ReminderEnableResult.Ok, result);
        Assert.True(ctx.Service.Enabled);
        Assert.Equal("1", await ctx.Preferences.GetAsync("reminders-local-enabled"));

        var settingsCall = Assert.Single(ctx.Js.Calls, call => call.Identifier == "myPlantsReminders.saveSettings");
        var settings = Assert.IsType<Dictionary<string, object?>>(settingsCall.Args[0]);
        Assert.Equal(true, settings["enabled"]);
        Assert.True(settings.ContainsKey("lastNotifiedOn"), "réactiver doit remettre à zéro le dernier rappel envoyé");
        Assert.Null(settings["lastNotifiedOn"]);

        Assert.Equal(1, ctx.Js.CountOf("myPlantsReminders.saveDue"));
    }

    [Fact]
    public async Task Disabling_still_turns_the_setting_off_if_JavaScript_fails()
    {
        var ctx = new Context();
        ctx.ReturnFromEnable("ok");
        await ctx.Service.EnableAsync();
        ctx.Throw("myPlantsReminders.disable");

        await ctx.Service.DisableAsync();

        Assert.False(ctx.Service.Enabled);
        Assert.Equal("0", await ctx.Preferences.GetAsync("reminders-local-enabled"));
    }

    // ------------------------------------------------------------------ instantané des dates

    [Fact]
    public async Task The_snapshot_is_not_written_while_reminders_are_disabled()
    {
        var ctx = new Context();

        await ctx.Service.RefreshSnapshotAsync([new Plant { Name = "A" }]);

        Assert.Equal(0, ctx.Js.CountOf("myPlantsReminders.saveDue"));
    }

    [Fact]
    public async Task The_snapshot_carries_the_profile_and_one_date_per_plant()
    {
        var ctx = new Context();
        ctx.ReturnFromEnable("ok");
        await ctx.Service.EnableAsync();
        var plants = new[]
        {
            new Plant { Name = "A", WateringInterval = 7, LastWatered = DateTime.Today.AddDays(-7) },
            new Plant { Name = "B", WateringInterval = 3, LastWatered = DateTime.Today }
        };

        await ctx.Service.RefreshSnapshotAsync(plants);

        var call = ctx.Js.Calls.Last(entry => entry.Identifier == "myPlantsReminders.saveDue");
        Assert.Equal("account:user-1", call.Args[0]);
        var dates = Assert.IsAssignableFrom<IReadOnlyList<string>>(call.Args[1]);
        Assert.Equal(2, dates.Count);
        Assert.Equal(DateTime.Today.ToString("yyyy-MM-dd"), dates[0].CompareTo(dates[1]) <= 0 ? dates[0] : dates[1]);
    }

    [Fact]
    public async Task A_storage_error_while_saving_the_snapshot_is_swallowed()
    {
        var ctx = new Context();
        ctx.ReturnFromEnable("ok");
        await ctx.Service.EnableAsync();
        ctx.Throw("myPlantsReminders.saveDue");

        await ctx.Service.RefreshSnapshotAsync([new Plant { Name = "A" }]);
    }

    // ------------------------------------------------------------------ état et test

    [Fact]
    public async Task Status_is_unsupported_and_denied_when_JavaScript_fails()
    {
        var ctx = new Context();
        ctx.Throw("myPlantsReminders.getStatus");

        var status = await ctx.Service.GetStatusAsync();

        Assert.False(status.Supported);
        Assert.Equal("denied", status.Permission);
    }

    [Fact]
    public async Task The_test_notification_reports_the_JavaScript_result_or_failed()
    {
        var ctx = new Context();
        ctx.Js.Handlers["myPlantsReminders.test"] = _ => "ok";
        Assert.Equal("ok", await ctx.Service.SendTestAsync());

        ctx.Throw("myPlantsReminders.test");
        Assert.Equal("failed", await ctx.Service.SendTestAsync());
    }
}
