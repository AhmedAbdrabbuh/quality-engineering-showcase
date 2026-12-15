# Quality Engineering Showcase (QeShowcase)

**Author:** Ahmed Abdulhamed, Quality and Automation Lead, Brisbane ([LinkedIn](https://www.linkedin.com/in/ahmedhamd))

A quality-engineering practice project built in Dec 2026 to work hands-on in a Playwright for .NET (C#), k6 and CI/CD stack. It tests public demo sites and a small multi-tenant invoicing app I wrote, never systems I don't own.

## Results at a glance

| Signal | Result |
| --- | --- |
| Release gate | GO, 8 of 8 gates passed |
| Functional tests | 30 passed; 19 of 19 real-database tests |
| Coverage | 93.8% line, 87.5% branch |
| Mutation score | 100% |
| Performance | p95 5.9 ms under load |
| Chaos (DB failure under load) | p95 1.0 s, 0 crashes |
| Security (OWASP ZAP) | 0 High, 0 Medium, 0 Low |

Key finding: a load test that passed every threshold hid an unpaged list endpoint moving 2.8 GB in 4 minutes. Paging cut it to 122 MB and made list calls 5.5 times faster.

Local-only credentials in `docker/` and `k8s/` (for example the `erp` database password) and the public saucedemo demo password are for disposable test environments, not real systems.


Common automation-lead requirements are mapped to files in `docs/REQUIREMENTS_TRACEABILITY.md`.

## Layout

| Folder | What |
| --- | --- |
| `MiniErp/` | System under test: multi-tenant invoicing API + web UI (.NET, PostgreSQL), tracing, S3/SQS export, readiness probe |
| `UnitTests/` | Fast unit + property tests (FsCheck); the project Stryker mutation-tests |
| `Pages/`, `Support/` | Page objects, base test (traces on failure), env config, Testcontainers host, contracts |
| `Tests/` | NUnit tests: UI, API, DB, contract, visual, accessibility, security, incident, AI-assisted |
| `k6/` | smoke, scale, breakpoint, and MiniErp load test |
| `docker/` | Postgres, MiniErp, Toxiproxy, LocalStack, Jaeger, InfluxDB, Grafana, OWASP ZAP |
| `db/migrations/` | Release schema changes with rollback scripts (tested on 300,000 rows) |
| `k8s/` | Kubernetes manifests: 2 replicas, rolling update, liveness and readiness probes |
| `tools/` | Flaky detector, quality report, coverage gate, chaos experiment, k8s deploy, release go/no-go |
| `java/` | Same journeys in Selenium 4 + JUnit 5 |
| `docs/` | Standards, incident playbook, observability, security, AI testing, traceability |

## One-time setup (macOS)
```
brew install --cask dotnet-sdk docker     # Docker Desktop: open it once after install
brew install powershell k6
dotnet build
pwsh bin/Debug/net11.0/playwright.ps1 install
```

## Run

| Goal | Command |
| --- | --- |
| Everything that doesn't need Docker | `dotnet test --settings test.runsettings --filter "TestCategory!=docker"` |
| Real database tests (Docker running) | `dotnet test --filter "TestCategory=docker"` |
| One area | `dotnet test --filter "TestCategory=visual"` (also: mocking, contract, security, a11y, erp) |
| Staging config | `TEST_ENV=staging dotnet test` |
| HTML report | `dotnet test --logger "trx;LogFileName=latest.trx" --results-directory TestResults; python3 tools/report.py TestResults/latest.trx; open reports/index.html` |
| Flaky detector | `tools/flaky-detector.sh 5` (demo: `tools/flaky-detector.sh 10 "TestCategory=flakydemo"`) |
| Full stack + Grafana | `docker compose -f docker/docker-compose.yml up -d --build`, then see `docs/OBSERVABILITY.md` |
| Load test MiniErp | `k6 run --out influxdb=http://localhost:8086/k6 k6/erp-load.js` |
| Security scan | see `docs/SECURITY_TESTING.md` |
| Java suite | `cd java && mvn test` |
| Unit + property tests | `dotnet test UnitTests/UnitTests.csproj` |
| Mutation testing | `cd UnitTests && dotnet stryker` |
| Coverage gate | `tools/coverage.sh 80` |
| Chaos experiment | `tools/chaos.sh` (stack running) |
| Deploy to Kubernetes | `tools/k8s-deploy.sh v3` (needs `brew install kind kubectl`) |
| Release decision | `tools/release-check.sh`, then `open reports/release.html` |

## Findings
Twelve real issues found and fixed, each guarded by a test: a green load test on a dead API, an unpaged list (2.8 GB to 122 MB), a readiness race, a breakpoint test where the rig broke first, a CSP gap (ZAP), vulnerable and licensed dependencies, a Selenium wait failure, chaos crashes (854 to 0), a Kubernetes deploy that looked green but couldn't serve, weak assertions (mutation 82% to 100%), money as double in test data, and the S3 region rule.

Release decision on 15 Dec 2026: GO, 8 of 8 gates.
