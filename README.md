# ChargeNanban

A full-stack EV charger-sharing web app where stay hotels, restaurants, shopping markets, and home owners list their chargers. Drivers can check whether they can reach their destination, see only reachable hosts ranked by detour/speed/price/rating/availability, book non-overlapping slots, start charging with an OTP, confirm units before a **mock** payment, and leave verified ratings.

> Project status: In active development (Phase 0: setup & infrastructure). No production users or metrics exist yet.

## Tech Stack (Free Tools Only)
- **Frontend:** React (Vite)
- **Backend:** .NET 10 Web API
- **Database:** PostgreSQL 16 + PostGIS 3.4 (via Docker Compose)
- **Maps & Routing:** Leaflet + OpenStreetMap, OSRM
- **Later Phase:** Python FastAPI ML range model (trained on simulated data, clearly labeled)

## Prerequisites
- Docker Desktop (for PostgreSQL + PostGIS)
- .NET 10 SDK
- Node.js 20+ and npm

## Quick Start (Phase 0)
1. Copy `.env.example` to `.env` and fill in local secrets.
2. Start PostgreSQL + PostGIS:
   ```bash
   docker compose up -d
   ```
3. Run the backend API:
   ```bash
   dotnet run --project backend/src/ChargeNanban.Api
   ```
4. Copy `frontend/.env.example` to `frontend/.env` and run the frontend:
   ```bash
   cd frontend
   npm install
   npm run dev
   ```
5. Check `http://localhost:5173` — it should display the API and database health status.
