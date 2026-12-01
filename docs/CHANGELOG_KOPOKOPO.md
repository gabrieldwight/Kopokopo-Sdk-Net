# KopoKopo API Audit Changelog

## Scan Date

2026-12-02

## Detected Status

`SCAN_INCOMPLETE`

The official documentation portals could not be reached from the current automated session because interactive network approval was unavailable. No public-portal endpoint or schema changes are asserted, and this scan must not be represented as an API compatibility certification.

## Audit Diff

| Endpoint / Area | Status | Field or Behavior Changes |
|---|---|---|
| `oauth/*` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local endpoint definitions remain unchanged |
| `api/v1/webhook_subscriptions` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| `api/v1/incoming_payments` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| `api/v1/pay_recipients` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| `api/v1/payments` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| `api/v1/settlement_transfers` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| `api/v1/polling` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| `api/v1/transaction_sms_notifications` | `AUDIT_NOT_CONFIRMED` | Portal metadata unavailable; local models remain unchanged |
| Transient HTTP handling | `IMPLEMENTED` | GET and POST requests now retry HTTP 500, 502, 503, and 504, plus `HttpRequestException`, using exponential backoff |

## Changelog Updates

- Added three-attempt transient retry handling in the SDK client and DI registration paths.
- Retry delays are exponential and capped by the built-in three-attempt limit.
- No official KopoKopo or K2 KopoKopo endpoint/version change could be verified during this run.
