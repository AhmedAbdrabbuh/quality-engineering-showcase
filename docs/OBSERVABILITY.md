# Observability: watching a load test live

## Start the stack
```
docker compose -f docker/docker-compose.yml up -d --build
```
- MiniErp API and UI: http://localhost:5080/?tenant=acme
- Grafana: http://localhost:3000 (no login; InfluxDB datasource "k6" preloaded)

## Run k6 with live metrics
```
k6 run --out influxdb=http://localhost:8086/k6 k6/erp-load.js
```
In Grafana: Dashboards > New > Import > ID **2587** (official k6 dashboard) > choose datasource **k6**.

## What to look at
| Panel | Question it answers |
| --- | --- |
| Virtual users vs request rate | Is load what we planned? |
| Response time p95 by `name` (create, list) | Which operation slows first? |
| Errors per second | Does it fail suddenly or degrade? |
| Checks | Is the business rule (total = 49.49) still right under load? |

Also watch the API's own side: `docker stats` for CPU and memory of the `api` and `postgres` containers.
The question is always: is the bottleneck the app, the database, or the load generator?

## Stop
```
docker compose -f docker/docker-compose.yml down
```
