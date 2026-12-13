using Tyrant.Core.Engine;
using Tyrant.Core.Models;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Engine;

public class SchedulerTests
{
    private static Dictionary<int, StepStatus> States(params (int Seq, StepStatus Status)[] items) =>
        items.ToDictionary(i => i.Seq, i => i.Status);

    [Fact]
    public void Steps_with_no_prerequisites_are_all_ready_at_the_start()
    {
        var steps = new[] { S(1), S(2), S(3, prereqs: 1) };
        var result = Scheduler.Evaluate(steps, States((1, StepStatus.Waiting), (2, StepStatus.Waiting), (3, StepStatus.Waiting)));

        Assert.Equal(new[] { 1, 2 }, result.Ready.Select(s => s.Sequence).OrderBy(x => x));
        Assert.Equal(new[] { 1 }, result.BlockedBy[3]);
        Assert.False(result.IsFinished);
    }

    [Fact]
    public void A_step_is_ready_only_when_every_prerequisite_is_completed()
    {
        var steps = new[] { S(1), S(2), S(3, prereqs: new[] { 1, 2 }) };

        var partly = Scheduler.Evaluate(steps, States((1, StepStatus.Completed), (2, StepStatus.Running), (3, StepStatus.Waiting)));
        Assert.DoesNotContain(partly.Ready, s => s.Sequence == 3);
        Assert.Equal(new[] { 2 }, partly.BlockedBy[3]);

        var all = Scheduler.Evaluate(steps, States((1, StepStatus.Completed), (2, StepStatus.Completed), (3, StepStatus.Waiting)));
        Assert.Equal(new[] { 3 }, all.Ready.Select(s => s.Sequence));
    }

    [Fact]
    public void A_skipped_prerequisite_satisfies_its_dependents()
    {
        var steps = new[] { S(1, Requirement.Optional), S(2, prereqs: 1) };
        var result = Scheduler.Evaluate(steps, States((1, StepStatus.Skipped), (2, StepStatus.Waiting)));
        Assert.Equal(new[] { 2 }, result.Ready.Select(s => s.Sequence));
    }

    [Fact]
    public void A_failed_step_blocks_its_dependents_but_not_unrelated_steps()
    {
        var steps = new[] { S(1), S(2, prereqs: 1), S(3) };
        var result = Scheduler.Evaluate(steps, States((1, StepStatus.Failed), (2, StepStatus.Waiting), (3, StepStatus.Waiting)));

        Assert.Equal(new[] { 3 }, result.Ready.Select(s => s.Sequence));
        Assert.Equal(new[] { 1 }, result.BlockedBy[2]);
        Assert.True(result.NeedsAttention);
    }

    [Theory]
    [InlineData(StepStatus.Running)]
    [InlineData(StepStatus.AwaitingApproval)]
    [InlineData(StepStatus.Waiting)]
    public void A_prerequisite_that_is_not_finished_keeps_dependents_blocked(StepStatus prerequisiteStatus)
    {
        var steps = new[] { S(1), S(2, prereqs: 1) };
        var result = Scheduler.Evaluate(steps, States((1, prerequisiteStatus), (2, StepStatus.Waiting)));
        Assert.DoesNotContain(result.Ready, s => s.Sequence == 2);
    }

    [Fact]
    public void Group_headings_never_change_what_is_ready()
    {
        var sameGroup = new[] { S(1, group: "A"), S(2, group: "A", prereqs: 1), S(3, group: "A") };
        var mixedGroups = new[] { S(1, group: "A"), S(2, group: "B", prereqs: 1), S(3, group: "C") };
        var state = States((1, StepStatus.Waiting), (2, StepStatus.Waiting), (3, StepStatus.Waiting));

        var a = Scheduler.Evaluate(sameGroup, state);
        var b = Scheduler.Evaluate(mixedGroups, state);

        Assert.Equal(a.Ready.Select(s => s.Sequence), b.Ready.Select(s => s.Sequence));
        Assert.Equal(a.BlockedBy.Keys, b.BlockedBy.Keys);
    }

    [Fact]
    public void A_step_can_depend_on_a_step_in_another_group()
    {
        var steps = new[] { S(1, group: "Network"), S(2, group: "Data", prereqs: 1) };
        var result = Scheduler.Evaluate(steps, States((1, StepStatus.Completed), (2, StepStatus.Waiting)));
        Assert.Equal(new[] { 2 }, result.Ready.Select(s => s.Sequence));
    }

    [Fact]
    public void The_run_is_finished_when_every_step_is_completed_or_an_optional_one_is_skipped()
    {
        var steps = new[] { S(1), S(2, Requirement.Optional), S(3) };

        var done = Scheduler.Evaluate(steps, States((1, StepStatus.Completed), (2, StepStatus.Skipped), (3, StepStatus.Completed)));
        Assert.True(done.IsFinished);

        var notYet = Scheduler.Evaluate(steps, States((1, StepStatus.Completed), (2, StepStatus.Skipped), (3, StepStatus.Running)));
        Assert.False(notYet.IsFinished);
    }

    [Fact]
    public void Needs_attention_when_a_step_awaits_approval()
    {
        var steps = new[] { S(1) };
        Assert.True(Scheduler.Evaluate(steps, States((1, StepStatus.AwaitingApproval))).NeedsAttention);
        Assert.False(Scheduler.Evaluate(steps, States((1, StepStatus.Running))).NeedsAttention);
    }
}
