#!/usr/bin/env bash
# Runs every quality signal, then builds the go/no-go page. Needs the Docker stack up.
set -u
mkdir -p reports TestResults
echo ">>> Functional tests";   dotnet test --filter "TestCategory!=docker" --logger "trx;LogFileName=latest.trx" --results-directory TestResults > /dev/null
echo ">>> Docker tests";       dotnet test --filter "TestCategory=docker" --logger "trx;LogFileName=docker.trx" --results-directory TestResults > /dev/null
echo ">>> Coverage";           tools/coverage.sh 80 > /dev/null
echo ">>> Mutation testing";   (cd UnitTests && dotnet stryker > /dev/null)
echo ">>> Dependencies";       dotnet list package --vulnerable --include-transitive > reports/vulnerable.txt 2>&1
echo ">>> Security scan";      docker compose -f docker/docker-compose.yml --profile security run --rm zap > /dev/null 2>&1
echo ">>> Performance (4 min)"; k6 run -q --summary-export=k6/results.json k6/erp-load.js > /dev/null
python3 tools/release_gate.py && open reports/release.html
