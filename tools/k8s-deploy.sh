#!/usr/bin/env bash
# Build, deploy to local Kubernetes (kind), smoke-test the deployment, roll back if it fails.
# Needs: brew install kind kubectl   (and Docker running)
# Usage: tools/k8s-deploy.sh [tag]        e.g. tools/k8s-deploy.sh v2
set -u
TAG=${1:-v$(date +%H%M%S)}
CLUSTER=qeshowcase
kind get clusters | grep -q "^$CLUSTER$" || kind create cluster --name $CLUSTER
kubectl config use-context kind-$CLUSTER >/dev/null

echo ">>> Build and load image minierp:$TAG"
docker build -q -t minierp:$TAG MiniErp >/dev/null
kind load docker-image minierp:$TAG --name $CLUSTER

echo ">>> Deploy"
sed "s/IMAGE_TAG/$TAG/" k8s/minierp.yaml | kubectl apply -f - >/dev/null
if ! kubectl rollout status deployment/minierp --timeout=180s; then
  echo "!!! Rollout did not become ready: rolling back"; kubectl rollout undo deployment/minierp 2>/dev/null || kubectl scale deployment/minierp --replicas=0; exit 1
fi

echo ">>> Post-deploy smoke tests"
kubectl port-forward svc/minierp 5090:80 >/dev/null 2>&1 &
PF=$!; sleep 3
fail=0
curl -sf http://localhost:5090/health >/dev/null && echo "  PASS health" || { echo "  FAIL health"; fail=1; }
code=$(curl -s -o /dev/null -w "%{http_code}" -X POST http://localhost:5090/api/invoices \
  -H "X-Tenant: smoke" -H "Content-Type: application/json" \
  -d '{"customer":"Smoke","lines":[{"description":"x","quantity":2,"unitPrice":19.99}]}')
[ "$code" = "201" ] && echo "  PASS create invoice (201)" || { echo "  FAIL create invoice ($code)"; fail=1; }
total=$(curl -s http://localhost:5090/api/invoices -H "X-Tenant: smoke" | python3 -c "import sys,json
try: d=json.load(sys.stdin); print(d[-1]['total'] if isinstance(d,list) and d else 'none')
except Exception: print('unreadable')")
[ "$total" = "43.98" ] && echo "  PASS GST total ($total)" || { echo "  FAIL GST total ($total)"; fail=1; }
code=$(curl -s -o /dev/null -w "%{http_code}" http://localhost:5090/api/invoices)
[ "$code" = "401" ] && echo "  PASS tenant header required (401)" || { echo "  FAIL tenant header ($code)"; fail=1; }
kill $PF 2>/dev/null

if [ $fail -ne 0 ]; then
  REVISIONS=$(kubectl rollout history deployment/minierp 2>/dev/null | grep -cE '^[0-9]+')
  if [ "$REVISIONS" -gt 1 ]; then
    echo "!!! Smoke tests failed: rolling back to the previous version"
    kubectl rollout undo deployment/minierp && kubectl rollout status deployment/minierp --timeout=120s
  else
    echo "!!! Smoke tests failed on the FIRST deploy: nothing to roll back to, scaling to 0 so no traffic is served"
    kubectl scale deployment/minierp --replicas=0
  fi
  echo "Logs from the failed version:"; kubectl logs -l app=minierp --tail=20 2>/dev/null | tail -20
  exit 1
fi
echo ">>> Deployment minierp:$TAG verified ($(kubectl get pods -l app=minierp --no-headers | wc -l | tr -d ' ') pods)"
