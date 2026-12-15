# Security testing

| Check | Where | How |
| --- | --- | --- |
| Tenant isolation (cross-tenant read returns 404) | `ErpApiTests.TenantIsolation_OtherTenantCannotSeeInvoice` | API test, real DB |
| Missing tenant header rejected (401) | `ErpApiTests.MissingTenantHeader_Returns401` | API test |
| SQL injection text stored as data | `ErpApiTests.SqlInjectionText_IsStoredAsData` | API test, real DB |
| XSS: script in data shown as text | `ErpUiMockTests.ScriptInCustomerName_IsShownAsTextNotRun` | UI test, mocked API |
| Security headers present | `ErpApiTests.SecurityHeaders_ArePresent` | API test |
| Passive scan (OWASP ZAP baseline) | Docker `zap` service | see below |
| Vulnerable dependencies (direct and transitive) | CI `dependencies` job | `dotnet list package --vulnerable --include-transitive` |

## Run the ZAP baseline scan (only against our own app)
```
docker compose -f docker/docker-compose.yml up -d --build api postgres
docker compose -f docker/docker-compose.yml --profile security run --rm zap
open reports/zap-report.html
```
Never scan systems you don't own or have permission to test.

## ZAP baseline triage (15 Dec 2026)

| Alert | Risk | Decision |
| --- | --- | --- |
| CSP: frame-ancestors, form-action, base-uri not defined (no fallback to default-src) | Medium | Fixed: directives added; asserted in `SecurityHeaders_ArePresent` |
| Cross-Origin-Embedder/Opener/Resource-Policy missing | Low | Fixed: headers added and asserted |
| Permissions-Policy not set | Low | Fixed: camera, microphone, geolocation, payment, usb disabled |
| Storable and cacheable content | Info | Fixed for `/api` (Cache-Control: no-store, tenant data). Static files may be cached: accepted |
| Suspicious comment in app.js | Info | False positive: pattern matched the word "from" in a harmless comment. Accepted |
| Modern web application | Info | No action |

Rule: every alert gets a decision (fix, accept with reason, or false positive), and every fix gets a test so it can't regress.
