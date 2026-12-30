using System.Text.Json;

int pass = 0, fail = 0;
void Check(bool ok, string label)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}: {label}");
    if (ok) pass++; else fail++;
}

var root = Path.Combine(Path.GetTempPath(), "ADM-Queue-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var queue = new FixtureQueue();
    Check(queue.Next() == null, "Empty queue has no selection");
    var a = queue.Add(Fixture.A, 1)!;
    var b = queue.Add(Fixture.B, 3)!;
    var c = queue.Add(Fixture.C, 3)!;
    Check(queue.Items.Count == 3, "Three synthetic tasks registered");
    Check(queue.Add(Fixture.A, 2) == null, "Active duplicate refused");
    Check(queue.Add(Fixture.A, 0) == null, "Invalid priority refused");
    Check(queue.Next()?.Id == b.Id, "Higher priority and stable insertion order selected");
    Check(queue.Items.All(x => x.State == State.Queued), "Selection does not execute tasks");
    Check(!queue.Move(a.Id, State.Completed), "Queued task cannot jump to completion");
    Check(queue.Move(b.Id, State.Running), "Explicit start transition accepted");
    Check(queue.Move(b.Id, State.Paused), "Running task can pause");
    Check(queue.Next()?.Id == c.Id, "Paused task excluded from selection");
    Check(queue.Move(b.Id, State.Queued), "Paused task can return to queue");
    Check(queue.Move(b.Id, State.Running) && queue.Move(b.Id, State.Completed),
        "Explicit completion transition accepted");
    Check(!queue.Move(b.Id, State.Running), "Completed task cannot restart");
    Check(queue.Move(c.Id, State.Cancelled) && queue.Next()?.Id == a.Id,
        "Cancelled task excluded from selection");
    Check(!queue.Move(999, State.Running), "Unknown task refused");

    var path = Path.Combine(root, "snapshot.json");
    File.WriteAllText(path, JsonSerializer.Serialize(queue.Items));
    var saved = JsonSerializer.Deserialize<Job[]>(File.ReadAllText(path));
    Check(saved != null && saved.SequenceEqual(queue.Items), "Saved local history round-trips");
    Check(saved != null && saved.Count(x => x.State == State.Completed) == 1 &&
        saved.Count(x => x.State == State.Cancelled) == 1, "Terminal history retained");
    Check(queue.Items.All(x => Enum.IsDefined(x.Source)), "Only declared synthetic fixture IDs accepted");
}
catch (Exception error)
{
    fail++;
    Console.WriteLine($"FAIL: Unexpected fixture error ({error.GetType().Name})");
}
finally
{
    Directory.Delete(root, recursive: true);
}
Console.WriteLine($"ADM-04: {(fail == 0 ? "QUEUE_ACCEPTED" : "QUEUE_FAILED")} | PASS={pass} FAIL={fail}");
return fail == 0 ? 0 : 1;

enum Fixture { A, B, C }
enum State { Queued, Running, Paused, Completed, Cancelled }
sealed record Job(int Id, Fixture Source, int Priority, State State);

sealed class FixtureQueue
{
    // A fixed synthetic model only: no URLs, clocks, workers or network I/O.
    private readonly List<Job> jobs = new();
    public IReadOnlyList<Job> Items => jobs.AsReadOnly();

    public Job? Add(Fixture source, int priority)
    {
        if (!Enum.IsDefined(source) || priority is < 1 or > 3 ||
            jobs.Count >= 16 || jobs.Any(j => j.Source == source &&
                j.State is not (State.Completed or State.Cancelled)))
            return null;
        var job = new Job(jobs.Count + 1, source, priority, State.Queued);
        jobs.Add(job);
        return job;
    }

    public Job? Next() => jobs.Where(j => j.State == State.Queued)
        .OrderByDescending(j => j.Priority).ThenBy(j => j.Id).FirstOrDefault();

    public bool Move(int id, State target)
    {
        int index = jobs.FindIndex(j => j.Id == id);
        if (index < 0) return false;
        var job = jobs[index];
        bool allowed = (job.State, target) switch
        {
            (State.Queued, State.Running or State.Cancelled) => true,
            (State.Running, State.Paused or State.Completed or State.Cancelled) => true,
            (State.Paused, State.Queued or State.Cancelled) => true,
            _ => false
        };
        if (!allowed) return false;
        jobs[index] = job with { State = target };
        return true;
    }
}
