// Realistic load on our own MiniErp: several tenants creating and listing invoices.
// Needs the Docker stack. Send metrics to Grafana:
//   k6 run --out influxdb=http://localhost:8086/k6 k6/erp-load.js
import http from 'k6/http';
import { check, group } from 'k6';
import { Trend } from 'k6/metrics';

// Guard from the first run: list responses grew without limit (2.8 GB in 4 min).
const listBytes = new Trend('list_response_bytes');

const BASE = __ENV.BASE_URL || 'http://localhost:5080';
const TENANTS = ['acme', 'globex', 'initech', 'umbrella'];

export const options = {
  scenarios: {
    office_hours: {
      executor: 'ramping-arrival-rate',
      startRate: 5, timeUnit: '1s', preAllocatedVUs: 20, maxVUs: 200,
      stages: [
        { target: 20, duration: '1m' },    // morning
        { target: 80, duration: '2m' },    // month-end invoicing peak
        { target: 20, duration: '1m' },
      ],
    },
  },
  thresholds: {
    'http_req_duration{name:create}': ['p(95)<500'],
    'http_req_duration{name:list}': ['p(95)<300'],
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
    list_response_bytes: ['max<40000'],   // 50 invoices is about 15 KB; unbounded lists fail this
  },
};

export default function () {
  const tenant = TENANTS[__ITER % TENANTS.length];
  const headers = { 'Content-Type': 'application/json', 'X-Tenant': tenant };

  group('create invoice', () => {
    const body = JSON.stringify({
      customer: `Customer ${__VU}-${__ITER}`,
      lines: [{ description: 'Licence', quantity: 2, unitPrice: 19.99 }, { description: 'Support', quantity: 1, unitPrice: 5.005 }],
    });
    const res = http.post(`${BASE}/api/invoices`, body, { headers, tags: { name: 'create' } });
    check(res, {
      'created 201': (r) => r.status === 201,
      'total correct': (r) => r.status === 201 && r.json('total') === 49.49,   // business rule under load
    });
  });

  group('list invoices', () => {
    const res = http.get(`${BASE}/api/invoices`, { headers, tags: { name: 'list' } });
    listBytes.add(res.body ? res.body.length : 0);
    check(res, {
      'list 200': (r) => r.status === 200,
      'list is paged (max 50)': (r) => r.status === 200 && r.json().length <= 50,
    });
  });
}
