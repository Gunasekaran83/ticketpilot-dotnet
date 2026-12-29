# TicketPilot

**A privacy-conscious IT support ticket triage API** built in ASP.NET Core and .NET 10. It turns an incoming support ticket into a suggested category, urgency and short explanation. An optional local Ollama model can contribute a classification, but the app works fully offline without an AI model or API subscription.

## Example

A help desk receives: “Cannot log in. User demo@example.com reports HTTP 401.”

TicketPilot returns a suggested category `Access`, priority `P2`, short reason and `humanReviewRequired: true`. The API does not automatically close, escalate, or assign tickets. The response also reports how many common sensitive patterns it redacted before classification.

```mermaid
flowchart LR
    Ticket --> Validate
    Validate --> Redact[Redact common secret patterns]
    Redact --> Rules[Offline rules engine]
    Redact -->|Only when opted in| Model[Ollama on localhost]
    Model --> Check[Validate structured result]
    Check --> Answer[Suggested classification]
    Check -->|Invalid/unavailable| Rules
    Rules --> Answer
    Answer --> Review[Human review]
```

## Features

- Minimal REST API; dependency injection, typed configuration and API-key authentication
- Bounded inputs; redaction of common email, phone-like number, bearer token, JWT and inline credential patterns
- Offline rules for Access, Performance, Billing, Bug, Question or Other
- P1 broad outage / P2 impaired workflow / P3 low-impact suggestion
- Optional local model adapter; no model calls unless explicitly enabled
- Structured JSON output validation, response-size limit, timeout, and offline fallback
- Unit-style checks plus real HTTP smoke tests, including a simulated local inference server

## Quick start

Install [.NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

Bash:
```bash
export ASPNETCORE_URLS=http://127.0.0.1:5090
export Triage__ApiKey=local-sample-key-replace-me
dotnet run --project src/TicketPilot
```

PowerShell:
```powershell
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5090'
$env:Triage__ApiKey = 'local-sample-key-replace-me'
dotnet run --project src/TicketPilot
```

Use a generated secret at least 24 characters long for any real deployment. The value above is only a local demonstration placeholder.

In another terminal:
```bash
curl http://127.0.0.1:5090/api/triage \
  -H 'X-Api-Key: local-sample-key-replace-me' \
  -H 'Content-Type: application/json' \
  -d '{"subject":"Login failed","description":"User demo@example.com cannot sign in after receiving HTTP 401."}'
```

Example result (reason may depend on wording):
```json
{
  "category": "Access",
  "priority": "P2",
  "reason": "Wording suggests an impaired workflow in access. Confirm scope.",
  "provider": "rules",
  "redactions": 1,
  "humanReviewRequired": true
}
```

## Interactive dashboard

![Actual local dashboard with synthetic API test data](docs/dashboard.png)

Start the .NET app using the local commands above, then open **http://127.0.0.1:5090/** in your browser. Enter the API key you configured for that instance. The dashboard uses the same-origin API and keeps the key only in the current tab's memory. No frontend build, CDN, subscription or additional dependency is required.

Select a synthetic access, outage or billing ticket, then analyze it. Review the actual suggested priority/category, reason, provider and redaction count; the session history does not persist original ticket text. Clear history any time. No real tickets, no automated assignment or escalation. The API remains available independently of the dashboard.

## Optional local AI

If you already have an Ollama server on your own machine and an installed model, opt in explicitly:

```bash
export Triage__UseOllama=true
export Triage__OllamaUrl=http://127.0.0.1:11434/api/chat
export Triage__Model=YOUR_INSTALLED_MODEL_NAME
dotnet run --project src/TicketPilot
```

The model URL must be loopback and redirects are disabled. TicketPilot does not download a model or contact a paid model API. Unsupported output or model failure returns a rules-based suggestion marked `rules-fallback`. The integration contract is tested with a simulated local server; real model quality and latency depend on the selected model and hardware and have not been benchmarked here.

## Run the tests

```bash
dotnet build tests/TicketPilot.Tests/TicketPilot.Tests.csproj -c Release
dotnet run --project tests/TicketPilot.Tests -c Release --no-build
python3 scripts/smoke.py
```

The smoke test verifies API-key protection, validation, offline operation and optional model integration without external network access. CI runs the same checks.

## Important limits

This is an independently created reference implementation, not a production system.

- Redaction is pattern-based, not a guarantee of de-identification. It cannot reliably recognize all names, addresses, personal identifiers, medical information or arbitrary credentials. Use synthetic data only in this demo. A real deployment requires privacy review, better detectors, secure logs and access controls.
- Classification is a recommendation, not a verified claim about an incident or its impact. Human operators must confirm severity and assignments. No autonomous actions or external messages are performed.
- Resistance to instructions in ticket text is limited by the underlying model. The API validates output categories and bounds, but cannot guarantee factual model reasoning. The local model has no tools and receives only the redacted ticket.
- No database, external account, or paid model service is required; the API does not persist tickets. This does not guarantee that an independently configured model server avoids logging inputs.
- Bind to loopback for the demo; add a proper identity system, HTTPS, rate limiting, audit policy and testing for a real deployment.

No employer or customer code, secrets, or real tickets are included.
