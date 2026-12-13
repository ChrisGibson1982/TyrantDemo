using Tyrant.Core.Models;
using Tyrant.Core.Planning;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Planning;

public class GroupBuilderTests
{
    private static IReadOnlyList<StepGroup<Step>> Build(params Step[] steps) =>
        GroupBuilder.Build(steps, s => s.Group, s => s.Sequence);

    [Fact]
    public void Groups_are_ordered_by_their_earliest_sequence_number()
    {
        var groups = Build(
            S(5, group: "Later"),
            S(1, group: "First"),
            S(3, group: "Middle"),
            S(6, group: "First"));

        Assert.Equal(new[] { "First", "Middle", "Later" }, groups.Select(g => g.Heading));
        Assert.Equal(new[] { 1, 3, 5 }, groups.Select(g => g.Order));
    }

    [Fact]
    public void Steps_within_a_group_are_in_sequence_order()
    {
        var groups = Build(S(4, group: "A"), S(2, group: "A"), S(3, group: "A"));
        Assert.Equal(new[] { 2, 3, 4 }, groups.Single().Items.Select(s => s.Sequence));
    }

    [Fact]
    public void Headings_that_differ_only_by_case_or_spacing_are_merged()
    {
        var groups = Build(S(1, group: "Data and config"), S(2, group: "  data   AND config "), S(3, group: "Other"));

        Assert.Equal(2, groups.Count);
        Assert.Equal("Data and config", groups[0].Heading);
        Assert.Equal(2, groups[0].Items.Count);
    }

    [Fact]
    public void A_group_can_hold_steps_that_are_not_next_to_each_other_in_the_plan()
    {
        var groups = Build(S(1, group: "A"), S(2, group: "B"), S(3, group: "A"));
        Assert.Equal(new[] { 1, 3 }, groups[0].Items.Select(s => s.Sequence));
    }

    [Fact]
    public void Summary_is_waiting_when_nothing_has_started()
    {
        var summary = GroupBuilder.Summarize(new[] { StepStatus.Waiting, StepStatus.Waiting });
        Assert.Equal(GroupStatus.Waiting, summary.Status);
        Assert.Equal(0, summary.Finished);
        Assert.Equal(2, summary.Total);
    }

    [Fact]
    public void Summary_is_running_while_any_step_is_running_or_some_are_done()
    {
        Assert.Equal(GroupStatus.Running, GroupBuilder.Summarize(new[] { StepStatus.Running, StepStatus.Waiting }).Status);
        Assert.Equal(GroupStatus.Running, GroupBuilder.Summarize(new[] { StepStatus.Completed, StepStatus.Waiting }).Status);
    }

    [Theory]
    [InlineData(StepStatus.Failed)]
    [InlineData(StepStatus.AwaitingApproval)]
    public void Summary_needs_attention_when_a_step_failed_or_awaits_approval(StepStatus status)
    {
        var summary = GroupBuilder.Summarize(new[] { StepStatus.Completed, status, StepStatus.Running });
        Assert.Equal(GroupStatus.NeedsAttention, summary.Status);
        Assert.True(summary.NeedsAttention);
    }

    [Fact]
    public void Summary_is_completed_when_every_step_is_completed_or_skipped_and_skips_count_as_finished()
    {
        var summary = GroupBuilder.Summarize(new[] { StepStatus.Completed, StepStatus.Skipped, StepStatus.Completed });
        Assert.Equal(GroupStatus.Completed, summary.Status);
        Assert.Equal(3, summary.Finished);
        Assert.Equal(3, summary.Total);
    }

    [Fact]
    public void An_empty_group_is_not_completed()
    {
        Assert.Equal(GroupStatus.Waiting, GroupBuilder.Summarize(Array.Empty<StepStatus>()).Status);
    }
}
