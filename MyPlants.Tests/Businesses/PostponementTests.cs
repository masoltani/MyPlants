using MyPlants.Businesses;
using MyPlants.Models;

namespace MyPlants.Tests.Businesses;

// E3 : le report repousse l'échéance affichée, sans toucher à l'historique.
public class PostponementTests
{
    private static readonly DateTime Today = new(2026, 11, 28);

    private static Plant PlantDueSince(int daysAgo) => new()
    {
        Name = "Monstera",
        WateringInterval = 7,
        LastWatered = Today.AddDays(-7 - daysAgo)
    };

    [Fact]
    public void A_plant_due_today_is_due_in_two_days_when_postponed_by_two()
    {
        var plant = PlantDueSince(0);
        plant.PostponedUntil = Today.AddDays(2);

        Assert.Equal(2, PlantSorter.GetDaysUntilWatering(plant, Today));
    }

    [Fact]
    public void An_overdue_plant_postponed_is_no_longer_overdue()
    {
        var plant = PlantDueSince(5);
        plant.PostponedUntil = Today.AddDays(1);

        Assert.Equal(1, PlantSorter.GetDaysUntilWatering(plant, Today));
    }

    [Fact]
    public void The_postponement_expires_by_itself_and_the_plant_is_due_again()
    {
        var plant = PlantDueSince(0);
        plant.PostponedUntil = Today.AddDays(2);

        Assert.Equal(0, PlantSorter.GetDaysUntilWatering(plant, Today.AddDays(2)));
        Assert.Equal(-1, PlantSorter.GetDaysUntilWatering(plant, Today.AddDays(3)));
    }

    [Fact]
    public void A_postponement_never_brings_the_due_date_forward()
    {
        var plant = new Plant { WateringInterval = 7, LastWatered = Today, PostponedUntil = Today.AddDays(1) };

        Assert.Equal(7, PlantSorter.GetDaysUntilWatering(plant, Today));
    }

    [Fact]
    public void The_postponement_is_counted_by_the_badge_and_the_reminders()
    {
        var plant = PlantDueSince(0);
        plant.PostponedUntil = Today.AddDays(3);

        Assert.Equal([Today.AddDays(3).ToString("yyyy-MM-dd")], ReminderSnapshot.BuildDates([plant], Today));
    }

    [Fact]
    public void Merge_keeps_the_local_postponement_when_the_cloud_has_none_and_no_watering_happened()
    {
        var last = Today.AddDays(-7);
        var cloud = new Plant { LastWatered = last };
        var local = new Plant { LastWatered = last, PostponedUntil = Today.AddDays(2) };

        PostponementMerge.KeepLocalWhenCloudHasNone(cloud, local);

        Assert.Equal(Today.AddDays(2), cloud.PostponedUntil);
    }

    [Fact]
    public void Merge_drops_the_local_postponement_when_the_plant_was_watered_elsewhere()
    {
        var cloud = new Plant { LastWatered = Today };
        var local = new Plant { LastWatered = Today.AddDays(-7), PostponedUntil = Today.AddDays(2) };

        PostponementMerge.KeepLocalWhenCloudHasNone(cloud, local);

        Assert.Null(cloud.PostponedUntil);
    }

    [Fact]
    public void Merge_never_overwrites_a_postponement_coming_from_the_cloud()
    {
        var last = Today.AddDays(-7);
        var cloud = new Plant { LastWatered = last, PostponedUntil = Today.AddDays(3) };
        var local = new Plant { LastWatered = last, PostponedUntil = Today.AddDays(1) };

        PostponementMerge.KeepLocalWhenCloudHasNone(cloud, local);

        Assert.Equal(Today.AddDays(3), cloud.PostponedUntil);
    }

    [Fact]
    public void Merge_does_nothing_for_a_plant_unknown_locally()
    {
        var cloud = new Plant { LastWatered = Today };

        PostponementMerge.KeepLocalWhenCloudHasNone(cloud, null);

        Assert.Null(cloud.PostponedUntil);
    }
}
