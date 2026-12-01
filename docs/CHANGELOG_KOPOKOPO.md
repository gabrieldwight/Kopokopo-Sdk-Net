# KopoKopo API Audit Changelog

## Scan Date

2026-12-02

## Detected Status

`UPDATES_DETECTED`

The official API reference and developer guides were reachable. The audit found a webhook API version and payload mismatch that is corrected in this scan.

## Audit Diff

| Endpoint / Area | Status | Field or Behavior Changes |
|---|---|---|
| `oauth/*` | `MATCHED` | OAuth 2 client credentials and bearer authorization; existing request/response and token endpoints remain aligned |
| `api/v2/webhook_subscriptions` | `MODIFIED_SCHEMA` | Endpoint corrected from `/api/v1/` to `/api/v2/`; added optional `enable_daraja_payload` field |
| Webhook event types | `MODIFIED_SCHEMA` | Added `b2b_transaction_reversed`, `card_transaction_received`, `card_transaction_voided`, and `card_transaction_reversed` |
| Webhook scope reference | `MODIFIED_SCHEMA` | `scope_reference` is required for `till` scope and optional for `company` scope |
| Webhook success response | `MODIFIED_SCHEMA` | HTTP 201 returns the subscription URL in the `Location` header; SDK now returns that location |
| `api/v1/incoming_payments` | `NO_LOCAL_DIFF` | Existing local endpoint and payload pattern unchanged from the documented API |
| `api/v1/pay_recipients` | `NO_LOCAL_DIFF` | Existing local endpoint and payload pattern unchanged from the documented API |
| `api/v1/payments` | `NO_LOCAL_DIFF` | Existing local endpoint and payload pattern unchanged from the documented API |
| `api/v1/settlement_transfers` | `NO_LOCAL_DIFF` | Existing local endpoint and payload pattern unchanged from the documented API |
| `api/v1/polling` | `NO_LOCAL_DIFF` | Existing local endpoint and payload pattern unchanged from the documented API |
| `api/v1/transaction_sms_notifications` | `NO_LOCAL_DIFF` | Existing local endpoint and payload pattern unchanged from the documented API |
| Transient HTTP handling | `IMPLEMENTED` | GET and POST requests retry HTTP 500, 502, 503, and 504, plus `HttpRequestException`, using exponential backoff |

## Changelog Updates

- Updated webhook creation to the official `/api/v2/webhook_subscriptions` endpoint.
- Added `EnableDarajaPayload` to `WebhookSubscriptionRequest` and updated event type constants.
- Made `scope_reference` conditional on `till` scope.
- Updated webhook creation to return the HTTP 201 `Location` header.
- Retained three-attempt transient retry handling with exponential delays.
