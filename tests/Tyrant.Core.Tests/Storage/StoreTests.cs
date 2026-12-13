using Tyrant.Core.Engine;
using Tyrant.Core.Models;
using Tyrant.Core.Storage;
using static Tyrant.Core.Tests.TestKit;

namespace Tyrant.Core.Tests.Storage;

public class CustomerStoreTests
{
    [Fact]
    public void A_valid_file_loads_customers_and_their_environments()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("customers.json"),
            "{\"customers\":[{\"id\":\"a\",\"name\":\"A\",\"environments\":[{\"id\":\"p\",\"name\":\"Prod\"},{\"id\":\"s\",\"name\":\"Staging\"}]}]}");

        var result = new CustomerStore(dir.File("customers.json")).Load();

        Assert.Empty(result.Notices);
        var customer = Assert.Single(result.Customers);
        Assert.Equal(2, customer.Environments.Count);
        Assert.True(customer.HasEnvironments);
    }

    [Fact]
    public void A_missing_file_gives_an_empty_list_and_a_notice()
    {
        using var dir = new TempDir();
        var result = new CustomerStore(dir.File("customers.json")).Load();

        Assert.Empty(result.Customers);
        Assert.Single(result.Notices);
    }

    [Fact]
    public void A_corrupt_file_is_moved_aside_and_gives_an_empty_list_and_a_notice()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("customers.json"), "{ not json");

        var result = new CustomerStore(dir.File("customers.json")).Load();

        Assert.Empty(result.Customers);
        Assert.Contains(".bad", Assert.Single(result.Notices));
        Assert.True(File.Exists(dir.File("customers.json.bad")));
        Assert.False(File.Exists(dir.File("customers.json")));
    }

    [Fact]
    public void The_real_reason_is_still_reported_on_later_loads_after_a_corrupt_file_was_moved_aside()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("customers.json"), "{ not json");
        var store = new CustomerStore(dir.File("customers.json"));

        store.Load();
        var second = store.Load();

        var notice = Assert.Single(second.Notices);
        Assert.Contains("could not be read", notice);
        Assert.DoesNotContain("not found", notice);
    }

    [Fact]
    public void The_corrupt_file_notice_clears_once_a_valid_file_is_present()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("customers.json"), "{ not json");
        var store = new CustomerStore(dir.File("customers.json"));
        store.Load();

        File.WriteAllText(dir.File("customers.json"),
            """{ "customers": [ { "id": "c1", "name": "Synthetic", "environments": [ { "id": "e1", "name": "Prod" } ] } ] }""");
        var result = store.Load();

        Assert.Single(result.Customers);
        Assert.Empty(result.Notices);
    }

    [Fact]
    public void Duplicate_ids_and_blank_names_are_dropped_with_notices()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("customers.json"), """
            {"customers":[
              {"id":"a","name":"A","environments":[{"id":"p","name":"Prod"},{"id":"p","name":"Prod again"},{"id":"","name":"Nameless id"}]},
              {"id":"a","name":"Duplicate A","environments":[{"id":"p","name":"Prod"}]},
              {"id":"b","name":"","environments":[]}
            ]}
            """);

        var result = new CustomerStore(dir.File("customers.json")).Load();

        var customer = Assert.Single(result.Customers);
        Assert.Equal("A", customer.Name);
        Assert.Single(customer.Environments);
        Assert.True(result.Notices.Count >= 3);
    }

    [Fact]
    public void A_customer_with_no_environments_is_listed_but_flagged()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("customers.json"), "{\"customers\":[{\"id\":\"a\",\"name\":\"A\",\"environments\":[]}]}");

        var result = new CustomerStore(dir.File("customers.json")).Load();

        Assert.False(Assert.Single(result.Customers).HasEnvironments);
        Assert.Contains(result.Notices, n => n.Contains("no environments"));
    }
}

public class RunHistoryStoreTests
{
    private static Run FinishedRun(string customer = "c1", string env = "prod", RunOutcome outcome = RunOutcome.Completed)
    {
        var run = RunFactory.Create(Req(P(S(1), S(2, prereqs: 1)), customer, env), TimeProvider.System);
        run.Steps[0].Status = StepStatus.Completed;
        run.Steps[0].Attempts = 2;
        run.Steps[0].AddLog(new LogLine(DateTimeOffset.UtcNow, LogSeverity.Error, "first try failed"));
        run.AddNotification(new Notification { At = DateTimeOffset.UtcNow, OwnerGroup = "Team", Sequence = 1, Message = "please approve", Resolved = true });
        run.Outcome = outcome;
        run.EndedAt = DateTimeOffset.UtcNow;
        return run;
    }

    [Fact]
    public void A_saved_run_round_trips_including_logs_notifications_and_group_headings()
    {
        using var dir = new TempDir();
        var store = new RunHistoryStore(dir.File("history/runs.json"));
        var run = FinishedRun();

        store.Save(run);
        var loaded = store.Get(run.Id)!;

        Assert.Equal(run.CustomerName, loaded.CustomerName);
        Assert.Equal(RunOutcome.Completed, loaded.Outcome);
        Assert.Equal(2, loaded.Steps.Count);
        Assert.Equal("G", loaded.Steps[0].Group);
        Assert.Equal(new List<int> { 1 }, loaded.Steps[1].Prerequisites);
        Assert.Equal(2, loaded.Steps[0].Attempts);
        Assert.Equal("first try failed", loaded.Steps[0].GetLog().Single().Text);
        Assert.Equal(LogSeverity.Error, loaded.Steps[0].GetLog().Single().Level);
        Assert.Equal("please approve", loaded.GetNotifications().Single().Message);
    }

    [Fact]
    public void History_persists_across_new_store_instances()
    {
        using var dir = new TempDir();
        var path = dir.File("runs.json");
        new RunHistoryStore(path).Save(FinishedRun("a"));
        new RunHistoryStore(path).Save(FinishedRun("b"));

        var reopened = new RunHistoryStore(path).List();

        Assert.Equal(2, reopened.Count);
    }

    [Fact]
    public void A_missing_file_gives_empty_history_without_a_notice()
    {
        using var dir = new TempDir();
        var store = new RunHistoryStore(dir.File("runs.json"));
        Assert.Empty(store.List());
        Assert.Null(store.Notice);
    }

    [Fact]
    public void A_corrupt_file_is_moved_aside_and_history_starts_empty_with_a_notice()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("runs.json"), "][ nope");
        var store = new RunHistoryStore(dir.File("runs.json"));

        Assert.Empty(store.List());
        Assert.NotNull(store.Notice);
        Assert.True(File.Exists(dir.File("runs.json.bad")));

        store.Save(FinishedRun());
        Assert.Single(store.List());
    }

    [Fact]
    public void History_can_be_filtered_by_customer_and_environment_and_is_newest_first()
    {
        using var dir = new TempDir();
        var store = new RunHistoryStore(dir.File("runs.json"));
        var oldest = FinishedRun("a", "prod"); oldest.StartedAt = DateTimeOffset.UtcNow.AddHours(-3);
        var middle = FinishedRun("a", "uat"); middle.StartedAt = DateTimeOffset.UtcNow.AddHours(-2);
        var newest = FinishedRun("b", "prod"); newest.StartedAt = DateTimeOffset.UtcNow.AddHours(-1);
        store.Save(oldest); store.Save(middle); store.Save(newest);

        Assert.Equal(new[] { newest.Id, middle.Id, oldest.Id }, store.List().Select(r => r.Id));
        Assert.Equal(new[] { middle.Id, oldest.Id }, store.List(customerId: "a").Select(r => r.Id));
        Assert.Equal(new[] { newest.Id, oldest.Id }, store.List(environmentId: "prod").Select(r => r.Id));
        Assert.Single(store.List(customerId: "a", environmentId: "uat"));
    }

    [Fact]
    public void Saving_the_same_run_twice_replaces_it()
    {
        using var dir = new TempDir();
        var store = new RunHistoryStore(dir.File("runs.json"));
        var run = FinishedRun(outcome: RunOutcome.Interrupted);
        store.Save(run);
        run.Outcome = RunOutcome.Completed;
        store.Save(run);

        Assert.Equal(RunOutcome.Completed, Assert.Single(store.List()).Outcome);
    }

    [Fact]
    public void The_history_file_declares_a_version_and_uses_camel_case_enums()
    {
        using var dir = new TempDir();
        var path = dir.File("runs.json");
        new RunHistoryStore(path).Save(FinishedRun(outcome: RunOutcome.Aborted));

        var text = File.ReadAllText(path);

        Assert.Contains("\"version\": 1", text);
        Assert.Contains("\"outcome\": \"aborted\"", text);
        Assert.Contains("\"actionType\": \"script\"", text);
    }
}
