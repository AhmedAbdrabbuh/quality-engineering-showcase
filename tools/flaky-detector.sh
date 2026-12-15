#!/usr/bin/env bash
# Runs the suite N times and reports tests that both passed and failed (flaky).
# Usage: tools/flaky-detector.sh [runs] [filter]
#   tools/flaky-detector.sh 5
#   tools/flaky-detector.sh 10 "TestCategory=smoke"
set -u
RUNS=${1:-5}
FILTER=${2:-"TestCategory!=docker"}
OUT=flaky-results
rm -rf "$OUT"; mkdir -p "$OUT"
dotnet build -v q > /dev/null || { echo "Build failed"; exit 1; }
for i in $(seq 1 "$RUNS"); do
  echo "Run $i of $RUNS..."
  dotnet test --no-build --filter "$FILTER" --logger "trx;LogFileName=run$i.trx" --results-directory "$OUT" > /dev/null 2>&1 || true
done
python3 tools/flaky_report.py "$OUT"
