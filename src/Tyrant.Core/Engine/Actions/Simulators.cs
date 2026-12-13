using Tyrant.Core.Models;

namespace Tyrant.Core.Engine.Actions;

/// <summary>Simulates an automated script or pipeline run.</summary>
public sealed class ScriptActionSimulator : IActionSimulator
{
    public async Task<ActionOutcome> RunAsync(ActionContext ctx)
    {
        var name = ctx.Params.GetString("pipeline") ?? ctx.Params.GetString("command") ?? ctx.Step.Name;
        var total = ctx.Duration(4);

        ctx.Info($"Starting pipeline '{name}' (simulated).");
        await ctx.Delay(total * 0.2);

        var custom = ctx.Params.GetStrings("logLines");
        IReadOnlyList<string> lines = custom.Count > 0
            ? custom
            : new[]
            {
                "Queued run and assigned agent sim-agent-03",
                "Stage 1/3 validate: ok",
                "Stage 2/3 apply: ok",
                "Stage 3/3 publish: ok",
            };

        for (var i = 0; i < lines.Count; i++)
        {
            await ctx.Delay(total * 0.6 / lines.Count);
            if (i == lines.Count - 1 && FailureScript.TryFail(ctx, out var failure))
            {
                ctx.Error(failure);
                return ActionOutcome.Failure(failure);
            }
            ctx.Info(lines[i]);
        }

        await ctx.Delay(total * 0.2);
        ctx.Info("Pipeline finished successfully.");
        return ActionOutcome.Success();
    }
}

/// <summary>Simulates calling an HTTP API.</summary>
public sealed class ApiActionSimulator : IActionSimulator
{
    public async Task<ActionOutcome> RunAsync(ActionContext ctx)
    {
        var method = (ctx.Params.GetString("method") ?? "POST").ToUpperInvariant();
        var url = ctx.Params.GetString("url") ?? "https://api.example.internal/v1/" + ctx.Step.Sequence;
        var expected = ctx.Params.GetString("expectStatus") ?? "200";
        var total = ctx.Duration(2);

        ctx.Info($"-> {method} {url}");
        await ctx.Delay(total * 0.5);

        if (FailureScript.TryFail(ctx, out var failure))
        {
            ctx.Error($"<- 503 Service Unavailable. {failure}");
            return ActionOutcome.Failure(failure);
        }

        var millis = 80 + ctx.Random.Next(0, 240);
        ctx.Info($"<- {expected} OK ({millis} ms)");
        await ctx.Delay(total * 0.5);
        ctx.Info(ctx.Params.GetString("response") ?? "Response body accepted (simulated).");
        return ActionOutcome.Success();
    }
}

/// <summary>Simulates a verification or health check that polls until healthy.</summary>
public sealed class HealthCheckActionSimulator : IActionSimulator
{
    public async Task<ActionOutcome> RunAsync(ActionContext ctx)
    {
        var check = ctx.Params.GetString("check") ?? ctx.Step.Name;
        var expect = ctx.Params.GetString("expect") ?? "healthy";
        var total = ctx.Duration(3);
        const int polls = 3;

        ctx.Info($"Checking: {check}");
        for (var i = 1; i <= polls; i++)
        {
            await ctx.Delay(total / polls);
            if (i < polls)
            {
                ctx.Info($"Poll {i}/{polls}: not ready yet, retrying...");
                continue;
            }

            if (FailureScript.TryFail(ctx, out var failure))
            {
                ctx.Error($"Poll {i}/{polls}: check failed. {failure}");
                return ActionOutcome.Failure(failure);
            }
            ctx.Info($"Poll {i}/{polls}: {expect}.");
        }

        ctx.Info("Health check passed.");
        return ActionOutcome.Success();
    }
}

/// <summary>Simulates running an AI skill. No AI model is ever called.</summary>
public sealed class AiSkillActionSimulator : IActionSimulator
{
    public async Task<ActionOutcome> RunAsync(ActionContext ctx)
    {
        var skill = ctx.Params.GetString("skill") ?? "example-skill";
        var prompt = ctx.Params.GetString("prompt") ?? ctx.Step.Description;
        var total = ctx.Duration(4);

        ctx.Info("[SIMULATED] No AI model is called in this demo. The output below is scripted.");
        ctx.Info($"Skill: {skill}");
        ctx.Info($"Prompt: {prompt}");
        await ctx.Delay(total * 0.6);

        if (FailureScript.TryFail(ctx, out var failure))
        {
            ctx.Error(failure);
            return ActionOutcome.Failure(failure);
        }

        var result = ctx.Params.GetString("result") ?? "No issues found. Recommended settings match the standard baseline.";
        foreach (var line in result.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            await ctx.Delay(total * 0.4 / 3);
            ctx.Info($"Result: {line}");
        }

        ctx.Info("Skill finished (simulated).");
        return ActionOutcome.Success();
    }
}

/// <summary>A human step. It tells the owner group what to do and then waits for the presenter to approve.</summary>
public sealed class ManualActionSimulator : IActionSimulator
{
    public async Task<ActionOutcome> RunAsync(ActionContext ctx)
    {
        var instructions = ctx.Params.GetString("instructions") ?? ctx.Step.Description;
        ctx.Info($"Manual task for {ctx.Step.OwnerGroup}: {instructions}");
        await ctx.Delay(0.5);
        return ActionOutcome.AwaitApproval();
    }
}

/// <summary>Maps each action type to its simulator.</summary>
public sealed class ActionSimulatorRegistry
{
    private readonly IReadOnlyDictionary<ActionType, IActionSimulator> _map;

    public ActionSimulatorRegistry()
        : this(new Dictionary<ActionType, IActionSimulator>
        {
            [ActionType.Script] = new ScriptActionSimulator(),
            [ActionType.Api] = new ApiActionSimulator(),
            [ActionType.Manual] = new ManualActionSimulator(),
            [ActionType.HealthCheck] = new HealthCheckActionSimulator(),
            [ActionType.AiSkill] = new AiSkillActionSimulator(),
        })
    {
    }

    public ActionSimulatorRegistry(IReadOnlyDictionary<ActionType, IActionSimulator> map) => _map = map;

    public IActionSimulator Get(ActionType type) =>
        _map.TryGetValue(type, out var simulator)
            ? simulator
            : throw new InvalidOperationException($"No simulator is registered for action type '{type}'.");
}
