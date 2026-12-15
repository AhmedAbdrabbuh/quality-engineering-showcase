# Incident to coverage playbook

How a production incident or PIR finding becomes permanent assurance.

1. **Read the PIR.** What did the customer see, which component, which release?
2. **Find the gap.** Why didn't existing tests catch it: missing case, wrong layer, no data for that tenant config, no load at that scale?
3. **Pick the cheapest layer that proves it.** API or contract test first, UI only if the bug lives in the journey, k6 if it only appears under load.
4. **Write the test against the broken build first.** It must fail before the fix and pass after.
5. **Name it after the incident** (`INC1042_...`) and add `[Property("Incident", "INC-1042")]` so coverage traces back to the PIR.
6. **Add it to regression**, and to smoke if the impact was severe.
7. **Update this playbook or the standards** if the gap was a process gap, not just a missing test.
8. **Report back** in the PIR: the test name, the layer, and the pipeline it runs in.

Example in this repo: `Tests/IncidentRegressionTests.cs`.
