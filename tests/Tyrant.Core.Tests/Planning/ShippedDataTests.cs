using Tyrant.Core.Models;
using Tyrant.Core.Planning;
using Tyrant.Core.Storage;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Planning;

/// <summary>Checks the plans and customers that ship with the app, so a typo in a data file fails the build.</summary>
public class ShippedDataTests
{
    private static IReadOnlyList<LoadedPlan> Plans() => new PlanLoader(ShippedPath("plans")).LoadAll();

    [Fact]
    public void Every_shipped_plan_is_valid()
    {
        var plans = Plans();
        Assert.True(plans.Count >= 2, "Expected at least two shipped plans.");
        foreach (var plan in plans)
            Assert.True(plan.IsAvailable, $"{plan.FileName}: " + string.Join(" | ", plan.Issues.Select(i => i.Message)));
    }

    [Fact]
    public void The_full_plan_has_six_groups_of_four_steps_and_every_action_type()
    {
        var full = Plans().Single(p => p.Id == "full-environment").Plan!;

        var groups = GroupBuilder.Build(full.Steps, s => s.Group, s => s.Sequence);
        Assert.Equal(6, groups.Count);
        Assert.All(groups, g => Assert.Equal(4, g.Items.Count));
        Assert.Equal(Enum.GetValues<ActionType>().OrderBy(x => x), full.Steps.Select(s => s.ActionType).Distinct().OrderBy(x => x));
        Assert.Contains(full.Steps, s => s.Requirement == Requirement.Optional);
        Assert.Contains(full.Steps, s => s.Requirement == Requirement.Mandatory);
    }

    [Fact]
    public void The_full_plan_has_a_scripted_failure_on_a_mandatory_step_and_on_an_optional_step()
    {
        var full = Plans().Single(p => p.Id == "full-environment").Plan!;
        var failing = full.Steps.Where(s => s.Params.ContainsKey("failOnAttempts")).ToList();

        Assert.Contains(failing, s => s.Requirement == Requirement.Mandatory);
        Assert.Contains(failing, s => s.Requirement == Requirement.Optional);
    }

    [Fact]
    public void Some_step_depends_on_a_step_in_a_different_group()
    {
        var full = Plans().Single(p => p.Id == "full-environment").Plan!;
        var groupOf = full.Steps.ToDictionary(s => s.Sequence, s => s.Group);

        Assert.Contains(full.Steps, s => s.Prerequisites.Any(p => groupOf[p] != s.Group));
    }

    [Fact]
    public void Shipped_customers_have_at_least_three_customers_each_with_at_least_three_environments_and_loading_does_not_change_the_file()
    {
        var path = ShippedPath("customers.json");
        var before = File.ReadAllBytes(path);

        var result = new CustomerStore(path).Load();

        Assert.Empty(result.Notices);
        Assert.True(result.Customers.Count >= 3);
        Assert.All(result.Customers, c => Assert.True(c.Environments.Count >= 3, $"{c.Name} has {c.Environments.Count} environments"));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".bad"));
    }
}
