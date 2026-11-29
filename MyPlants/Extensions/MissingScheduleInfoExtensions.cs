using MyPlants.Businesses;
using MyPlants.Resources;

namespace MyPlants.Extensions;

public static class MissingScheduleInfoExtensions
{
    /// <summary>Message affiché à l'utilisateur ; vide quand rien ne manque.</summary>
    public static string ToText(this MissingScheduleInfo info) => info switch
    {
        MissingScheduleInfo.WateringInterval => SharedResource.Schedule_Missing_Interval,
        MissingScheduleInfo.FirstWatering => SharedResource.Schedule_Missing_FirstWatering,
        _ => string.Empty
    };
}
