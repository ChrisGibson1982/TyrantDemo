using Tyrant.Core.Engine.Actions;
using Tyrant.Core.Models;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Engine;

public class ActionSimulatorTests
{
    private static (ActionContext Context, List<(LogSeverity Level, string Text)> Log) Context(Step step, int attempt = 1)
    {
        var log = new List<(LogSeverity, string)>();
        var ctx = new ActionContext(step, attempt, (l, t) => log.Add((l, t)), 1_000_000, new Random(1), TimeProvider.System, CancellationToken.None);
        return (ctx, log);
    }

    private static string Joined(List<(LogSeverity Level, string Text)> log) => string.Join("\n", log.Select(l => l.Text));

    [Fact]
    public async Task Script_logs_the_pipeline_and_succeeds()
    {
        var (ctx, log) = Context(S(1).With(ActionType.Script, "{\"pipeline\":\"deploy-core\"}"));
        var outcome = await new ScriptActionSimulator().RunAsync(ctx);

        Assert.Equal(ActionOutcomeKind.Success, outcome.Kind);
        Assert.Contains("deploy-core", Joined(log));
    }

    [Fact]
    public async Task Script_uses_custom_log_lines_when_given()
    {
        var (ctx, log) = Context(S(1).With(ActionType.Script, "{\"logLines\":[\"alpha\",\"beta\"]}"));
        await new ScriptActionSimulator().RunAsync(ctx);

        var text = Joined(log);
        Assert.Contains("alpha", text);
        Assert.Contains("beta", text);
    }

    [Fact]
    public async Task Api_logs_the_method_url_and_status()
    {
        var (ctx, log) = Context(S(1).With(ActionType.Api, "{\"method\":\"put\",\"url\":\"https://x.example/a\",\"expectStatus\":\"204\"}"));
        var outcome = await new ApiActionSimulator().RunAsync(ctx);

        Assert.Equal(ActionOutcomeKind.Success, outcome.Kind);
        var text = Joined(log);
        Assert.Contains("PUT https://x.example/a", text);
        Assert.Contains("204", text);
    }

    [Fact]
    public async Task Health_check_passes_by_default_and_reports_what_was_checked()
    {
        var (ctx, log) = Context(S(1).With(ActionType.HealthCheck, "{\"check\":\"Orders endpoint\",\"expect\":\"200 OK\"}"));
        var outcome = await new HealthCheckActionSimulator().RunAsync(ctx);

        Assert.Equal(ActionOutcomeKind.Success, outcome.Kind);
        Assert.Contains("Orders endpoint", Joined(log));
        Assert.Contains("Health check passed", Joined(log));
    }

    [Fact]
    public async Task A_scripted_health_check_failure_fails_and_logs_an_error()
    {
        var (ctx, log) = Context(S(1).With(ActionType.HealthCheck, "{\"failOnAttempts\":[1],\"failureMessage\":\"db down\"}"));
        var outcome = await new HealthCheckActionSimulator().RunAsync(ctx);

        Assert.Equal(ActionOutcomeKind.Failure, outcome.Kind);
        Assert.Equal("db down", outcome.Message);
        Assert.Contains(log, l => l.Level == LogSeverity.Error);
    }

    [Fact]
    public async Task The_same_step_succeeds_on_an_attempt_that_is_not_scripted_to_fail()
    {
        var step = S(1).With(ActionType.HealthCheck, "{\"failOnAttempts\":[1]}");
        var (ctx, _) = Context(step, attempt: 2);
        var outcome = await new HealthCheckActionSimulator().RunAsync(ctx);
        Assert.Equal(ActionOutcomeKind.Success, outcome.Kind);
    }

    [Fact]
    public async Task Ai_skill_says_it_is_simulated_and_shows_the_canned_result()
    {
        var (ctx, log) = Context(S(1).With(ActionType.AiSkill,
            "{\"skill\":\"config-review\",\"prompt\":\"Compare settings\",\"result\":\"Two settings differ.\\nNothing else.\"}"));
        var outcome = await new AiSkillActionSimulator().RunAsync(ctx);

        Assert.Equal(ActionOutcomeKind.Success, outcome.Kind);
        var text = Joined(log);
        Assert.Contains("SIMULATED", text);
        Assert.Contains("No AI model is called", text);
        Assert.Contains("config-review", text);
        Assert.Contains("Compare settings", text);
        Assert.Contains("Result: Two settings differ.", text);
        Assert.Contains("Result: Nothing else.", text);
    }

    [Fact]
    public async Task Manual_tells_the_owner_group_what_to_do_and_waits_for_approval()
    {
        var (ctx, log) = Context(S(1).With(ActionType.Manual, "{\"instructions\":\"Check the dashboard\"}"));
        var outcome = await new ManualActionSimulator().RunAsync(ctx);

        Assert.Equal(ActionOutcomeKind.AwaitApproval, outcome.Kind);
        Assert.Contains("Team", Joined(log));
        Assert.Contains("Check the dashboard", Joined(log));
    }

    [Fact]
    public void The_default_registry_has_a_simulator_for_every_action_type()
    {
        var registry = new ActionSimulatorRegistry();
        foreach (var type in Enum.GetValues<ActionType>())
            Assert.NotNull(registry.Get(type));
    }

    [Fact]
    public async Task The_same_seed_gives_the_same_simulated_duration()
    {
        var step = S(1);
        ActionContext Make() => new(step, 1, (_, _) => { }, 1, new Random(7), TimeProvider.System, CancellationToken.None);

        await Task.CompletedTask;
        Assert.Equal(Make().Duration(4), Make().Duration(4));
    }
}
