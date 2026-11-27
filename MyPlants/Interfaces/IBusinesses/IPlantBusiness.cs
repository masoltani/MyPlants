using MyPlants.Models;

namespace MyPlants.Interfaces.IBusinesses;

public interface IPlantBusiness
{
    void SetLastWateringDate(Plant plant, DateTime date);

    /// <summary>Date du dernier arrosage d'après l'historique (arrosages supprimés ignorés) ; null s'il n'y en a plus.</summary>
    DateTime? GetLastWateringDate(IEnumerable<Watering> waterings);
}
