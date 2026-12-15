"""Turns a TRX result file into an HTML quality report and keeps a run history for trends.
Usage:
  dotnet test --logger "trx;LogFileName=latest.trx" --results-directory TestResults
  python3 tools/report.py TestResults/latest.trx
  open reports/index.html
"""
import datetime, html, json, os, sys, xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
trx = sys.argv[1] if len(sys.argv) > 1 else "TestResults/latest.trx"
os.makedirs("reports", exist_ok=True)

def dur(s):
    h, m, sec = s.split(":")
    return int(h) * 3600 + int(m) * 60 + float(sec)

results = []
for r in ET.parse(trx).getroot().iterfind(".//t:UnitTestResult", NS):
    msg = r.find(".//t:Message", NS)
    results.append({"name": r.get("testName"), "outcome": r.get("outcome"),
                    "secs": dur(r.get("duration", "0:0:0")), "message": msg.text if msg is not None else ""})

passed = sum(r["outcome"] == "Passed" for r in results)
failed = sum(r["outcome"] == "Failed" for r in results)
other = len(results) - passed - failed
executed = passed + failed
rate = 100 * passed / executed if executed else 0
total_secs = sum(r["secs"] for r in results)

hist_path = "reports/history.json"
history = json.load(open(hist_path)) if os.path.exists(hist_path) else []
history.append({"when": datetime.datetime.now().strftime("%Y-%m-%d %H:%M"), "passed": passed,
                "failed": failed, "other": other, "rate": round(rate, 1), "secs": round(total_secs, 1)})
history = history[-20:]
json.dump(history, open(hist_path, "w"), indent=1)

bars = "".join(
    f'<g><rect x="{i*36+10}" y="{110-h["rate"]}" width="26" height="{h["rate"]}" fill="{"#2f855a" if h["failed"]==0 else "#c53030"}"/>'
    f'<text x="{i*36+23}" y="125" font-size="9" text-anchor="middle">{i+1}</text></g>'
    for i, h in enumerate(history))
slow = sorted(results, key=lambda r: -r["secs"])[:10]
fails = [r for r in results if r["outcome"] == "Failed"]

page = f"""<!doctype html><html lang="en"><head><meta charset="utf-8"><title>Quality report</title>
<style>body{{font-family:Arial,sans-serif;margin:32px;color:#1f2933}}.cards{{display:flex;gap:16px}}
.card{{padding:16px 20px;border-radius:6px;background:#f0f4f8;min-width:120px}}.card b{{display:block;font-size:28px}}
table{{border-collapse:collapse;margin-top:8px}}td,th{{padding:6px 12px;border-bottom:1px solid #d9e2ec;text-align:left}}
.fail{{color:#c53030}}</style></head><body>
<h1>Quality report</h1><p>{html.escape(history[-1]["when"])} · source: {html.escape(trx)}</p>
<div class="cards"><div class="card"><b>{rate:.1f}%</b>pass rate</div><div class="card"><b>{passed}</b>passed</div>
<div class="card"><b class="fail">{failed}</b>failed</div><div class="card"><b>{other}</b>skipped / inconclusive</div>
<div class="card"><b>{total_secs:.0f}s</b>test time</div></div>
<h2>Pass rate, last {len(history)} runs</h2><svg width="{max(len(history)*36+20,200)}" height="135" role="img" aria-label="Pass rate trend">{bars}</svg>
<h2>Failures ({len(fails)})</h2><table><tr><th>Test</th><th>Message</th></tr>
{"".join(f"<tr><td>{html.escape(r['name'])}</td><td class='fail'>{html.escape((r['message'] or '')[:200])}</td></tr>" for r in fails) or "<tr><td colspan=2>None</td></tr>"}
</table><h2>Slowest tests</h2><table><tr><th>Test</th><th>Seconds</th></tr>
{"".join(f"<tr><td>{html.escape(r['name'])}</td><td>{r['secs']:.2f}</td></tr>" for r in slow)}</table></body></html>"""
open("reports/index.html", "w").write(page)
print(f"Report written: reports/index.html  ({passed} passed, {failed} failed, {rate:.1f}% pass rate)")
