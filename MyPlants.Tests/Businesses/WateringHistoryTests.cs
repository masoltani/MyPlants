using MyPlants.Businesses;
using MyPlants.Models;

namespace MyPlants.Tests.Businesses;

public class WateringHistoryTests
{
    private static readonly DateTime D1 = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Local);
    private static readonly DateTime D2 = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Local);

    [Fact]
    public void LatestDate_is_null_without_any_watering()
    {
        Assert.Null(WateringHistory.LatestDate([]));
    }

    [Fact]
    public void LatestDate_is_the_most_recent_watering_whatever_the_order()
    {
        var waterings = new[] { new Watering { Date = D2 }, new Watering { Date = D1 } };

        Assert.Equal(D2, WateringHistory.LatestDate(waterings));
    }

    [Fact]
    public void LatestDate_ignores_deleted_waterings()
    {
        var waterings = new[]
        {
            new Watering { Date = D1 },
            new Watering { Date = D2, DeletedAt = DateTime.UtcNow }
        };

        Assert.Equal(D1, WateringHistory.LatestDate(waterings));
    }

    [Fact]
    public void LatestDate_is_null_when_every_watering_is_deleted()
    {
        Assert.Null(WateringHistory.LatestDate([new Watering { Date = D1, DeletedAt = DateTime.UtcNow }]));
    }

    [Fact]
    public void PlantBusiness_exposes_the_same_calculation()
    {
        var business = new PlantBusiness();

        Assert.Equal(D2, business.GetLastWateringDate([new Watering { Date = D1 }, new Watering { Date = D2 }]));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void IsSameInstant_handles_missing_values(bool firstSet, bool secondSet, bool expected)
    {
        DateTime? first = firstSet ? D1 : null;
        DateTime? second = secondSet ? D1 : null;

        Assert.Equal(expected, WateringHistory.IsSameInstant(first, second));
    }

    [Fact]
    public void IsSameInstant_is_true_for_the_same_instant_in_two_time_zones()
    {
        Assert.True(WateringHistory.IsSameInstant(D1, D1.ToUniversalTime()));
    }

    [Fact]
    public void IsSameInstant_is_false_for_different_days()
    {
        Assert.False(WateringHistory.IsSameInstant(D1, D2));
    }

    [Fact]
    public void Two_missing_values_are_the_same()
    {
        Assert.True(WateringHistory.IsSameInstant(null, null));
    }
}
