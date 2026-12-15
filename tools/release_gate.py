"""Release go/no-go: combines every quality signal into one decision page.

Reads whatever results exist (missing inputs show as NOT RUN, which blocks GO):
  tests        TestResults/latest.trx               (dotnet test --logger "trx;LogFileName=latest.trx" --results-directory TestResults)
  db tests     TestResults/docker.trx               (same, with --filter "TestCategory=docker" and LogFileName=docker.trx)
  coverage     reports/coverage/coverage.cobertura.xml   (tools/coverage.sh)
  mutation     StrykerOutput/**/reports/mutation-report.json   (dotnet stryker)
  performance  k6/results.json                       (k6 run --summary-export=k6/results.json k6/erp-load.js)
  resilience   k6/chaos-results.json                 (tools/chaos.sh)
  security     reports/zap-report.json               (ZAP baseline)
  dependencies reports/vulnerable.txt                (dotnet list package --vulnerable --include-transitive > reports/vulnerable.txt)
Usage: python3 tools/release_gate.py && open reports/release.html
"""
import datetime, glob, html, json, os, xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
gates = []   # (area, status PASS/FAIL/NOT RUN, measured, rule)

def add(area, status, measured, rule): gates.append((area, status, measured, rule))

def trx_gate(area, path):
    if not os.path.exists(path): return add(area, "NOT RUN", "-", "0 failures")
    c = ET.parse(path).getroot().find(".//t:Counters", NS)
    total, passed, failed = int(c.get("total")), int(c.get("passed")), int(c.get("failed"))
    add(area, "PASS" if failed == 0 and passed > 0 else "FAIL", f"{passed} passed, {failed} failed of {total}", "0 failures")

trx_gate("Functional tests (UI, API, contract, visual, a11y)", "TestResults/latest.trx")
trx_gate("Database, migration and AWS tests", "TestResults/docker.trx")

cov = "reports/coverage/Cobertura.xml"
if os.path.exists(cov):
    r = ET.parse(cov).getroot(); line = float(r.get("line-rate")) * 100; br = float(r.get("branch-rate")) * 100
    add("Code coverage (MiniErp)", "PASS" if line >= 80 else "FAIL", f"line {line:.1f}%, branch {br:.1f}%", "line >= 80%")
else: add("Code coverage (MiniErp)", "NOT RUN", "-", "line >= 80%")

mut = sorted(glob.glob("UnitTests/StrykerOutput/**/mutation-report.json", recursive=True))
if mut:
    data = json.load(open(mut[-1])); killed = survived = nocov = timeout = 0
    for f in data["files"].values():
        for m in f["mutants"]:
            s = m["status"]
            killed += s == "Killed"; survived += s == "Survived"; nocov += s == "NoCoverage"; timeout += s == "Timeout"
    detected = killed + timeout; valid = detected + survived + nocov
    score = 100 * detected / valid if valid else 0
    add("Mutation score (test quality)", "PASS" if score >= 75 else "FAIL", f"{score:.1f}% ({survived} survived, {nocov} uncovered)", "score >= 75%")
else: add("Mutation score (test quality)", "NOT RUN", "-", "score >= 75%")

def k6_gate(area, path, rule):
    if not os.path.exists(path): return add(area, "NOT RUN", "-", rule)
    m = json.load(open(path))["metrics"]
    # In k6's --summary-export file, a threshold's value is true when it was BREACHED.
    breached = [f"{name} {expr}" for name, v in m.items() for expr, hit in (v.get("thresholds") or {}).items() if hit is True]
    p95 = m.get("http_req_duration", {}).get("p(95)")
    measured = f"p95 {p95:.1f} ms" if p95 is not None else "-"
    bad = breached
    add(area, "FAIL" if bad else "PASS", measured + (f"; breached: {', '.join(bad)}" if bad else ""), rule)

k6_gate("Performance (month-end load)", "k6/results.json", "all k6 thresholds met")
k6_gate("Resilience (database chaos)", "k6/chaos-results.json", "no hangs, no 500s under DB faults")

zap = "reports/zap-report.json"
if os.path.exists(zap):
    risks = {"3": 0, "2": 0, "1": 0, "0": 0}
    for site in json.load(open(zap)).get("site", []):
        for a in site.get("alerts", []): risks[a.get("riskcode", "0")] += 1
    add("Security scan (OWASP ZAP)", "PASS" if risks["3"] == 0 and risks["2"] == 0 else "FAIL",
        f"High {risks['3']}, Medium {risks['2']}, Low {risks['1']}, Info {risks['0']}", "0 High, 0 Medium")
else: add("Security scan (OWASP ZAP)", "NOT RUN", "-", "0 High, 0 Medium")

vul = "reports/vulnerable.txt"
if os.path.exists(vul):
    bad = "has the following vulnerable packages" in open(vul).read()
    add("Vulnerable dependencies", "FAIL" if bad else "PASS", "found" if bad else "none", "none")
else: add("Vulnerable dependencies", "NOT RUN", "-", "none")

blocking = [g for g in gates if g[1] != "PASS"]
decision = "GO" if not blocking else "NO-GO"
colour = {"PASS": "#2f855a", "FAIL": "#c53030", "NOT RUN": "#b7791f"}
rows = "".join(f"<tr><td>{html.escape(a)}</td><td style='color:{colour[s]};font-weight:bold'>{s}</td><td>{html.escape(m)}</td><td>{html.escape(r)}</td></tr>" for a, s, m, r in gates)
os.makedirs("reports", exist_ok=True)
open("reports/release.html", "w").write(f"""<!doctype html><html lang="en"><head><meta charset="utf-8"><title>Release decision</title>
<style>body{{font-family:Arial,sans-serif;margin:32px;color:#1f2933}}table{{border-collapse:collapse;width:100%}}
td,th{{padding:8px 12px;border-bottom:1px solid #d9e2ec;text-align:left}}th{{background:#f0f4f8}}
.decision{{font-size:40px;font-weight:bold;color:{'#2f855a' if decision == 'GO' else '#c53030'}}}</style></head><body>
<h1>Release decision: MiniErp</h1><p>{datetime.datetime.now():%Y-%m-%d %H:%M}</p>
<p class="decision">{decision}</p>
<p>{len(gates) - len(blocking)} of {len(gates)} gates passed.{' Blocking: ' + html.escape(', '.join(g[0] for g in blocking)) if blocking else ''}</p>
<table><tr><th>Gate</th><th>Status</th><th>Measured</th><th>Rule</th></tr>{rows}</table>
<p>Rule: every gate must PASS. NOT RUN counts as blocking, because missing evidence is not a pass.</p></body></html>""")
print(f"{decision}: {len(gates) - len(blocking)} of {len(gates)} gates passed")
for a, s, m, r in gates: print(f"  {s:8} {a}: {m}")
