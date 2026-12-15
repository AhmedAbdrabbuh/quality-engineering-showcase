// Scale scenario: step the load up, compare against a stored baseline, and fail on regression.
// Run: k6 run --summary-export=k6/results.json k6/scale.js
import http from 'k6/http';
import { check } from 'k6';
import { Trend } from 'k6/metrics';

const listTime = new Trend('posts_list_ms', true);

export const options = {
  scenarios: {
    step_up: {
      executor: 'ramping-arrival-rate',   // fixed requests/sec, independent of response time
      startRate: 5, timeUnit: '1s', preAllocatedVUs: 20, maxVUs: 50,
      stages: [
        { target: 5, duration: '30s' },   // baseline load
        { target: 20, duration: '30s' },  // 4x load
        { target: 40, duration: '30s' },  // 8x load: where does it bend?
      ],
    },
  },
  thresholds: {
    // Baseline agreed with the team; breaching it fails the pipeline.
    posts_list_ms: ['p(95)<800', 'p(99)<1500'],
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
  },
};

export default function () {
  const res = http.get('https://jsonplaceholder.typicode.com/posts', { tags: { endpoint: 'list' } });
  listTime.add(res.timings.duration);
  check(res, { 'status 200': (r) => r.status === 200 });
}
