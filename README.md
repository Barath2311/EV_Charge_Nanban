# ChargeNanban

A full-stack community EV charger-sharing web application built with free, open-source tools. Stay hotels, restaurants, shopping markets, and home owners list their chargers. Drivers check whether they can reach their destination, see only reachable verified hosts ranked with a transparent score breakdown, book non-overlapping slots enforced at the database level, start sessions with an on-demand HMAC-SHA256 OTP, verify meter units before a **mock** payment, and leave ratings tied to completed bookings.

> **Honesty notice:** This is a student resume project. There are no production users, revenue, uptime SLAs, or real-world performance benchmarks to claim. Payments are explicitly **MOCK** (no card details or real money are ever handled).

## Tech Stack (Free Tools Only)
- **Frontend:** React 19, Vite 6, React Router, Leaflet + OpenStreetMap
- **Backend:** .NET 10 Web API, Entity Framework Core 10, Npgsql + NetTopologySuite
- **Database:** PostgreSQL 16 + PostGIS 3.4 (via Docker Compose)
- **Routing:** OSRM public driving API (cached, with Haversine straight-line fallback)
- **Testing:** xUnit (`ChargeNanban.Tests`)

## Implemented Features
1. **Auth & Role-Based Access (`driver`, `host`, `admin`):**
   - JWT stored in an `HttpOnly` cookie (`SameSite=Lax`, `Secure` outside local dev).
   - Public registration permits only `driver` and `host`; initial `admin` is seeded from `.env` / environment variables.
   - Generic login error message to prevent email enumeration; ASP.NET `PasswordHasher` (PBKDF2 with random salt).
2. **Host Listings CRUD:**
   - Fields: `host_type` (`hotel`, `restaurant`, `market`, `home`), Leaflet pin picker (`geography(Point, 4326)`), `charger_kw`, `plug_type`, `price_per_kwh` (INR), 24-hour or local `open_time`/`close_time` (supports overnight hours, `Asia/Kolkata`).
   - Ownership checks prevent cross-host edits; editing core physical/location details resets verified listings to `pending`.
3. **Admin Host Verification:**
   - Summary counts, oldest-first FIFO pending queue, Approve / Reject with reason, direct OpenStreetMap pin verification link.
4. **Map Search & Filters:**
   - Only `verified` and `active` hosts appear publicly.
   - PostGIS `ST_DWithin` radius search backed by a GiST spatial index, with filters for `host_type`, `plug_type`, `minKw`, `maxPrice`, and `openNow`.
   - **Home-host privacy:** deterministic SHA-256 coordinate offset (~180–280 m) publicly; exact address revealed only after booking confirmation.
5. **Range Check & OSRM Routing:**
   - `available_kWh = battery_capacity_kWh * (current_pct / 100)`
   - `reserve_kWh = battery_capacity_kWh * 0.10`
   - `reachable_km = max(0, (available_kWh - reserve_kWh) * efficiency)`
   - `needed_kWh = (distance + detour) / efficiency + reserve_kWh`
   - Flags `requiresMultipleStops` when `needed_kWh > battery_capacity_kWh`.
   - `estimated_charging_hours = shortfall_kWh / (charger_kW * 0.9)` (constant-rate assumption).
6. **Reachable Host Ranking:**
   - Excludes hosts beyond `reachable_km`; clearly reports when none are reachable.
   - Shortlists top 8 candidates via Haversine before calling cached OSRM for road detour.
   - Min-max normalized weighted score: Detour (30%), Speed (25%), Price (20%), Rating with neutral prior `3.5/5` for new hosts (15%), Availability (10%).
7. **Bookings with DB-Level Overlap Prevention:**
   - PostgreSQL `EXCLUDE USING gist` constraint (`no_overlapping_bookings`) with `btree_gist`, half-open `[)` range (allows back-to-back slots), and partial `WHERE (status IN ('confirmed', 'active'))` (cancelled/expired free the slot).
   - Catches SQLSTATE `23P01` and returns `409 Conflict`.
   - Rejects past bookings and slots outside host operating hours; snapshots `price_per_kwh`.
   - 15-minute no-show expiry (background timer + lazy sweep before reads/creates).
8. **OTP Session, Units Verification & MOCK Payment:**
   - On-demand CSPRNG 6-digit OTP generated when driver taps **Show OTP** near start time (`[start - 15m, start + 15m]`).
   - Stored only as `HMAC-SHA256(Otp:HmacSecret, "{bookingId}:{otp}")`; verified using `CryptographicOperations.FixedTimeEquals`; 5-attempt limit; one-time use.
   - Host enters `units_kwh` at session end; warns if it exceeds `charger_kW * session_hours`.
   - Driver must **confirm** (or **dispute**, blocking payment) before completing a **MOCK** payment (`MOCK-YYYYMMDD-...`).
9. **Verified Ratings:**
   - One rating (1–5 + optional comment) per **completed** booking (`UNIQUE(booking_id)`).
   - Recomputes `avg_rating` and `rating_count` transactionally from source-of-truth rows.

## Prerequisites
- Docker Desktop
- .NET 10 SDK
- Node.js 20+ and npm

## Local Setup & Run
1. Copy env templates and fill in strong local values in `.env` (never commit `.env`):
   ```powershell
   Copy-Item .env.example .env
   Copy-Item frontend/.env.example frontend/.env
   ```
   Ensure `POSTGRES_PASSWORD` matches the password in `ConnectionStrings__DefaultConnection`, and both `Jwt__Key` and `Otp__HmacSecret` are separate 32+ character strings.
2. Start PostgreSQL + PostGIS:
   ```powershell
   docker compose up -d
   ```
3. Apply EF Core migrations:
   ```powershell
   dotnet ef database update --project backend/src/ChargeNanban.Api
   ```
4. Start the backend API (`http://localhost:5083`):
   ```powershell
   dotnet run --project backend/src/ChargeNanban.Api
   ```
5. Start the frontend (`http://localhost:5173`):
   ```powershell
   cd frontend
   npm install
   npm run dev
   ```

## Running Tests
```powershell
# All unit tests + Postgres overlap tests (when Docker DB is running and migrated)
dotnet test backend/ChargeNanban.slnx

# Specifically run the real PostgreSQL EXCLUDE constraint & concurrency tests
dotnet test backend/ChargeNanban.slnx --filter "FullyQualifiedName~BookingOverlapTests"
```

## Known MVP Limitations (Good Interview Discussion Points)
- **1 listing = 1 charger slot:** Multi-connector stations would split `chargers` into a child table.
- **Constant charging curve:** Real EV charging slows sharply past 80% SoC and is capped by the car's onboard charger limit.
- **Public OSRM server:** Free demo server is rate-limited; production would self-host OSRM or use a managed routing API.
- **Single-session booking payment:** Disputes are recorded and pause payment, without an admin dispute-resolution UI yet.
- **Transitive NuGet warning:** `Microsoft.Bcl.Cryptography 10.0.2` (pulled transitively via `Microsoft.IdentityModel.*`) raises `NU1903`; worth tracking upstream updates.

## Planned Later Phase (Not Yet Built)
- Python FastAPI ML range model trained on **clearly labeled simulated data** (accounting for elevation, HVAC, speed, and temperature).

See [INTERVIEW_GUIDE.md](INTERVIEW_GUIDE.md) for an inch-by-inch walkthrough and mock interview Q&A.
