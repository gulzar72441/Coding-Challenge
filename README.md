# API Monetization Gateway

This repository contains a full ASP.NET Core solution for a programmable API Monetization Gateway, designed to sit between external consumers and internal services to enforce access control, usage tracking, and tiered billing.

## 🚀 Features implemented
1. **Dynamic Tier System**: Free and Pro tiers configurable via API at runtime without code changes.
2. **Distributed Rate Limiting**: Redis-backed with Lua scripting for exact per-second rate limits and atomic monthly quota tracking. Falls back to an in-memory equivalent if Redis goes down.
3. **Usage Tracking**: Fire-and-forget logging for every proxied request (captures ID, endpoint, status code, latency).
4. **Automated Billing Job**: A Hangfire background job runs monthly to aggregate usage logs into a summarized billing table.
5. **Secure Authentication**: Keys are cryptographically generated and stored as SHA-256 hashes for security.

## 🐳 Running with Docker

1. Ensure Docker Desktop or Engine is running.
2. Run the provided Docker Compose configuration:
   ```bash
   docker-compose up --build -d
   ```
3. The API Gateway will be available at `http://localhost:8080`.
4. Swagger UI documentation is available at `http://localhost:8080/swagger`. Note that in `Production` (Docker), Swagger is typically disabled, but it is left on for this challenge to make testing easy. **Make sure to change `ASPNETCORE_ENVIRONMENT=Development` in `docker-compose.yml` if Swagger doesn't load.**

---

## 📝 Challenge Answers

### 1. How did I analyze and understand the problem?
I started by identifying the core functional requirements from the brief: Authentication, Rate Limiting, Monthly Quotas, API Tracking, and a Billing Summary mechanism.
I mapped these to domain entities (Customers, API Users, Tiers, Usage Logs). I realized the system needs exceptionally low latency because an API gateway adds overhead to every request. Hence, caching (Redis) and fire-and-forget tracking were immediate priorities.

### 2. What technologies or approaches did I use and why?
- **ASP.NET Core 8 Web API**: Provides excellent top-tier performance for building high-throughput middleware gateways.
- **Redis & Lua Scripts**: Used for rate-limiting. Storing tokens and expiring keys natively in Redis via Lua is atomic and fast — avoiding race conditions inherently present when scaled horizontally.
- **Entity Framework Core (SQLite)**: Used for easy bootstrapping without requiring a massive external relational DB setup, while preserving identical LINQ behaviors.
- **Hangfire**: Used to reliably orchestrate the monthly billing aggregation job. It handles retries internally and fits neatly into ASP.NET Core.
- **xUnit, Moq, FluentAssertions**: For writing clean and highly-readable unit and integration tests.

### 3. What challenges did I face during development?
- **Ensuring extreme performance in middleware**: Checking a database for an API key on every request is too slow. While the current challenge code does this via EF for simplicity, I offset this by ensuring the rate limit hits Redis.
- **Handling Redis outages**: I implemented an `InMemoryRateLimitService` fallback so the API gateway can fail open or continue enforcing limits on a single-node basis if the Redis connection drops, preserving availability.
- **Integration testing state isolation**: Simulating the end-to-end flow with Entity Framework InMemory databases occasionally led to issues with scoped isolation (e.g., retrieving the API key state). I had to orchestrate the seed data carefully.

### 4. How can the solution be improved further?
- **Implement a distributed Cache for API Keys (MemoryCache + Redis)**: Adding an `IDistributedCache` layer before the database lookup for API key validation would massively reduce DB I/O.
- **Message Queues for Logging**: Moving `ApiUsageLog` inserts over to an asynchronous message bus (like RabbitMQ or Kafka) rather than saving them in fire-and-forget tasks in the same web process.
- **API Definition & Routing**: The proxy endpoints are currently mocked in a Controller. A true gateway would likely integrate with YARP (Yet Another Reverse Proxy) for dynamic route mapping to internal microservices.
