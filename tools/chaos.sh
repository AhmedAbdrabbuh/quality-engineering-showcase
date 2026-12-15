#!/usr/bin/env bash
# Chaos experiment: inject database faults with Toxiproxy while k6 keeps steady load.
#   0:00-0:45  baseline (healthy)
#   0:45-1:30  +500 ms latency on every database call
#   1:30-2:15  database connection cut completely
#   2:15-3:00  recovered
# Needs the Docker stack running.
set -u
T=http://localhost:8474/proxies/postgres
reset() { curl -s -X DELETE $T/toxics/latency >/dev/null; curl -s -X POST $T -d '{"enabled":true}' >/dev/null; }
reset
k6 run --out influxdb=http://localhost:8086/k6 --summary-export=k6/chaos-results.json k6/chaos.js &
K6=$!
sleep 45;  echo ">>> CHAOS: +500ms database latency";  curl -s -X POST $T/toxics -d '{"name":"latency","type":"latency","attributes":{"latency":500}}' >/dev/null
sleep 45;  echo ">>> CHAOS: database connection cut";   curl -s -X DELETE $T/toxics/latency >/dev/null; curl -s -X POST $T -d '{"enabled":false}' >/dev/null
sleep 45;  echo ">>> RECOVERY: database restored";       reset
wait $K6
echo "Watch it in Grafana (http://localhost:3000) and in Jaeger traces (http://localhost:16686)."
