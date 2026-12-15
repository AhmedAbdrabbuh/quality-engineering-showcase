#!/usr/bin/env bash
# Code coverage for MiniErp (unit + database/API tests), merged, with a quality gate.
# Usage: tools/coverage.sh [min-line-%]   (default 80). Docker must be running for the API tests.
# Needs: dotnet tool install -g dotnet-reportgenerator-globaltool
set -u
MIN=${1:-80}
rm -rf TestResults/coverage reports/coverage
dotnet test UnitTests/UnitTests.csproj --collect:"XPlat Code Coverage" --settings coverage.runsettings \
  --results-directory TestResults/coverage/unit > /dev/null
dotnet test QeShowcase.csproj --filter "TestCategory=erp|TestCategory=contract|TestCategory=aws" \
  --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults/coverage/api > /dev/null
REPORTS=$(find TestResults/coverage -name coverage.cobertura.xml | paste -sd ';' -)
[ -z "$REPORTS" ] && { echo "No coverage file produced"; exit 1; }
reportgenerator -reports:"$REPORTS" -targetdir:reports/coverage -reporttypes:"Html;TextSummary;Cobertura" > /dev/null
head -20 reports/coverage/Summary.txt
python3 - reports/coverage/Cobertura.xml "$MIN" <<'PY'
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
line, branch, minimum = float(root.get("line-rate")) * 100, float(root.get("branch-rate")) * 100, float(sys.argv[2])
print(f"\nGATE: line {line:.1f}% (min {minimum:.0f}%), branch {branch:.1f}% -> {'PASS' if line >= minimum else 'FAIL'}")
sys.exit(0 if line >= minimum else 1)
PY
