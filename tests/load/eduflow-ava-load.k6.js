import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
  stages: [
    { duration: '20s', target: 10 }, // Warm-up
    { duration: '45s', target: 25 }, // Carga sustentada
    { duration: '15s', target: 50 }, // Spike test
    { duration: '15s', target: 0 }   // Cool-down
  ],
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{endpoint:health}': ['p(95)<100', 'p(99)<200'],
    'http_req_duration{endpoint:catalog}': ['p(95)<200', 'p(99)<350'],
    'http_req_duration{endpoint:plugins}': ['p(95)<150', 'p(99)<250']
  }
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';

export default function () {
  const healthRes = http.get(`${BASE_URL}/health/ready`, { tags: { endpoint: 'health' } });
  check(healthRes, {
    'health/ready retornou 200': (r) => r.status === 200,
    'X-Correlation-ID presente': (r) => Boolean(r.headers['X-Correlation-Id'] || r.headers['x-correlation-id'])
  });

  const catalogRes = http.get(`${BASE_URL}/api/courses`, { tags: { endpoint: 'catalog' } });
  check(catalogRes, {
    'catalogo retornou 200': (r) => r.status === 200
  });

  const pluginsRes = http.get(`${BASE_URL}/api/plugins`, { tags: { endpoint: 'plugins' } });
  check(pluginsRes, {
    'plugins retornou 200': (r) => r.status === 200
  });

  sleep(0.5);
}
