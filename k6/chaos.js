// Steady load while chaos is injected (run via tools/chaos.sh).
// Phases are driven by the script; k6 just keeps a constant 20 requests/sec for 3 minutes.
import http from 'k6/http';
import { check } from 'k6';

const BASE = __ENV.BASE_URL || 'http://localhost:5080';

export const options = {
  scenarios: {
    steady: { executor: 'constant-arrival-rate', rate: 20, timeUnit: '1s', duration: '3m',
              preAllocatedVUs: 20, maxVUs: 300 },
  },
  thresholds: {
    // What we promise users even when the database misbehaves:
    'http_req_duration': ['p(95)<2000'],                     // never hang
    'checks{check:"no 500s"}': ['rate>0.99'],                // fail cleanly, never crash
  },
};

export default function () {
  const res = http.get(`${BASE}/api/invoices?pageSize=10`, { headers: { 'X-Tenant': 'acme' }, timeout: '10s' });
  check(res, {
    'ok or clean 503': (r) => r.status === 200 || r.status === 503,
    'no 500s': (r) => r.status !== 500,
  });
}
