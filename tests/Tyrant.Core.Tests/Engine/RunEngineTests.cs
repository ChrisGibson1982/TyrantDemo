using System.Collections.Concurrent;
using Tyrant.Core.Engine;
using Tyrant.Core.Engine.Actions;
using Tyrant.Core.Models;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Engine;

public class RunEngineTests
{
    private static RunEngine Engine(Plan plan, ActionSimulatorRegistry registry, SimulationOptions? options = null)
    {
        var run = RunFactory.Create(Req(plan), TimeProvider.System);
        return new RunEngine(run, plan, registry, options ?? Instant, TimeProvider.System);
    }

    private static async Task Finish(RunEngine engine) => await engine.Completion.WaitAsync(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task A_plan_runs_to_completion_with_steps_starting_only_after_their_prerequisites()
    {
        var plan = P(S(1), S(2, prereqs: 1), S(3, prereqs: 2), S(4));
        var events = new ConcurrentQueue<string>();
        var registry = RegistryOf(async ctx =>
        {
            events.Enqueue($"start {ctx.Step.Sequence}");
            ctx.Info("working");
            await Task.Delay(20);
            events.Enqueue($"end {ctx.Step.Sequence}");
            return ActionOutcome.Success();
        });

        var engine = Engine(plan, registry);
        engine.Start();
        await Finish(engine);

        var order = events.ToList();
        Assert.Equal(RunOutcome.Completed, engine.Run.Outcome);
        Assert.NotNull(engine.Run.EndedAt);
        Assert.True(order.IndexOf("end 1") < order.IndexOf("start 2"));
        Assert.True(order.IndexOf("end 2") < order.IndexOf("start 3"));
        Assert.All(engine.Run.Steps, s =>
        {
            Assert.Equal(StepStatus.Completed, s.Status);
            Assert.Equal(1, s.Attempts);
            Assert.NotEmpty(s.GetLog());
            Assert.NotNull(s.StartedAt);
            Assert.NotNull(s.EndedAt);
        });
    }

    [Fact]
    public async Task Independent_steps_run_at_the_same_time_and_a_dependent_waits_for_both()
    {
        var gate1 = new TaskCompletionSource();
        var gate2 = new TaskCompletionSource();
        var plan = P(S(1), S(2), S(3, prereqs: new[] { 1, 2 }));
        var registry = RegistryOf(async ctx =>
        {
            if (ctx.Step.Sequence == 1) await gate1.Task;
            if (ctx.Step.Sequence == 2) await gate2.Task;
            return ActionOutcome.Success();
        });

        var engine = Engine(plan, registry);
        engine.Start();

        await Eventually(() => Status(engine.Run, 1) == StepStatus.Running && Status(engine.Run, 2) == StepStatus.Running);
        Assert.Equal(StepStatus.Waiting, Status(engine.Run, 3));

        gate1.SetResult();
        await Eventually(() => Status(engine.Run, 1) == StepStatus.Completed);
        await Task.Delay(50);
        Assert.Equal(StepStatus.Waiting, Status(engine.Run, 3));

        gate2.SetResult();
        await Finish(engine);
        Assert.Equal(RunOutcome.Completed, engine.Run.Outcome);
    }

    [Fact]
    public async Task A_manual_step_waits_for_approval_and_notifies_its_owner_group()
    {
        var plan = P(S(1).With(ActionType.Manual), S(2), S(3, prereqs: 1));
        var registry = new ActionSimulatorRegistry(new Dictionary<ActionType, IActionSimulator>
        {
            [ActionType.Manual] = new ManualActionSimulator(),
            [ActionType.Script] = new FuncSimulator(_ => Task.FromResult(ActionOutcome.Success())),
            [ActionType.Api] = new FuncSimulator(_ => Task.FromResult(ActionOutcome.Success())),
            [ActionType.HealthCheck] = new FuncSimulator(_ => Task.FromResult(ActionOutcome.Success())),
            [ActionType.AiSkill] = new FuncSimulator(_ => Task.FromResult(ActionOutcome.Success())),
        });

        var engine = Engine(plan, registry);
        engine.Start();

        await Eventually(() => Status(engine.Run, 1) == StepStatus.AwaitingApproval);
        await Eventually(() => Status(engine.Run, 2) == StepStatus.Completed);
        Assert.Equal(StepStatus.Waiting, Status(engine.Run, 3));
        Assert.Equal(RunOutcome.Running, engine.Run.Outcome);

        var note = Assert.Single(engine.Run.GetNotifications());
        Assert.Equal("Team", note.OwnerGroup);
        Assert.Equal(1, note.Sequence);
        Assert.False(note.Resolved);

        Assert.True(engine.Approve(1).Ok);
        await Finish(engine);

        Assert.True(engine.Run.GetNotifications().Single().Resolved);
        Assert.Equal(RunOutcome.Completed, engine.Run.Outcome);
        Assert.False(engine.Approve(1).Ok);
    }

    [Fact]
    public async Task A_failed_step_pauses_its_branch_and_retry_succeeds_on_a_later_attempt()
    {
        var plan = P(
            S(1).With(paramsJson: "{\"failOnAttempts\":[1]}"),
            S(2, prereqs: 1),
            S(3));

        var engine = Engine(plan, new ActionSimulatorRegistry());
        engine.Start();

        await Eventually(() => Status(engine.Run, 1) == StepStatus.Failed);
        await Eventually(() => Status(engine.Run, 3) == StepStatus.Completed);
        Assert.Equal(StepStatus.Waiting, Status(engine.Run, 2));
        Assert.Equal(RunOutcome.Running, engine.Run.Outcome);

        Assert.True(engine.Retry(1).Ok);
        await Finish(engine);

        Assert.Equal(2, engine.Run.Steps.Single(s => s.Sequence == 1).Attempts);
        Assert.Equal(RunOutcome.Completed, engine.Run.Outcome);
        Assert.Contains(engine.Run.Steps[0].GetLog(), l => l.Level == LogSeverity.Error);
    }

    [Fact]
    public async Task Skipping_a_failed_optional_step_releases_its_dependents()
    {
        var plan = P(
            S(1, Requirement.Optional).With(paramsJson: "{\"failOnAttempts\":[1,2,3]}"),
            S(2, prereqs: 1));

        var engine = Engine(plan, new ActionSimulatorRegistry());
        engine.Start();
        await Eventually(() => Status(engine.Run, 1) == StepStatus.Failed);

        Assert.True(engine.Skip(1).Ok);
        await Finish(engine);

        Assert.Equal(StepStatus.Skipped, Status(engine.Run, 1));
        Assert.Equal(StepStatus.Completed, Status(engine.Run, 2));
        Assert.Equal(RunOutcome.Completed, engine.Run.Outcome);
    }

    [Fact]
    public async Task A_failed_mandatory_step_cannot_be_skipped()
    {
        var plan = P(S(1).With(paramsJson: "{\"failOnAttempts\":[1,2,3]}"), S(2, prereqs: 1));

        var engine = Engine(plan, new ActionSimulatorRegistry());
        engine.Start();
        await Eventually(() => Status(engine.Run, 1) == StepStatus.Failed);

        var result = engine.Skip(1);

        Assert.False(result.Ok);
        Assert.Contains("optional", result.Error);
        Assert.Equal(StepStatus.Failed, Status(engine.Run, 1));
        Assert.Equal(RunOutcome.Running, engine.Run.Outcome);
    }

    [Fact]
    public async Task Aborting_stops_running_steps_and_marks_unfinished_steps_as_not_run()
    {
        var gate = new TaskCompletionSource();
        var plan = P(S(1), S(2, prereqs: 1), S(3));
        var registry = RegistryOf(async ctx =>
        {
            if (ctx.Step.Sequence == 3) return ActionOutcome.Success();
            await gate.Task.WaitAsync(ctx.Cancellation);
            return ActionOutcome.Success();
        });

        var engine = Engine(plan, registry);
        engine.Start();
        await Eventually(() => Status(engine.Run, 1) == StepStatus.Running && Status(engine.Run, 3) == StepStatus.Completed);

        Assert.True(engine.Abort().Ok);
        await Finish(engine);

        Assert.Equal(RunOutcome.Aborted, engine.Run.Outcome);
        Assert.Equal(StepStatus.NotRun, Status(engine.Run, 1));
        Assert.Equal(StepStatus.NotRun, Status(engine.Run, 2));
        Assert.Equal(StepStatus.Completed, Status(engine.Run, 3));
        Assert.False(engine.Abort().Ok);
    }

    [Fact]
    public async Task Interrupting_records_the_run_as_interrupted()
    {
        var gate = new TaskCompletionSource();
        var plan = P(S(1));
        var engine = Engine(plan, RegistryOf(async ctx =>
        {
            await gate.Task.WaitAsync(ctx.Cancellation);
            return ActionOutcome.Success();
        }));
        engine.Start();
        await Eventually(() => Status(engine.Run, 1) == StepStatus.Running);

        engine.Interrupt();
        await Finish(engine);

        Assert.Equal(RunOutcome.Interrupted, engine.Run.Outcome);
        Assert.Equal(StepStatus.NotRun, Status(engine.Run, 1));
    }

    [Fact]
    public async Task An_unexpected_simulator_error_fails_the_step_instead_of_crashing_the_run()
    {
        var plan = P(S(1));
        var engine = Engine(plan, RegistryOf(_ => throw new InvalidOperationException("boom")));
        engine.Start();

        await Eventually(() => Status(engine.Run, 1) == StepStatus.Failed);
        Assert.Contains(engine.Run.Steps[0].GetLog(), l => l.Text.Contains("boom"));
        Assert.True(engine.Abort().Ok);
    }
}
