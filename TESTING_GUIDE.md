# API Monetization Gateway - Comprehensive Testing Guide

This guide details exactly how to test every feature of the API Monetization Gateway, from authentication and rate limiting to billing and dynamic tiers.

## Step 1: Initial Setup

Since you already have SQL Server and Redis running via Docker:
1. Ensure your connection strings in `docker-compose.yml` (or `appsettings.json`) match your running instances (username, password, and ports).
2. Start the Gateway by running:
   ```bash
   docker-compose up -d --build
   ```
   *Note: This will automatically execute Entity Framework Core migrations and insert all mock seed data into your SQL Server database.*

3. The API will be accessible at: `http://localhost:8080/`
4. **Swagger UI** for easy testing is available at: `http://localhost:8080/swagger/`

---

## Step 2: Test Authentication

All protected endpoints require the **X-Api-Key** header. The database was seeded with a mock account on the **Pro Tier**.
* **Mock Customer ID**: `4b5c719e-4b68-450a-9d33-4ab6de061f00`
* **Mock API Key**: `sk_test_123`

### Test Missing API Key
1. Make a request to a protected endpoint without the header.
   ```bash
   curl -i http://localhost:8080/api/proxy/weather
   ```
   **Expected Result**: `401 Unauthorized` with JSON error "MISSING_API_KEY".

### Test Invalid API Key
1. Send a request with a fake key.
   ```bash
   curl -i -H "X-Api-Key: wrong_key" http://localhost:8080/api/proxy/weather
   ```
   **Expected Result**: `401 Unauthorized` with JSON error "INVALID_API_KEY".

### Test Valid API Key
1. Send a request with the mocked API Key.
   ```bash
   curl -i -H "X-Api-Key: sk_test_123" http://localhost:8080/api/proxy/weather
   ```
   **Expected Result**: `200 OK` and a payload containing the Customer ID and mock weather data.
   *Observe the custom Response Headers:* `X-RateLimit-Limit`, `X-RateLimit-Remaining`, `X-Quota-Limit`, and `X-Quota-Remaining`.

---

## Step 3: Test Rate Limiting

The seed account is on the **Pro Tier** (10 Requests per second / 100,000 requests per month).
Let's downgrade them to the **Free Tier** (2 Requests per second / 100 requests per month) to easily trigger a rate limit.

### 1. Downgrade to Free Tier
Use the `PUT` endpoint to change the customer's tier dynamically.
* **Customer ID**: `4b5c719e-4b68-450a-9d33-4ab6de061f00`
* **Free Tier ID**: `00000000-0000-0000-0000-000000000001`

```bash
curl -X PUT http://localhost:8080/api/customers/4b5c719e-4b68-450a-9d33-4ab6de061f00/tier \
     -H "Content-Type: application/json" \
     -d '{"tierId": "00000000-0000-0000-0000-000000000001"}'
```
**Expected Result**: `200 OK` showing Customer tier updated.

### 2. Trigger the `429 Too Many Requests` limit
We now have a 2-request-per-second limit. Fire off 3 requests instantly in your terminal:
```bash
curl -i -H "X-Api-Key: sk_test_123" http://localhost:8080/api/proxy/weather &
curl -i -H "X-Api-Key: sk_test_123" http://localhost:8080/api/proxy/weather &
curl -i -H "X-Api-Key: sk_test_123" http://localhost:8080/api/proxy/weather &
```

**Expected Result**: The first two should return `200 OK`. The third will return `429 Too Many Requests` with a "Rate limit (req/s) exceeded" message and a `Retry-After` header.

---

## Step 4: Registering a New User (Testing API Key Issuance)

1. Register a new customer via `POST /api/customers/register`.
```bash
curl -X POST http://localhost:8080/api/customers/register \
     -H "Content-Type: application/json" \
     -d '{
           "name": "Testing Client",
           "email": "test@example.com",
           "tierId": "00000000-0000-0000-0000-000000000002"
         }'
```
**Expected Result**: `201 Created`. The payload will contain a brand new securely generated API Key (e.g., `sk_...`). *Copy this key! It is hashed in the database immediately and cannot be retrieved.*
2. Attempt to hit `/api/proxy/news` with your newly minted key!

---

## 📊 Step 5: Test Usage Tracking Log

Every `200 OK` response triggers an asynchronous fire-and-forget background task that logs the usage to the database.
Check what you've consumed so far by requesting the logs for the mock user:

```bash
curl -i http://localhost:8080/api/usage/4b5c719e-4b68-450a-9d33-4ab6de061f00/logs?page=1&pageSize=10
```
**Expected Result**: You will see an array of objects showing IP addresses, endpoints `/api/proxy/weather`, status codes `200`, and response latencies in milliseconds.

---

## Step 6: Test Automated Billing/Invoicing

Billing operates on a monthly aggregation schedule via the `BillingWorker` (which runs at 02:00 on the 1st of the month). We can trigger it manually for testing.

### 1. Trigger the Billing Job Manually
```bash
curl -X POST "http://localhost:8080/api/usage/trigger-billing-job?year=2024&month=3"
```
**Expected Result**: `200 OK` - Billing job process initiated. The worker threads through all raw logs for March 2024 and aggregates them.

### 2. View the resulting Monthly Summary
```bash
curl -i http://localhost:8080/api/usage/4b5c719e-4b68-450a-9d33-4ab6de061f00/billing/2024/3
```
**Expected Result**: You'll receive a pre-computed JSON ledger containing:
- `totalRequests` made that month.
- `billedAmountUsd` calculated against that Customer's specific Tier Price.
- `endpointBreakdownJson` showing exactly how many requests were sent to `/weather`, `/news`, etc.
