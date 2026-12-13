namespace Tyrant.Core.Models;

/// <summary>Kinds of simulated work a step can do. JSON values are camelCase (script, api, manual, healthCheck, aiSkill).</summary>
public enum ActionType { Script, Api, Manual, HealthCheck, AiSkill }

/// <summary>Only optional steps can be skipped.</summary>
public enum Requirement { Mandatory, Optional }

public enum StepStatus { Waiting, Running, AwaitingApproval, Completed, Failed, Skipped, NotRun }

public enum RunOutcome { Running, Completed, Failed, Aborted, Interrupted }

/// <summary>Named LogSeverity (not LogLevel) to avoid clashing with Microsoft.Extensions.Logging in the web project.</summary>
public enum LogSeverity { Info, Warn, Error }

public enum GroupStatus { Waiting, Running, NeedsAttention, Completed }
