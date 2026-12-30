using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

int pass = 0, fail = 0;
void Check(bool ok, string label)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}: {label}");
    if (ok) pass++; else fail++;
}

var cases = new[] { 200, 401, 403, 404, 429, 503, 500, 599 };
var diagnostics = cases.Select(Policy.Describe).ToArray();
Check(Policy.Describe(200).Code == "SUCCESS", "Successful status recognized");
Check(Policy.Describe(401).Disposition == "STOP", "401 requires official authorized sign-in");
Check(Policy.Describe(403).Disposition == "STOP", "403 is terminal");
Check(Policy.Describe(403).Code == "AUTHORIZATION_DENIED", "403 distinct from connectivity failure");
Check(Policy.Describe(404).Disposition == "STOP", "404 is not an automatic retry");
Check(Policy.Describe(429).Disposition == "WAIT_FOR_PROVIDER", "429 respects provider limits");
Check(Policy.Describe(503).Disposition == "TRANSIENT_REVIEW", "503 classified for later authorized review");
Check(Policy.Describe(599).Disposition == "STOP", "Unknown status fails closed");
Check(Policy.Describe(0).Status == null, "Invalid HTTP status is not misrepresented");

var local = Enum.GetValues<LocalFailure>().Select(Policy.DescribeLocal).ToArray();
Check(local.Select(d => d.Code).Distinct().Count() == local.Length,
    "DNS, TCP, TLS, disk and integrity failures distinguished");
Check(local.Single(d => d.Code == "TLS_FAILURE").Disposition == "STOP", "TLS verification failure is terminal");
Check(local.All(d => d.Status == null), "Local failures never fabricate HTTP status");

var fixture = Encoding.ASCII.GetBytes("abc");
var expected = Convert.FromHexString("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD");
Check(Policy.VerifyDigest(fixture, expected), "Known synthetic SHA-256 accepted");
Check(!Policy.VerifyDigest(Encoding.ASCII.GetBytes("abd"), expected), "Modified fixture detected");
Check(!Policy.VerifyDigest(fixture, new byte[31]), "Malformed expected digest refused");

var safeJson = JsonSerializer.Serialize(diagnostics.Concat(local));
using var parsed = JsonDocument.Parse(safeJson);
var whitelist = new HashSet<string> { "Status", "Code", "Disposition", "Message" };
Check(parsed.RootElement.EnumerateArray().All(x =>
        x.EnumerateObject().Select(p => p.Name).ToHashSet().SetEquals(whitelist)),
    "Evidence contains only fixed structured fields");
Check(!safeJson.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
      !safeJson.Contains("https://", StringComparison.OrdinalIgnoreCase),
    "Evidence does not contain URLs or request details");

Console.WriteLine("DIAGNOSTIC_EVIDENCE_JSON=" + safeJson);
Console.WriteLine($"ADM-03: {(fail == 0 ? "DIAGNOSTICS_ACCEPTED" : "DIAGNOSTICS_FAILED")} | PASS={pass} FAIL={fail}");
return fail == 0 ? 0 : 1;

enum LocalFailure { Dns, Tcp, Tls, Disk, Integrity }
sealed record Diagnostic(int? Status, string Code, string Disposition, string Message);

static class Policy
{
    // Pure classification only. No network requests, retries, credentials,
    // server probing or user-controlled URLs. Messages never embed input.
    public static Diagnostic Describe(int status) => status switch
    {
        200 => new(status, "SUCCESS", "REVIEW_INTEGRITY", "A response was successful; verify the content separately."),
        401 => new(status, "AUTHENTICATION_REQUIRED", "STOP", "Use the provider's official sign-in workflow."),
        403 => new(status, "AUTHORIZATION_DENIED", "STOP", "The provider refused access. Confirm permission with the provider."),
        404 => new(status, "NOT_FOUND", "STOP", "Check the official resource reference."),
        429 => new(status, "RATE_LIMITED", "WAIT_FOR_PROVIDER", "Respect the provider's rate limits and retry guidance."),
        500 or 502 or 503 or 504 => new(status, "SERVICE_ERROR", "TRANSIENT_REVIEW", "Review provider service availability; no retry executed."),
        >= 100 and <= 599 => new(status, "UNCLASSIFIED_HTTP", "STOP", "Review the documented status with the provider."),
        _ => new(null, "INVALID_HTTP_STATUS", "STOP", "No valid HTTP status supplied.")
    };

    public static Diagnostic DescribeLocal(LocalFailure failure) => failure switch
    {
        LocalFailure.Dns => new(null, "DNS_FAILURE", "LOCAL_REVIEW", "Check local resolver health without changing restrictions."),
        LocalFailure.Tcp => new(null, "TCP_FAILURE", "LOCAL_REVIEW", "Review local network availability."),
        LocalFailure.Tls => new(null, "TLS_FAILURE", "STOP", "Keep certificate verification enabled and investigate trust."),
        LocalFailure.Disk => new(null, "DISK_FAILURE", "STOP", "Check available storage and local write permission."),
        LocalFailure.Integrity => new(null, "INTEGRITY_FAILURE", "STOP", "Do not promote unverified content."),
        _ => new(null, "UNCLASSIFIED_LOCAL_FAILURE", "STOP", "Review local diagnostics.")
    };

    public static bool VerifyDigest(byte[] data, byte[] expected) =>
        expected.Length == 32 && CryptographicOperations.FixedTimeEquals(SHA256.HashData(data), expected);
}
