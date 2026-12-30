# Altech Download Manager (ADM)

An Alchemy Technologies project for dependable, authorized file delivery. Initial target: PERDURABO, Windows 11, .NET 10, VS Code and PowerShell 5.1. Zero additional expenditure is a target, not a measured claim about future operations.

## ADM-01 — Product foundation

The initial demonstrator supports files from an owned loopback test service only. Intended future uses include our own Alchemy Technologies release centre, approved internal repositories and documented provider download APIs. A visible web page or playable stream does not confer download authorization. The product will not bypass server access restrictions, CAPTCHA, DRM, paywalls or deliberately denied requests, nor extract hidden media endpoints, browser credentials or bulk-discover onion services.

### Planned architecture

- Desktop presentation: original dashboard, queue and explicit status.
- Transfer component: fixture-based file delivery with cancellation, completion and bounded recovery for legitimate transient failures.
- Integrity component: compare trusted expected SHA-256, quarantine incomplete or invalid files and never execute files automatically.
- Diagnostics: distinguish local DNS/TCP/TLS failures from HTTP authorization errors, using sanitized messages.
- Local persistence: minimum download metadata, no raw credentials, telemetry disabled by default.
- Authorization: only approved resources; deny requests outside the initial owned-loopback test scope. Treat 401/403 as terminal; respect server controls and normal TLS verification.

### Acceptance plan

| Gate | Required evidence | Status |
|---|---|---|
| A1 | Repository foundation stored and independently read back | Pending verification |
| A2 | Windows .NET SDK, PowerShell and Git available | Pending host preflight |
| A3 | Owned loopback-only fixture returns known synthetic bytes | Planned |
| A4 | Authorized transfer matches trusted expected hash | Planned |
| A5 | Terminal 403 does not retry or write payload | Planned |
| A6 | Cancellation and integrity failure leave no completed artifact | Planned |
| A7 | No modifications to router, firewall, Tailscale or PrivateGate | Planned |
| A8 | Actual Windows build and launch witnessed | Planned |

### Delivery sequence

1. ADM-01 — Verify repository and host prerequisites.
2. ADM-02 — Implement and test the isolated synthetic fixture and first-party transfer contract.
3. ADM-03 — Implement local diagnostics and file integrity checks.
4. ADM-04 — Add local queue and status model.
5. ADM-05 — Build original Windows UI and exercise the owned fixture.
6. ADM-06 — Validate and package local demonstrator; no publishing or installation without separate acceptance.

Browser integration and external service connectors are deferred and require explicit authorization and separate security review. No production readiness or all-site compatibility is claimed.

### Engineering references

- RFC 9110: https://www.rfc-editor.org/rfc/rfc9110
- Microsoft HttpClient guidelines: https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines
- Chrome downloads API: https://developer.chrome.com/docs/extensions/reference/api/downloads

### Operational guardrails

No paid services, unsolicited persistence, GitHub Actions, production restarts, routing changes, firewall modifications, or disabling security controls. Test synthetic loopback data first. Keep Git history and acceptance evidence; stop on conflicting changes or missing prerequisites.
