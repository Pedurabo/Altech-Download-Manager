using System.Net;
using System.Security.Cryptography;

const int FixtureSize = 32768;
var payload = Enumerable.Range(0, FixtureSize).Select(i => (byte)(i % 251)).ToArray();
var expected = SHA256.HashData(payload);
var root = Path.Combine(Path.GetTempPath(), "ADM-Fixture-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int passed = 0, failed = 0;

void Check(bool condition, string label)
{
    Console.WriteLine($"{(condition ? "PASS" : "FAIL")}: {label}");
    if (condition) passed++; else failed++;
}

async Task<(string State, int Calls)> Exercise(
    HttpStatusCode status, string name, byte[] digest, CancellationToken token = default)
{
    using var fixture = new SyntheticHandler(status, payload);
    using var client = new HttpClient(fixture);
    var destination = Path.Combine(root, name);
    var partial = destination + ".partial";
    try
    {
        token.ThrowIfCancellationRequested();
        // SyntheticHandler never performs network I/O. The reserved .invalid
        // address is fixed and no caller-provided URL is accepted.
        using var response = await client.GetAsync("https://fixture.invalid/file", token);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            return ("AUTHORIZATION_DENIED", fixture.Calls);
        if (response.StatusCode != HttpStatusCode.OK)
            return ("HTTP_FAILURE", fixture.Calls);

        var bytes = await response.Content.ReadAsByteArrayAsync(token);
        if (bytes.Length != FixtureSize ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), digest))
            return ("INTEGRITY_FAILURE", fixture.Calls);

        await File.WriteAllBytesAsync(partial, bytes, token);
        token.ThrowIfCancellationRequested();
        File.Move(partial, destination, overwrite: false);
        return ("COMPLETE", fixture.Calls);
    }
    catch (OperationCanceledException)
    {
        return ("CANCELLED", fixture.Calls);
    }
    finally
    {
        if (File.Exists(partial)) File.Delete(partial);
    }
}

try
{
    var success = await Exercise(HttpStatusCode.OK, "success.bin", expected);
    Check(success.State == "COMPLETE" && success.Calls == 1, "Authorized synthetic response accepted once");
    var completed = Path.Combine(root, "success.bin");
    Check(File.Exists(completed) && File.ReadAllBytes(completed).SequenceEqual(payload),
        "Saved bytes match the synthetic fixture");

    var denied = await Exercise(HttpStatusCode.Forbidden, "denied.bin", expected);
    Check(denied.State == "AUTHORIZATION_DENIED", "403 classified as authorization denied");
    Check(denied.Calls == 1, "403 never retried");
    Check(!File.Exists(Path.Combine(root, "denied.bin")), "403 produces no completed file");

    var unauthorized = await Exercise(HttpStatusCode.Unauthorized, "unauthorized.bin", expected);
    Check(unauthorized.State == "AUTHORIZATION_DENIED" && unauthorized.Calls == 1 &&
        !File.Exists(Path.Combine(root, "unauthorized.bin")), "401 terminal with no completed file");

    var transient = await Exercise(HttpStatusCode.ServiceUnavailable, "unavailable.bin", expected);
    Check(transient.State == "HTTP_FAILURE" && transient.Calls == 1 &&
        !File.Exists(Path.Combine(root, "unavailable.bin")), "503 classified without retry in this milestone");

    var wrongDigest = (byte[])expected.Clone();
    wrongDigest[0] ^= 1;
    var mismatch = await Exercise(HttpStatusCode.OK, "mismatch.bin", wrongDigest);
    Check(mismatch.State == "INTEGRITY_FAILURE" &&
        !File.Exists(Path.Combine(root, "mismatch.bin")), "Incorrect SHA-256 prevents completion");

    using var cts = new CancellationTokenSource();
    cts.Cancel();
    var cancelled = await Exercise(HttpStatusCode.OK, "cancelled.bin", expected, cts.Token);
    Check(cancelled.State == "CANCELLED" && cancelled.Calls == 0 &&
        !File.Exists(Path.Combine(root, "cancelled.bin")), "Pre-cancelled operation makes no request");

    Check(!Directory.EnumerateFiles(root, "*.partial").Any(), "No incomplete files left behind");
}
catch (Exception error)
{
    failed++;
    Console.WriteLine($"FAIL: Unexpected fixture error ({error.GetType().Name})");
}
finally
{
    Directory.Delete(root, recursive: true);
}
Console.WriteLine($"ADM-02: {(failed == 0 ? "FIXTURE_ACCEPTED" : "FIXTURE_FAILED")} | PASS={passed} FAIL={failed}");
return failed == 0 ? 0 : 1;

sealed class SyntheticHandler(HttpStatusCode status, byte[] payload) : HttpMessageHandler
{
    public int Calls { get; private set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Method != HttpMethod.Get || request.RequestUri?.AbsoluteUri != "https://fixture.invalid/file")
            throw new InvalidOperationException("Unexpected synthetic fixture request.");
        Calls++;
        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new ByteArrayContent(payload)
        });
    }
}
