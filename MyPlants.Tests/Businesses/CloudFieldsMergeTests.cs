using MyPlants.Businesses;
using MyPlants.Models;

namespace MyPlants.Tests.Businesses;

// G1 : une plante reçue du cloud n'efface pas « extérieur » quand le cloud ne connaît pas encore ce champ.
public class CloudFieldsMergeTests
{
    [Fact]
    public void An_unknown_value_in_the_cloud_keeps_the_local_choice()
    {
        var cloud = new Plant { IsOutdoor = null };
        var local = new Plant { IsOutdoor = true };

        CloudFieldsMerge.KeepLocalValuesTheCloudLacks(cloud, local);

        Assert.True(cloud.IsOutdoor);
    }

    [Fact]
    public void A_known_value_in_the_cloud_wins_even_when_it_is_false()
    {
        var cloud = new Plant { IsOutdoor = false };
        var local = new Plant { IsOutdoor = true };

        CloudFieldsMerge.KeepLocalValuesTheCloudLacks(cloud, local);

        Assert.False(cloud.IsOutdoor);
    }

    [Fact]
    public void Nothing_changes_when_neither_side_knows_or_the_plant_is_new_here()
    {
        var cloud = new Plant();

        CloudFieldsMerge.KeepLocalValuesTheCloudLacks(cloud, new Plant());
        CloudFieldsMerge.KeepLocalValuesTheCloudLacks(cloud, null);

        Assert.Null(cloud.IsOutdoor);
    }

    [Fact]
    public void The_postponement_rule_still_applies()
    {
        var last = new DateTime(2026, 11, 20);
        var cloud = new Plant { LastWatered = last };
        var local = new Plant { LastWatered = last, PostponedUntil = new DateTime(2026, 11, 30) };

        CloudFieldsMerge.KeepLocalValuesTheCloudLacks(cloud, local);

        Assert.Equal(new DateTime(2026, 11, 30), cloud.PostponedUntil);
    }

    [Fact]
    public void Existing_plants_have_no_placement_and_count_as_indoor()
    {
        var plant = new Plant();

        Assert.Null(plant.IsOutdoor);
        Assert.False(plant.IsOutdoor == true);
    }
}
