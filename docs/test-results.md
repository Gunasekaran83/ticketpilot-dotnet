# Local verification

Tested with .NET SDK 10.0.405 in a Linux sandbox.

- Release build: succeeded with 0 warnings and 0 errors.
- Six automated checks passed: common sensitive pattern detection, rules classification, loopback-only model configuration, redacted adapter input, invalid-output fallback and offline operation.
- The actual HTTP smoke test passed: unauthorized request rejection, field validation, offline mode, simulated local model mode, and verified redacted input at the simulation server.
- A real Ollama model was not downloaded or benchmarked. The simulated model verifies transport and contract handling, not inference quality.

CI is configured to rerun these checks. A hosted GitHub Actions run has not been executed yet.
