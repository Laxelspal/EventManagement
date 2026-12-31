# Event Management System

Full-stack Event Management application built with **ASP.NET Core (.NET 10)** (Clean Architecture) and **React 19 + TypeScript**. Supports discovering and registering for online or in-person events, organizer event & check-in management, and admin user, category, and analytics management.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Frontend** | React 19, TypeScript 6, Vite 8, Tailwind CSS 4, React Router 7, Axios |
| **Backend** | .NET 10 (`net10.0`), ASP.NET Core Web API, Clean Architecture |
| **Data & Auth** | SQL Server, EF Core 10, ASP.NET Core Identity, JWT Bearer (HMAC-SHA256) |
| **Media Storage** | Cloudinary (event image uploads & deletions) |
| **Docs & Testing** | OpenAPI / Swagger UI, `openapi-typescript`, xUnit (SQLite), Vitest, ESLint |

---

## Features

- **Auth & RBAC:** Self-registration (`Attendee`), JWT login with live active-user/role validation, account lockout, and role policies (`Admin`, `Organizer`, `Attendee`).
- **Events:** Full lifecycle (`Draft`, `Published`, `Cancelled`, `Completed`), online & in-person venues, capacity, ticket pricing, registration windows, Cloudinary-backed image upload/delete (up to 6 MB), and search/filtering.
- **Categories:** Public active listing and Admin CRUD + deactivation (`/admin/categories`).
- **Users & Profiles:** Admin user search, creation, and activation/deactivation (`/admin/users`); user self-profile editing (`/profile`).
- **Registrations:** Ticket registration (`TicketCode`), capacity checks, free/paid statuses (`Pending`, `Confirmed`, `Cancelled`, `Waitlisted`), `/my-registrations`, and cancellation.
- **Simulated Payments & Refunds:** Built-in `SimulatedPaymentGateway` (`Card`, `BankTransfer`, `Cash`, `Free`) with selectable outcomes (`Auto`, `Succeed`, `Fail`), idempotency keys, payment history, and automatic refunds on cancellation.
- **Attendance & Check-In:** Organizer/Admin attendee roster and check-in workflow (`/events/:id/attendees`).
- **Dashboards (API):** Role-scoped analytics via `GET /api/dashboard/admin` and `GET /api/dashboard/organizer` *(REST API / Swagger only)*.

---

## Installation & Setup

**Prerequisites:** .NET 10 SDK, Node.js (v20+ LTS), SQL Server / SQL Express (`.\SQLEXPRESS`), and `dotnet-ef` (`dotnet tool install --global dotnet-ef`).

1. **Clone & configure backend secrets:**
   ```bash
   git clone <repository-url>
   cd EventManagement

   dotnet user-secrets --project EventManagement set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=EventManagementDB;Trusted_Connection=True;TrustServerCertificate=True;"
   dotnet user-secrets --project EventManagement set "Jwt:SecretKey" "<YOUR_RANDOM_KEY_AT_LEAST_32_BYTES>"
   dotnet user-secrets --project EventManagement set "Seed:DefaultPassword" "<YOUR_DEV_PASSWORD>"
   ```

2. **Apply database migrations:**
   ```bash
   dotnet ef database update --project EventManagement.Infrastructure --startup-project EventManagement
   ```

3. **Run the backend API:**
   ```bash
   dotnet run --project EventManagement --launch-profile https
   ```
   Runs on `https://localhost:7171` (or open `EventManagement.slnx` in Visual Studio to run on IIS Express `https://localhost:44330`).

4. **Install & run the frontend:**
   ```bash
   cd eventmanagement.ui
   npm install
   # For Kestrel CLI, create .env.development.local with: VITE_API_BASE_URL=https://localhost:7171
   npm run dev
   ```
   Runs on `http://localhost:62967`.

> **Default Admin Account:** `admin@eventms.local` / `DevPassword123!`  
> *(In `Development`, `DevDataSeeder` also seeds `organizer@eventms.local` and `attendee@eventms.local` using `Seed:DefaultPassword`.)*

---

## Usage

- **Frontend:** `http://localhost:62967` (`/events`, `/my-registrations`, `/profile`, `/events/:id/attendees`, `/admin/categories`, `/admin/users`)
- **Swagger UI:** `https://localhost:7171/swagger` (or `https://localhost:44330/swagger`) · **OpenAPI JSON:** `/openapi/v1.json`
- **Commands:** `dotnet test EventManagement.Tests` · `npm run dev` / `build` / `lint` / `test` / `generate:types`

All responses use `ApiResponse<T>` (`success`, `data`, `error`), and paginated endpoints accept `search`, `sortBy`, `isDescending`, `skip`, and `take` returning `PagedResultDto<T>`.

| Module | Key Endpoints | Access |
| :--- | :--- | :--- |
| **Auth** | `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/auth/me` | Public / Auth |
| **Events** | `GET /api/events`, `GET /api/events/{id}`, `POST/PUT/DELETE /api/events`, `PATCH .../status`, `PATCH .../cancel`, `POST/DELETE .../image` | Public (GET) / Organizer, Admin |
| **Categories** | `GET /api/categories`, `POST/PUT/DELETE /api/categories`, `PATCH .../deactivate` | Public (GET) / Admin |
| **Users** | `GET/PUT /api/users/{id}`, `GET/POST /api/users`, `PATCH /api/users/{id}/status` | Auth (self) / Admin |
| **Registrations** | `POST /api/registrations`, `GET /api/registrations/my`, `PATCH .../cancel`, `GET /api/events/{id}/registrations` | Auth / Organizer, Admin |
| **Payments** | `POST /api/payments/simulate`, `GET /api/payments/my`, `GET /api/payments/{id}`, `GET /api/payments` | Auth / Admin (all) |
| **Attendance** | `POST /api/attendance/check-in`, `GET /api/events/{id}/attendance` | Organizer, Admin |
| **Dashboard** | `GET /api/dashboard/admin`, `GET /api/dashboard/organizer` | Admin / Organizer, Admin |

---

## Project Structure

```text
EventManagement/
├── EventManagement.slnx            # Solution file
├── EventManagement/                # ASP.NET Core Web API (Controllers, Middleware, Options, Services)
├── EventManagement.Application/    # Services, DTOs (ApiResponse, PaginationDto), Abstractions
├── EventManagement.Domain/         # Entities & Enums
├── EventManagement.Infrastructure/ # EF Core AppDbContext, Identity, Migrations, Repositories, Seed
├── EventManagement.Tests/          # xUnit API integration tests (SQLite)
└── eventmanagement.ui/             # React + TypeScript + Vite SPA (src/components, pages, routes, services, hooks, context, types)
```

---

## Configuration

Never commit real secrets. Configure backend values via `dotnet user-secrets` or environment variables:

| Key | Location | Purpose |
| :--- | :--- | :--- |
| `ConnectionStrings:DefaultConnection` | Backend | SQL Server connection string |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenMinutes` | Backend | JWT issuer, audience, and expiry (default `60` min) |
| `Jwt:SecretKey` | Backend | HMAC-SHA256 signing key (required, ≥ 32 bytes) |
| `Cors:AllowedOrigins` | Backend | Allowed UI origins (e.g., `http://localhost:62967`) |
| `Cloudinary:CloudName`, `ApiKey`, `ApiSecret`, `Folder` | Backend | Cloudinary credentials and folder for event image uploads |
| `Seed:DefaultPassword` | Backend (Dev) | Password for auto-seeded development accounts |
| `VITE_API_BASE_URL` | Frontend (`.env*`) | Backend API base URL (no trailing slash) |

---

## Contributing

- Open an issue for bug reports (with reproduction steps) or feature suggestions.
- Create a feature branch, follow the Clean Architecture and `ApiResponse<T>` / `PaginationDto` conventions in `AGENTS.md`, and run `dotnet test EventManagement.Tests` plus `npm run lint && npm test` before opening a Pull Request.

---

## License

A license has not yet been specified for this project.
