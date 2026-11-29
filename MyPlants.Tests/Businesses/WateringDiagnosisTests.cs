using MyPlants.Businesses;
using MyPlants.Models;

namespace MyPlants.Tests.Businesses;

// E4 : le diagnostic doit coïncider exactement avec les cas où GetDaysUntilWatering ne renvoie rien.
public class WateringDiagnosisTests
{
    private static readonly DateTime Today = new(2026, 11, 28);

    [Fact]
    public void Without_an_interval_the_interval_is_missing()
    {
        var plant = new Plant { LastWatered = Today };

        Assert.Equal(MissingScheduleInfo.WateringInterval, WateringDiagnosis.Diagnose(plant));
    }

    [Fact]
    public void Without_interval_nor_start_the_interval_is_reported_first()
    {
        Assert.Equal(MissingScheduleInfo.WateringInterval, WateringDiagnosis.Diagnose(new Plant()));
    }

    [Fact]
    public void With_an_interval_but_no_watering_nor_planting_date_a_first_watering_is_missing()
    {
        var plant = new Plant { WateringInterval = 7 };

        Assert.Equal(MissingScheduleInfo.FirstWatering, WateringDiagnosis.Diagnose(plant));
    }

    [Fact]
    public void A_planting_date_or_a_last_watering_is_enough()
    {
        Assert.Equal(MissingScheduleInfo.None, WateringDiagnosis.Diagnose(new Plant { WateringInterval = 7, DatePlanted = Today }));
        Assert.Equal(MissingScheduleInfo.None, WateringDiagnosis.Diagnose(new Plant { WateringInterval = 7, LastWatered = Today }));
    }

    [Fact]
    public void An_archived_plant_has_nothing_to_complete()
    {
        Assert.Equal(MissingScheduleInfo.None, WateringDiagnosis.Diagnose(new Plant { IsArchived = true }));
    }

    public static TheoryData<Plant> Plants() => new()
    {
        new Plant(),
        new Plant { WateringInterval = 7 },
        new Plant { LastWatered = Today },
        new Plant { DatePlanted = Today },
        new Plant { WateringInterval = 7, DatePlanted = Today },
        new Plant { WateringInterval = 7, LastWatered = Today },
        new Plant { IsArchived = true, WateringInterval = 7, LastWatered = Today }
    };

    [Theory]
    [MemberData(nameof(Plants))]
    public void The_diagnosis_matches_the_cases_without_due_date(Plant plant)
    {
        var hasNoDueDate = PlantSorter.GetDaysUntilWatering(plant, Today) is null;
        var needsCompletion = WateringDiagnosis.Diagnose(plant) != MissingScheduleInfo.None;

        // Seule différence voulue : une plante archivée n'a pas d'échéance mais n'a rien à compléter.
        Assert.Equal(hasNoDueDate && !plant.IsArchived, needsCompletion);
    }
}
