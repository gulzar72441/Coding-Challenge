# API Monetization Gateway
This repository contains a full ASP.NET Core solution for a programmable API Monetization Gateway, designed to sit between external consumers and internal services to enforce access control, usage tracking, and tiered billing.

## Features implemented
1. **Dynamic Tier System**: Free and Pro tiers configurable via API at runtime without code changes.
2. **Distributed Rate Limiting**: Redis-backed with Lua scripting for exact per-second rate limits and atomic monthly quota tracking. Falls back to an in-memory equivalent if Redis goes down.
3. **Usage Tracking**: Fire-and-forget logging for every proxied request (captures ID, endpoint, status code, latency).
4. **Automated Billing Job**: A native .NET `BackgroundService` Worker runs monthly to aggregate usage logs into a summarized billing table.
5. **Secure Authentication**: Keys are cryptographically generated and stored as SHA-256 hashes for security.

## Running with Docker

1. Ensure Docker Desktop or Engine is running.
2. Run the provided Docker Compose configuration:
   ```bash
   docker-compose up --build -d
   ```
3. The API Gateway will be available at `http://localhost:8080`.
4. Swagger UI documentation is available at `http://localhost:8080/swagger`. Note that in `Production` (Docker), Swagger is typically disabled, but it is left on for this challenge to make testing easy. **Make sure to change `ASPNETCORE_ENVIRONMENT=Development` in `docker-compose.yml` if Swagger doesn't load.**
