# Work in progress

This file is the session handoff note for AI agents and human contributors. Update it before each
commit so the next session starts with accurate context.

## Current snapshot

| Area | Status |
| --- | --- |
| Current focus | Test coverage implementation and validation. |
| Recent work | Added tests for host startup failures, discovery logging, resource validation, file parse errors, and parameter boundaries. Source changes remain uncommitted. |
| Next up | Instrument successful host process startup separately; revisit image vulnerabilities after the agreed wait. |

## MCP upgrade validation

- The full quality gate passed with 476 tests, both launch profiles, and a local Docker Compose build and startup. The MCP and dependency updates are included in the published image.
- The published image index digest is `sha256:3e97b24b10927efba6937e6df06da79e70d471ab07155986b9dc50189294ae5b`. Both platforms and readable SBOM attestations were verified.
- Live HTTP checks covered modern discovery and list methods, legacy initialization and SSE, allowed and rejected origins, and discovery logging. The analysis tool schema does not expose its cancellation token.
- Real MCP client and server tests verify cancellation reaches the running analyser over in-memory streams and loopback HTTP. Legacy SSE still needs external rate limiting for hosted use.
- Discovery logging uses request-scoped context rather than shared request IDs. Regression tests cover colliding IDs and unmarked responses.
- The catalogue fingerprint covers a read-only snapshot of all fields; later mutations to caller-supplied collections do not change the stored catalogue.
- Direct NuGet dependencies were upgraded to current stable releases. NuGet reported no known vulnerabilities in direct or transitive packages at validation time.

## Coverage and performance

- The quality gate passed with 492 tests, both launch profiles, and a local Docker Compose build and startup.
- Using the same Release build and explicit run settings, the six-project baseline covered 2,369 of 2,533 production lines (93.53%) and 1,081 of 1,210 branches (89.34%). With the new tests, coverage is 2,436 of 2,533 lines (96.17%) and 1,093 of 1,210 branches (90.33%). This exceeds the provisional 95% line target. The in-process host startup failure and cancellation paths are instrumented; successful stdio and HTTP launch checks still run outside the collector.
- Collect into a fresh results directory with `dotnet test AzurePipelinesGuidelines.slnx --configuration Release --collect:"XPlat Code Coverage" --settings coverlet.runsettings --test-adapter-path "$env:USERPROFILE\.nuget\packages\coverlet.collector\10.1.1\build\net10.0" --results-directory .artifacts\coverage`. The adapter path supplies the existing collector to the integration project without adding a dependency. Run `pwsh .\scripts\coverage-summary.ps1 -ResultsDirectory .artifacts\coverage` to merge production line hits and individual JSON branch identities. Use reports from the same build and settings; do not sum overlapping Cobertura branch totals.
- An earlier measurement after the dependency and MCP changes reported 2,385 of 2,558 production lines (93.24%). Its settings differ from the explicit current run, so compare progress using the matching baseline above.
- Before those changes, normalizing source paths before merging the five .NET 11 reports gave 2,315 of 2,485 lines covered (93.16%). The earlier 57.81% figure counted some files more than once.
- A separate integration test run used the already installed collector without changing project dependencies. Including its report gives 2,323 of 2,485 lines covered (93.48%). The host accounts for 17 of 125 covered lines; its process launch checks were not instrumented.
- A local in-process comparison used ten small YAML fixtures, all rules, and preloaded input. Both runtimes produced the same diagnostic fingerprint. Across two runs per runtime, median times for 30,000 documents were 958 ms on .NET 10 and 965 ms on .NET 11 for parsing and analysis, and 371 ms and 380 ms for analysis alone. These results do not establish a performance gain; they exclude file I/O and MCP transport and are not a production workload.
- A preliminary per-rule measurement identified `ADOG-STEPS-008` and `ADOG-GENERAL-002` as candidates on these fixtures. Both are excluded from the default enforceable-only selection. Profile representative default workloads before making changes.
- Measurement artifacts and the temporary harness are under `.artifacts\upgrade-measurement`. The .NET 10 baseline was built using the .NET 11 SDK because SDK 10.0.400 was not installed.

## Deferred validation

- Docker Scout reported five high and one medium vulnerabilities in the image's Alpine packages. The user chose to wait before addressing them.

