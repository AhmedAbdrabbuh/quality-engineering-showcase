"""Reads several TRX result files and lists flaky, always-failing and slowest tests."""
import glob, os, sys, xml.etree.ElementTree as ET
from collections import defaultdict

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

def dur(s):
    h, m, sec = s.split(":")
    return int(h) * 3600 + int(m) * 60 + float(sec)

folder = sys.argv[1] if len(sys.argv) > 1 else "flaky-results"
files = sorted(glob.glob(os.path.join(folder, "**", "*.trx"), recursive=True))
if not files:
    sys.exit(f"No .trx files in {folder}")

outcomes, times = defaultdict(list), defaultdict(list)
for f in files:
    for r in ET.parse(f).getroot().iterfind(".//t:UnitTestResult", NS):
        name = r.get("testName")
        outcomes[name].append(r.get("outcome"))
        if r.get("duration"):
            times[name].append(dur(r.get("duration")))

flaky = {n: o for n, o in outcomes.items() if "Passed" in o and "Failed" in o}
broken = {n: o for n, o in outcomes.items() if set(o) == {"Failed"}}

print(f"\n=== {len(files)} runs, {len(outcomes)} tests ===\n")
print(f"FLAKY ({len(flaky)}): passed sometimes, failed sometimes")
for n, o in sorted(flaky.items(), key=lambda kv: kv[1].count("Passed") / len(kv[1])):
    rate = 100 * o.count("Passed") / len(o)
    print(f"  {rate:5.1f}% pass  {n}")
print(f"\nALWAYS FAILING ({len(broken)}): a real bug or broken test, not flakiness")
for n in sorted(broken):
    print(f"  {n}")
print("\nSLOWEST (average seconds)")
for n, t in sorted(times.items(), key=lambda kv: -sum(kv[1]) / len(kv[1]))[:5]:
    print(f"  {sum(t)/len(t):6.2f}s  {n}")
print("\nNext step: quarantine flaky tests with a ticket, fix the cause, never add blanket retries.")
