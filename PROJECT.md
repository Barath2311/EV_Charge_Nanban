# ChargeNanban

> Resume project brief. Keep this document honest: never invent metrics, users, or results.

## Problem
EV drivers worry about running out of charge where public chargers are scarce.

## Solution
A web app where stay hotels, restaurants, shopping markets, and home owners list their chargers. The app predicts whether a driver can reach the destination, suggests hosts, and books a slot.

## Roles
- **Driver**
- **Host**
- **Admin**

## Features
1. Register/login with JWT and role-based access.
2. Host listing: `host_type` (`hotel`, `restaurant`, `market`, `home`), location, charger kW, plug type, price per kWh, available hours.
3. Map search with filters.
4. Range check: inputs are battery capacity, current %, km per kWh, and destination.
   - `available_kWh = battery_capacity_kWh * (current_pct / 100)`
   - `reserve_kWh = battery_capacity_kWh * 0.10`
   - `reachable_km = max(0, (available_kWh - reserve_kWh) * efficiency)`
   - `needed_kWh = (distance + detour) / efficiency + reserve_kWh`
   - Show shortfall, multi-stop warning if `needed_kWh > battery_capacity_kWh`, and estimated charging time: `shortfall_kWh / (charger_kW * 0.9)` (clearly labeled as assuming constant rate).
   - Show **only hosts the driver can actually reach** (`distance_to_host <= reachable_km`). If no host is reachable, say so clearly.
5. Host ranking by detour, charger speed, price, rating, and availability.
6. Booking with no overlapping slots, enforced in the database (`EXCLUDE USING gist` with `btree_gist`, half-open `[)` range, active/confirmed only).
   - Reject bookings in the past.
   - No-show policy: expire a `confirmed` booking **15 minutes after `start_time`** if OTP is not verified (freeing the slot).
7. OTP to start a session, then units, cost, and a **MOCK** payment.
   - Generate OTP only when the driver taps **"Show OTP"** near the start time.
   - Store OTP as an **HMAC-SHA256** digest using a server secret (never plain text), with expiry and attempt limits.
   - Host enters `units_kwh` at session end. Warn if `units_kwh > charger_kW * session_hours`.
   - Driver must **confirm or dispute** the units before MOCK payment.
8. Ratings, and admin host verification.
9. *(Later phase only)* An ML range model in Python FastAPI. **Label all training data as simulated.**

## Approved Preferences & Architecture Decisions
- **Database:** PostgreSQL with PostGIS via **Docker Compose** (`postgis/postgis`).
- **Currency & Timezone:** INR (`₹`) and `Asia/Kolkata` (all timestamps stored in UTC `timestamptz`).
- **Auth Token Storage:** JWT stored in an `HttpOnly` cookie (`SameSite=Strict` or `Lax` for local dev).
- **Charging Time Formula:** `shortfall_kWh / (charger_kW * 0.9)`.
- **No trailing commas** in SQL `EXCLUDE` constraint definitions.
- **Home Host Privacy:** Approximate pin publicly; exact address revealed only after booking confirmation.
- **Price Integrity:** Snapshot `price_per_kwh` on `bookings` and `charging_sessions`.
- **Verified Ratings:** One rating per completed booking (`UNIQUE(booking_id)`).
- **Updated `charging_sessions` notes:** Track `driver_confirmation_status` (`pending`, `confirmed`, `disputed`), `dispute_reason`, `exceeds_theoretical_max` warning flag, and `payment_mode = 'MOCK'`.

## Tech Stack (Free Tools Only)
- **Frontend:** React (Vite)
- **Backend:** .NET Web API
- **Database:** PostgreSQL with PostGIS
- **Maps & Routing:** Leaflet with OpenStreetMap, OSRM for routing
- **Later Phase ML:** Python FastAPI

## Project Rules
- Do not write code until the plan, folder structure, and database schema are approved.
- Build one feature at a time. After each feature:
  1. Explain how to run and test it.
  2. Explain the code in simple English.
  3. Suggest a git commit message.
  4. Wait for `"next"`.
- Write automated tests for:
  - Range calculation
  - Host ranking
  - Booking overlap (including database-level enforcement)
- Never hardcode secrets. Use `.env` or .NET user secrets and add them to `.gitignore`.
- Never invent metrics, users, or results in the README.
- Flag anything wrong or risky in the plan before building it.
