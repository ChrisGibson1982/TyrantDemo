using Tyrant.Core.Engine;
using Tyrant.Core.Engine.Actions;
using Tyrant.Core.Models;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Engine;

public class RunCoordinatorTests
{
    private static RunCoordinator Coordinator(ActionSimulatorRegistry registry, MemoryHistory? history = null) =>
        new(registry, Instant, TimeProvider.System, history ?? new MemoryHistory());

    /// <summary>A simulator that holds every step until released.</summary>
    private static (ActionSimulatorRegistry Registry, TaskCompletionSource Release) Gated()
    {
        var release = new TaskCompletionSource();
        var registry = RegistryOf(async ctx =>
        {
            await release.Task.WaitAsync(ctx.Cancellation);
            return ActionOutcome.Success();
        });
        return (registry, release);
    }

    [Fact]
    public async Task Three_customers_on_two_plans_run_at_once_and_independently()
    {
        var (registry, release) = Gated();
        var history = new MemoryHistory();
        var coordinator = Coordinator(registry, history);
        var plan1 = P(S(1), S(2, prereqs: 1));
        var plan2 = P(S(1), S(2));

        var results = coordinator.StartMany(new[]
        {
            Req(plan1, "c1"),
            Req(plan2, "c2"),
            Req(plan2, "c3"),
        });

        Assert.All(results, r => Assert.True(r.Accepted, r.Error));
        Assert.Equal(3, coordinator.ActiveRuns().Count);
        await Eventually(() => coordinator.ActiveRuns().All(r => r.Steps.Any(s => s.Status == StepStatus.Running)));

        release.SetResult();
        await Eventually(() => history.Saved.Count == 3);

        Assert.Empty(coordinator.ActiveRuns());
        Assert.All(history.Saved, r => Assert.Equal(RunOutcome.Completed, r.Outcome));
        Assert.Equal(new[] { "c1", "c2", "c3" }, history.Saved.Select(r => r.CustomerId).OrderBy(x => x));
    }

    [Fact]
    public void Starting_a_second_run_for_the_same_environment_is_refused()
    {
        var (registry, release) = Gated();
        var coordinator = Coordinator(registry);
        var plan = P(S(1));

        var first = coordinator.Start(Req(plan, "c1", "prod"));
        var second = coordinator.Start(Req(plan, "c1", "prod"));

        Assert.True(first.Accepted);
        Assert.False(second.Accepted);
        Assert.Contains("already has an active deployment", second.Error);
        release.SetResult();
    }

    [Fact]
    public void Different_environments_of_the_same_customer_can_run_together()
    {
        var (registry, release) = Gated();
        var coordinator = Coordinator(registry);
        var plan = P(S(1));

        var results = coordinator.StartMany(new[] { Req(plan, "c1", "prod"), Req(plan, "c1", "staging") });

        Assert.All(results, r => Assert.True(r.Accepted, r.Error));
        Assert.Equal(2, coordinator.ActiveRuns().Count);
        release.SetResult();
    }

    [Fact]
    public async Task The_environment_is_free_again_after_its_run_finishes()
    {
        var coordinator = Coordinator(InstantSuccess());
        var plan = P(S(1));

        Assert.True(coordinator.Start(Req(plan)).Accepted);
        await Eventually(() => coordinator.ActiveRuns().Count == 0);

        Assert.True(coordinator.Start(Req(plan)).Accepted);
    }

    [Fact]
    public void A_plan_with_no_steps_cannot_be_started()
    {
        var coordinator = Coordinator(InstantSuccess());
        var result = coordinator.Start(Req(P()));
        Assert.False(result.Accepted);
        Assert.Contains("no steps", result.Error);
    }

    [Fact]
    public async Task A_failure_or_abort_in_one_run_does_not_touch_another_run()
    {
        var failing = P(S(1).With(paramsJson: "{\"failOnAttempts\":[1,2,3]}"));
        var healthy = P(S(1), S(2, prereqs: 1));
        var registry = new ActionSimulatorRegistry();
        var history = new MemoryHistory();
        var coordinator = Coordinator(registry, history);

        var a = coordinator.Start(Req(failing, "a")).Run!;
        var b = coordinator.Start(Req(healthy, "b")).Run!;

        await Eventually(() => Status(a, 1) == StepStatus.Failed);
        await Eventually(() => b.Outcome == RunOutcome.Completed);

        Assert.Equal(RunOutcome.Running, a.Outcome);
        Assert.True(coordinator.Abort(a.Id).Ok);
        await Eventually(() => a.Outcome == RunOutcome.Aborted);
        Assert.Equal(RunOutcome.Completed, b.Outcome);
        await Eventually(() => history.Saved.Count == 2);
    }

    [Fact]
    public async Task Approving_in_one_run_does_not_affect_another_run()
    {
        var plan = P(S(1).With(ActionType.Manual), S(2, prereqs: 1));
        var registry = new ActionSimulatorRegistry();
        var coordinator = Coordinator(registry);

        var a = coordinator.Start(Req(plan, "a")).Run!;
        var b = coordinator.Start(Req(plan, "b")).Run!;
        await Eventually(() => Status(a, 1) == StepStatus.AwaitingApproval && Status(b, 1) == StepStatus.AwaitingApproval);

        Assert.Equal(2, coordinator.PendingApprovals().Count);
        Assert.True(coordinator.Approve(a.Id, 1).Ok);
        await Eventually(() => a.Outcome == RunOutcome.Completed);

        Assert.Equal(StepStatus.AwaitingApproval, Status(b, 1));
        Assert.Single(coordinator.PendingApprovals());
        Assert.Equal(b.Id, coordinator.PendingApprovals()[0].Run.Id);
        coordinator.Abort(b.Id);
    }

    [Fact]
    public async Task Interrupting_all_saves_active_runs_as_interrupted()
    {
        var (registry, _) = Gated();
        var history = new MemoryHistory();
        var coordinator = Coordinator(registry, history);
        var run = coordinator.Start(Req(P(S(1)))).Run!;
        await Eventually(() => Status(run, 1) == StepStatus.Running);

        coordinator.InterruptAll();

        await Eventually(() => history.Saved.Count == 1);
        Assert.Equal(RunOutcome.Interrupted, history.Saved.Single().Outcome);
        Assert.Empty(coordinator.ActiveRuns());
    }

    [Fact]
    public async Task A_finished_run_can_still_be_found_by_id()
    {
        var coordinator = Coordinator(InstantSuccess());
        var run = coordinator.Start(Req(P(S(1)))).Run!;
        await Eventually(() => coordinator.ActiveRuns().Count == 0);

        Assert.Same(run, coordinator.FindRun(run.Id));
        Assert.Null(coordinator.FindRun("nope"));
    }

    [Fact]
    public void Commands_for_an_unknown_run_are_refused()
    {
        var coordinator = Coordinator(InstantSuccess());
        Assert.False(coordinator.Abort("missing").Ok);
        Assert.False(coordinator.Approve("missing", 1).Ok);
    }
}
