// k6 load test against JSONPlaceholder public fake API.
// Run: k6 run k6/smoke.js
import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
  stages: [
    { duration: '30s', target: 10 }, // ramp up to 10 virtual users
    { duration: '1m', target: 10 },  // hold
    { duration: '15s', target: 0 },  // ramp down
  ],
  // Thresholds turn the run into pass/fail, so CI can block a slow build.
  thresholds: {
    http_req_duration: ['p(95)<800'],
    http_req_failed: ['rate<0.01'],
  },
};

export default function () {
  const res = http.get('https://jsonplaceholder.typicode.com/posts');
  check(res, {
    'status is 200': (r) => r.status === 200,
    'returns a list': (r) => Array.isArray(r.json()),
  });
  sleep(1);
}
