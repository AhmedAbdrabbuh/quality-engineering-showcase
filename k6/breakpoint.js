// Breakpoint test: raise the request rate until the system breaks, then stop.
// Target: a local server on your own machine. Never stress-test systems you don't own.
//
// Terminal 1:  python3 k6/local/server.py
// Terminal 2:  k6 run k6/breakpoint.js
import http from 'k6/http';
import { check } from 'k6';

const TARGET = __ENV.TARGET || 'http://localhost:8000/posts.json';

export const options = {
  scenarios: {
    breakpoint: {
      executor: 'ramping-arrival-rate',
      startRate: 10, timeUnit: '1s',
      preAllocatedVUs: 100, maxVUs: 1000,
      stages: [
        { target: 6000, duration: '3m' },   // steady climb from 10 to 6,000 requests/sec
      ],
    },
  },
  thresholds: {
    // abortOnFail stops the test the moment the system is "broken" by our definition.
    http_req_failed: [{ threshold: 'rate<0.05', abortOnFail: true, delayAbortEval: '10s' }],
    http_req_duration: [{ threshold: 'p(95)<500', abortOnFail: true, delayAbortEval: '10s' }],
  },
};

export default function () {
  const res = http.get(TARGET, { timeout: '5s' });
  check(res, {
    'status 200': (r) => r.status === 200,
    'is JSON list': (r) => r.status === 200 && r.body.startsWith('['),
  });
}
