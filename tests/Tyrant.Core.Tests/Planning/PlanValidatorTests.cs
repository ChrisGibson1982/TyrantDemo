using Tyrant.Core.Planning;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Planning;

public class PlanValidatorTests
{
    private static LoadedPlan Load(string fixture) => PlanLoader.ParseFile(FixturePath(fixture));

    private static string AllIssues(LoadedPlan plan) => string.Join(" | ", plan.Issues.Select(i => i.Message));

    [Fact]
    public void A_valid_plan_is_available()
    {
        var plan = Load("valid-minimal.json");
        Assert.True(plan.IsAvailable, AllIssues(plan));
        Assert.Equal(3, plan.StepCount);
        Assert.Equal("valid-minimal", plan.Id);
        Assert.Equal(2, plan.GroupCount);
    }

    [Fact]
    public void Malformed_json_is_reported_not_thrown()
    {
        var plan = Load("malformed.json");
        Assert.False(plan.IsAvailable);
        Assert.Contains("not valid plan JSON", AllIssues(plan));
    }

    [Theory]
    [InlineData("missing-group.json", "missing a group heading")]
    [InlineData("missing-name.json", "missing a name")]
    [InlineData("unknown-action.json", "unknown action type 'teleport'")]
    [InlineData("unknown-requirement.json", "unknown requirement 'sometimes'")]
    [InlineData("duplicate-sequence.json", "Sequence number 1 is used by 2 steps")]
    [InlineData("missing-prerequisite.json", "needs step 9, which does not exist")]
    [InlineData("self-reference.json", "lists itself as a prerequisite")]
    [InlineData("cycle.json", "depend on each other in a loop")]
    [InlineData("empty-steps.json", "has no steps")]
    [InlineData("missing-prerequisites-list.json", "missing its prerequisites list")]
    public void Each_kind_of_problem_gives_a_readable_issue(string fixture, string expectedText)
    {
        var plan = Load(fixture);
        Assert.False(plan.IsAvailable);
        Assert.Contains(expectedText, AllIssues(plan));
    }

    [Fact]
    public void The_cycle_issue_names_the_steps_involved_and_not_unrelated_ones()
    {
        var text = AllIssues(Load("cycle.json"));
        Assert.Contains("1, 2, 3", text);
        Assert.DoesNotContain("4", text.Split(':').Last());
    }

    [Fact]
    public void Issues_name_the_step()
    {
        Assert.Contains("Step 1", AllIssues(Load("unknown-action.json")));
    }

    [Fact]
    public void Group_headings_that_differ_only_by_case_or_spacing_are_one_group()
    {
        var plan = Load("heading-variants.json");
        Assert.True(plan.IsAvailable, AllIssues(plan));
        Assert.Equal(2, plan.GroupCount);
        Assert.Equal(new[] { "Setup", "Setup", "Setup", "Deploy" }, plan.Plan!.Steps.Select(s => s.Group));
    }

    [Fact]
    public void One_bad_plan_never_stops_other_plans_loading()
    {
        using var dir = new TempDir();
        File.Copy(FixturePath("valid-minimal.json"), dir.File("good.json"));
        File.Copy(FixturePath("malformed.json"), dir.File("bad.json"));
        File.Copy(FixturePath("cycle.json"), dir.File("loop.json"));

        var plans = new PlanLoader(dir.Path).LoadAll();

        Assert.Equal(3, plans.Count);
        Assert.Single(plans, p => p.IsAvailable);
        Assert.Equal("good", plans.Single(p => p.IsAvailable).Id);
    }

    [Fact]
    public void A_missing_plans_folder_gives_no_plans()
    {
        Assert.Empty(new PlanLoader(Path.Combine(Path.GetTempPath(), "tyrant-does-not-exist-" + Guid.NewGuid())).LoadAll());
    }

    [Fact]
    public void Two_files_with_the_same_plan_id_make_the_second_unavailable()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("a.json"), File.ReadAllText(FixturePath("valid-minimal.json")).Replace("\"name\"", "\"id\": \"same\", \"name\"", StringComparison.Ordinal));
        File.WriteAllText(dir.File("b.json"), File.ReadAllText(FixturePath("valid-minimal.json")).Replace("\"name\"", "\"id\": \"same\", \"name\"", StringComparison.Ordinal));

        var plans = new PlanLoader(dir.Path).LoadAll();

        Assert.True(plans[0].IsAvailable, AllIssues(plans[0]));
        Assert.False(plans[1].IsAvailable);
        Assert.Contains("already used", AllIssues(plans[1]));
    }
}
