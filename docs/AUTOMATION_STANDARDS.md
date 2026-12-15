# Automation standards

Short, enforceable rules every team follows. Reviewed in pull requests.

## Structure
- One page object per screen or component in `Pages/`. Tests never use raw selectors for shared screens.
- Selectors: `data-test` attributes or `GetByRole` first. No XPath on layout, no CSS on styling classes.
- Every test inherits `BaseTest` (UI) or `PlaywrightTest` (API).

## Writing tests
- One behaviour per test, named `Thing_Condition_Expected`.
- No `Thread.Sleep` or fixed waits. Use Playwright auto-waits and web-first assertions (`Expect(...)`).
- Each test creates its own data with `TestEnv.RunId` and cleans up. No order dependencies.
- Push checks down: if the API can prove it, test the API, and keep UI tests for user journeys.

## Categories
| Category | Runs | Purpose |
| --- | --- | --- |
| smoke | every push | fast confidence, under 5 minutes |
| regression | nightly and before release | full coverage |
| api | with smoke and regression | contract and behaviour below the UI |
| a11y | nightly | WCAG checks, critical issues block |
| incident | regression | guards from post-incident reviews |

## Flaky tests
- A test that fails without a code change is flaky. Raise a ticket, tag it `quarantine`, fix within the sprint.
- Never add blanket retries to hide flakiness.

## Evidence
- Failed UI tests attach a Playwright trace automatically.
- Results are published per environment as TRX artefacts.
