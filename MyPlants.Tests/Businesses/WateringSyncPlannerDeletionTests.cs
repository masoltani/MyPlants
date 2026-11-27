using MyPlants.Businesses;
using MyPlants.Models;

namespace MyPlants.Tests.Businesses;

// D3 : un arrosage supprimé (DeletedAt renseigné) se propage dans les deux sens ; la suppression l'emporte toujours.
public class WateringSyncPlannerDeletionTests
{
    private static readonly DateTime Deleted = new(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);

    private static HashSet<Guid> Plants(Guid plantId) => [plantId];

    [Fact]
    public void A_watering_deleted_here_and_still_active_in_the_cloud_is_pushed()
    {
        var plantId = Guid.NewGuid();
        var local = new Watering { PlantId = plantId, IsSynced = false, DeletedAt = Deleted };
        var cloud = new Watering { Id = local.Id, PlantId = plantId, IsSynced = true };

        var plan = WateringSyncPlanner.Plan([local], [cloud], Plants(plantId));

        Assert.Same(local, Assert.Single(plan.ToPush));
        Assert.Empty(plan.ToPull);
        Assert.Empty(plan.ToMarkSynced);
    }

    [Fact]
    public void A_watering_deleted_before_it_was_ever_sent_is_simply_marked_synced()
    {
        var plantId = Guid.NewGuid();
        var local = new Watering { PlantId = plantId, IsSynced = false, DeletedAt = Deleted };

        var plan = WateringSyncPlanner.Plan([local], [], Plants(plantId));

        Assert.Empty(plan.ToPush);
        Assert.Same(local, Assert.Single(plan.ToMarkSynced));
    }

    [Fact]
    public void A_watering_deleted_on_both_sides_is_marked_synced_and_not_pushed()
    {
        var plantId = Guid.NewGuid();
        var local = new Watering { PlantId = plantId, IsSynced = false, DeletedAt = Deleted };
        var cloud = new Watering { Id = local.Id, PlantId = plantId, DeletedAt = Deleted };

        var plan = WateringSyncPlanner.Plan([local], [cloud], Plants(plantId));

        Assert.Empty(plan.ToPush);
        Assert.Empty(plan.ToPull);
        Assert.Same(local, Assert.Single(plan.ToMarkSynced));
    }

    [Fact]
    public void A_deletion_made_in_the_cloud_is_pulled_over_a_synced_active_watering()
    {
        var plantId = Guid.NewGuid();
        var local = new Watering { PlantId = plantId, IsSynced = true };
        var cloud = new Watering { Id = local.Id, PlantId = plantId, DeletedAt = Deleted };

        var plan = WateringSyncPlanner.Plan([local], [cloud], Plants(plantId));

        Assert.Same(cloud, Assert.Single(plan.ToPull));
        Assert.Empty(plan.ToPush);
    }

    [Fact]
    public void A_cloud_deletion_wins_over_a_local_watering_that_was_never_marked_synced()
    {
        var plantId = Guid.NewGuid();
        var local = new Watering { PlantId = plantId, IsSynced = false };
        var cloud = new Watering { Id = local.Id, PlantId = plantId, DeletedAt = Deleted };

        var plan = WateringSyncPlanner.Plan([local], [cloud], Plants(plantId));

        Assert.Same(cloud, Assert.Single(plan.ToPull));
        Assert.Empty(plan.ToPush);
        Assert.Empty(plan.ToMarkSynced);
    }

    [Fact]
    public void A_deleted_cloud_watering_unknown_here_is_not_pulled()
    {
        var plantId = Guid.NewGuid();
        var cloud = new Watering { PlantId = plantId, DeletedAt = Deleted };

        var plan = WateringSyncPlanner.Plan([], [cloud], Plants(plantId));

        Assert.Empty(plan.ToPull);
    }

    [Fact]
    public void An_active_cloud_watering_unknown_here_is_still_pulled()
    {
        var plantId = Guid.NewGuid();
        var cloud = new Watering { PlantId = plantId };

        var plan = WateringSyncPlanner.Plan([], [cloud], Plants(plantId));

        Assert.Same(cloud, Assert.Single(plan.ToPull));
    }

    [Fact]
    public void An_already_deleted_local_watering_is_not_pulled_again()
    {
        var plantId = Guid.NewGuid();
        var local = new Watering { PlantId = plantId, IsSynced = true, DeletedAt = Deleted };
        var cloud = new Watering { Id = local.Id, PlantId = plantId, DeletedAt = Deleted };

        var plan = WateringSyncPlanner.Plan([local], [cloud], Plants(plantId));

        Assert.Empty(plan.ToPull);
    }
}
