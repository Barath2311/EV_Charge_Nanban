# ChargeNanban — Complete Inch-by-Inch Interview Guide

This guide explains **every layer, file, formula, database constraint, security choice, and test** in ChargeNanban so you can defend every single line in an interview.

---

## 1. The 30-Second Elevator Pitch
> "ChargeNanban is a full-stack EV charger-sharing app built with React, .NET 10 Web API, PostgreSQL + PostGIS, Leaflet/OpenStreetMap, and OSRM. Hotels, restaurants, markets, and home owners list chargers. Drivers check if they can reach their destination with a 10% reserve, see **only reachable verified hosts** ranked with a normalized score breakdown, book non-overlapping slots enforced by a PostgreSQL `EXCLUDE USING gist` constraint, start sessions using an on-demand HMAC-SHA256 OTP, verify units before a mock payment, and leave ratings tied to completed bookings."

---

## 2. End-to-End Request Flow
```text
Browser (React + Vite :5173)
   │  fetch(..., { credentials: 'include' })   <-- sends HttpOnly JWT cookie automatically
   ▼
.NET 10 Web API (:5083)
   ├── JwtBearer Middleware (reads cookie cn_access_token)
   ├── Role Authorization ([Authorize(Roles = "driver|host|admin")])
   ├── Controllers (validate input + check resource ownership!)
   ├── Services (RangeCalculator, HostRanker, OsrmClient, OtpService, PrivacyHelper, AvailabilityHelper)
   ▼
EF Core 10 + Npgsql + NetTopologySuite
   ▼
PostgreSQL 16 + PostGIS 3.4 (Docker :5432)
   ├── postgis    -> geography(Point, 4326) + GiST index + ST_DWithin
   ├── btree_gist -> allows EXCLUDE USING gist combining UUID '=' and tstzrange '&&'
   └── pgcrypto   -> gen_random_uuid()

External (Free, Cached):
   └── OSRM (/route/v1/driving) with IMemoryCache + Haversine straight-line fallback
```

---

## 3. Database Tables & Why Every Constraint Exists

1. **`users`** ([User.cs](backend/src/ChargeNanban.Api/Entities/User.cs))
   - `id` (`uuid`, `gen_random_uuid()`): avoids sequential ID guessing (`/users/1, 2, 3`).
   - `email` (`ix_users_email_unique`): normalized to lowercase in app code; unique DB index handles concurrent signups (`23505 → 409 Conflict`).
   - `role` (`CHECK role IN ('driver', 'host', 'admin')`).

2. **`host_listings`** ([HostListing.cs](backend/src/ChargeNanban.Api/Entities/HostListing.cs))
   - `location` (`geography(Point, 4326)` + **GiST index**): `geography` returns distances in **meters** accurately across Earth's curvature (unlike flat `geometry` degrees!).
   - **Classic trap:** PostGIS stores `(X = longitude, Y = latitude)`; Leaflet uses `[latitude, longitude]`. Centralized in `GeoPointHelper`.
   - `verification_status` (`pending`, `verified`, `rejected`) — public search **always** requires `verified` AND `is_active`.
   - `open_time`, `close_time`, `is_24_hours`, `timezone` (`Asia/Kolkata`) — supports overnight schedules when `close_time < open_time` (e.g., `22:00 → 06:00`).
   - `CHECK` constraints enforce `charger_kw > 0`, `price_per_kwh >= 0`, valid enums, and non-equal open/close times.

3. **`bookings`** ([Booking.cs](backend/src/ChargeNanban.Api/Entities/Booking.cs))
   - **Star of the interview — Database-level overlap prevention:**
     ```sql
     ALTER TABLE bookings
     ADD CONSTRAINT no_overlapping_bookings
     EXCLUDE USING gist (
         host_listing_id WITH =,
         tstzrange(start_time, end_time, '[)') WITH &&
     )
     WHERE (status IN ('confirmed', 'active'));
     ```
     - **Why not just check in C#?** Two drivers hitting `POST /api/bookings` at the exact same millisecond both see "slot is free" and double-book (**race condition**). Postgres enforces it atomically!
     - **Why `'[)'`?** Half-open range means `10:00–11:00` and `11:00–12:00` touch at `11:00` but do **not** overlap — back-to-back bookings succeed!
     - **Why `WHERE (status IN ('confirmed', 'active'))`?** Cancelled and expired bookings immediately free the slot.
     - **How API handles violation:** catches `PostgresException` with SQLSTATE **`23P01`** (`exclusion_violation`) → returns **`409 Conflict`**.
   - `price_per_kwh_snapshot`: protects existing bookings/invoices if a host later changes their rate.
   - All timestamps stored as UTC `timestamptz`.

4. **`charging_sessions`** ([ChargingSession.cs](backend/src/ChargeNanban.Api/Entities/ChargingSession.cs))
   - `booking_id` (`UNIQUE`): strictly 1:1 with a booking.
   - `theoretical_max_kwh` & `exceeds_theoretical_max`: warns when host-entered `units_kwh > charger_kW * session_hours`.
   - `driver_confirmation_status` (`pending`, `confirmed`, `disputed`): MOCK payment is blocked until Driver explicitly confirms.
   - `CHECK (payment_mode = 'MOCK')`: prevents accidental non-mock mode entries.

5. **`ratings`** ([Rating.cs](backend/src/ChargeNanban.Api/Entities/Rating.cs))
   - `booking_id` (`UNIQUE`): guarantees **one review per completed booking** — no fake reviews!
   - `CHECK (score BETWEEN 1 AND 5)`.
   - Recomputes `host_listings.avg_rating` and `rating_count` from `ratings` inside a DB transaction so cached averages never drift.

---

## 4. Core Algorithms (With Worked Numbers)

### Range Check (`RangeCalculator.cs`)
Suppose: Battery = **40 kWh**, Charge = **40%**, Efficiency = **6.5 km/kWh**, Distance = **130 km**, Detour = **13 km**, Charger = **10 kW**.
1. `available_kWh = 40 * (40 / 100) = 16 kWh`
2. `reserve_kWh = 40 * 0.10 = 4 kWh`
3. `reachable_km = max(0, (16 - 4) * 6.5) = 78 km`
   - Any host farther than **78 km** is **excluded**!
4. `needed_kWh = (130 + 13) / 6.5 + 4 = 22 + 4 = 26 kWh`
5. `shortfall_kWh = max(0, 26 - 16) = 10 kWh`
6. `estimated_hours = 10 / (10 * 0.9) = 1.11 hr` (~67 minutes)
7. If `needed_kWh > battery_capacity_kWh` → `requiresMultipleStops = true`.

### Host Ranking (`HostRanker.cs`)
1. Pre-filter verified & active hosts with Haversine (`distance <= reachable_km`) and shortlist the **top 8** by straight-line detour so we don't spam the public OSRM server.
2. Call cached OSRM for road distance & detour (`origin → host + host → dest - direct`). Re-check `road_distance <= reachable_km`.
3. **Min-max normalize** metrics to `[0, 1]` (guarding `max == min → 1.0` to prevent divide-by-zero!):
   - Lower is better (`1 - (x - min)/(max - min)`): **Detour (30%)**, **Price (20%)**
   - Higher is better (`(x - min)/(max - min)`): **Charger Speed (25%)**
   - **Rating (15%)**: uses neutral prior **`3.5 / 5`** (`0.70`) when `rating_count == 0` so new hosts aren't buried at `0.0`.
   - **Availability (10%)**: `1.0` if open at requested time, `0.0` if closed.

---

## 5. Security & Privacy Choices
| Threat | Mitigation in ChargeNanban |
|---|---|
| XSS stealing JWT from `localStorage` | JWT stored in **`HttpOnly`** cookie (`SameSite=Lax`, `Secure` in non-dev). JS cannot read `document.cookie`. |
| Someone signing up as `admin` | Public `/register` allows only `driver`/`host`; initial `admin` seeded from `.env`. |
| User enumeration on login | Identical error `"Invalid email or password."` for both unknown email and wrong password. |
| IDOR (User A editing User B's data) | Every controller verifies `ownerId == currentUserId` / `driverId == currentUserId`. |
| OTP leaked from DB dump or brute-forced | Generated with CSPRNG (`RandomNumberGenerator`), stored only as `HMAC-SHA256(secret, bookingId:otp)`, verified with `FixedTimeEquals`, 5-attempt limit, cleared after one use, window `[start-15m, start+15m]`. |
| Home-host address stalking | Deterministic SHA-256 offset (~180–280 m) publicly — refreshing doesn't leak exact coordinates via averaging! Exact address revealed only after booking confirmation. |
| Re-baiting after Admin approval | Editing location, `host_type`, `plug_type`, `charger_kw`, or address resets `verification_status` back to `pending`. |
| Hardcoded secrets in Git | `.env` in `.gitignore`, `.env.example` committed, API fails fast if `Jwt:Key` or `Otp:HmacSecret` < 32 chars. |

---

## 6. Automated Tests Overview
- `DotEnvLoaderTests`: `.env` parsing, comments, quoted values, OS env var precedence.
- `AuthTests`: JWT claims/signature, blocking `admin` signup, password hashing, `HttpOnly` cookie, duplicate email `409`, generic login error.
- `HostListingsTests`: `GeoPointHelper` lat/lon order, invalid types/hours, `403` cross-host protection, re-verification reset rule.
- `AdminHostsTests`: FIFO queue filtering, owner info, Approve clears old reason, Reject enforces reason, accurate summary counts.
- `SearchAndPrivacyTests`: deterministic home masking, IST daytime/overnight hours, excluding pending/paused/far hosts, combined filters.
- `RangeCalculatorTests`: enough charge, shortfall + detour + 90% factor, below-reserve clamping, multi-stop warning, invalid inputs.
- `HostRankerTests`: unreachable exclusion, empty-reachable message, ranking order, tie handling, neutral prior, detour in `needed_kWh`.
- `BookingRulesTests`: past booking rejected, outside-hours rejected, price snapshot preserved, 15-min no-show expiry boundaries (`14m` vs `16m` vs OTP verified), cancel ownership.
- `BookingOverlapTests` (**Real PostgreSQL**): `23P01 → 409`, back-to-back `[)` allowed, cancelled frees slot, concurrent `Task.WhenAll` lets **only 1 winner** through.
- `SessionAndOtpTests`: per-booking HMAC uniqueness, too-early OTP blocked, wrong OTP attempt tracking, `403` cross-host, hash clearing, max-energy warning, dispute blocks MOCK pay, duplicate pay `409`.
- `RatingsTests`: blocks non-completed bookings, blocks other driver, computes accurate host average across multiple reviews, duplicate rating `409`.

---

## 7. Mock Interview Q&A (Practice These Out Loud!)

**Q1: Why use PostgreSQL `EXCLUDE USING gist` instead of checking overlap in C#?**  
> Checking in C# causes a classic TOCTOU (time-of-check to time-of-use) race condition under concurrent requests. Two requests both see "no overlap" and both insert. `EXCLUDE USING gist` enforces the invariant atomically inside the database, and our API catches SQLSTATE `23P01` and returns `409 Conflict`. We prove it with a `Task.WhenAll` integration test against real Postgres.

**Q2: Why deterministic jitter instead of random jitter for home hosts?**  
> With random jitter, someone could call the search endpoint 100 times and average the coordinates to converge on the real house. Deriving the offset from SHA-256 of the listing ID keeps the pin in the same ~180–280 m approximate spot on every refresh.

**Q3: Why HMAC-SHA256 for OTP instead of SHA-256?**  
> A 6-digit OTP only has 1,000,000 possible values. Plain SHA-256 can be brute-forced in milliseconds with a precomputed lookup table. HMAC requires the server secret (`Otp:HmacSecret`), and including `bookingId` prevents cross-booking hash reuse. We also verify with `FixedTimeEquals` to prevent timing side-channels.

**Q4: Why not call OSRM for every host in the database?**  
> Public OSRM is rate-limited. We first use Haversine/PostGIS to filter to reachable hosts and shortlist the top 8 by straight-line detour, cache OSRM responses in `IMemoryCache`, and fall back to Haversine (clearly flagged as an estimate) if OSRM is unavailable.

**Q5: What are the honest limitations, and how would you scale this?**  
> Right now 1 listing = 1 charger slot (I'd normalize a `chargers` table for multi-bay hotels), charging time assumes a constant 90% rate (real DC fast charging tapers after 80% SoC), we rely on the public OSRM demo server (I'd self-host OSRM or Valhalla in prod), and disputes pause payment without an admin resolution panel yet. The next planned phase is a Python FastAPI ML model trained on clearly labeled simulated data (speed, elevation, HVAC, temperature) to improve range prediction.
