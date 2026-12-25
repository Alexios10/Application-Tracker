# Mine Søknader

A full-stack web app for keeping track of job applications: where you applied, what you sent, and how it is going.

**Live:** [minesoknader.no](https://minesoknader.no)

The app is in Norwegian and used by real job seekers. I build and run it on my own, from database to design.

---

## Features

- Add, edit and delete applications with company, position, date, job link and deadline
- Follow each application through the statuses Sendt, Intervju, Tilbud, Avslag and Ghosted
- Status overview with filters, plus search and pagination
- Save notes and the application text you sent, so you remember what you wrote before an interview
- Export your list as CSV or PDF, or print it
- Light, dark and system theme
- Account features: register, log in with "remember me", change name, username and password, reset a forgotten password by email, and delete the account
- Users can report problems, and an admin page lists the reports

---

## Tech stack

| Part | Tools |
| --- | --- |
| Frontend | React 18, TypeScript, Vite, Tailwind CSS, shadcn/ui (Radix), TanStack Query, React Router |
| Backend | ASP.NET Core 8, Entity Framework Core, ASP.NET Core Identity, PostgreSQL |
| Tests | Vitest + Testing Library (frontend), xUnit with an in-memory API (backend) |
| CI | GitHub Actions: lint, type check, tests and build on every pull request |
| Hosting | Vercel (frontend), Railway (backend and database), Resend (email) |

### How it fits together

- The frontend calls `/api/...`. On Vercel, those calls are forwarded to the backend on Railway, so the browser only talks to one domain.
- Login uses JWT and refresh tokens stored in HttpOnly cookies, so JavaScript in the browser can never read them.
- Login and registration are rate limited. Password reset tokens are stored as hashes and expire after one hour.

---

## Getting started

### Requirements

- [Node.js](https://nodejs.org/) 22
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [PostgreSQL](https://www.postgresql.org/download/)

### 1. Backend

Create `backend/appsettings.Development.json` (it is gitignored, so it never ends up on GitHub):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=apptracker;Username=postgres;Password=yourpassword"
  },
  "Jwt": {
    "Key": "a-local-secret-key-that-is-at-least-32-characters"
  }
}
```

Then create the database and start the API:

```bash
cd backend
dotnet ef database update
dotnet run
```

The API runs on `http://localhost:5242`.

### 2. Frontend

```bash
cd frontend
npm ci
npm run dev
```

The app runs on `http://localhost:8080`.

### Environment variables in production

| Variable | Used for |
| --- | --- |
| `DATABASE_URL` | PostgreSQL connection |
| `JWT_KEY` | Signing login tokens (at least 32 characters) |
| `FRONTEND_URL` | Links in password reset emails |
| `RESEND_API_KEY`, `RESEND_FROM` | Sending email |
| `ORIGIN_SECRET` | Proves that a request came through Vercel. Same value in Vercel and Railway |

---

## Project structure

```
Application-Tracker/
├── frontend/src/
│   ├── components/     # UI components (ui/ holds the shadcn base components)
│   ├── constants/      # Shared constants, like the list of statuses
│   ├── context/        # Auth context
│   ├── hooks/          # Data fetching and filtering
│   ├── lib/            # Small helpers: API base URL, export, dates
│   ├── pages/          # One file per page
│   └── types/          # TypeScript types
├── backend/
│   ├── Controllers/    # API endpoints
│   ├── Data/           # EF Core DbContext
│   ├── Migrations/     # Database migrations
│   ├── Models/         # Database models and DTOs
│   └── Services/       # Tokens and email
└── tests/ApplicationTracker.Api.Tests/   # Backend tests, same folders as backend/
```

---

## Tests

```bash
# Backend
dotnet test tests/ApplicationTracker.Api.Tests

# Frontend
cd frontend
npm test
```

Tests live next to the code they test, so they are easy to find:

- **Frontend:** `x.ts` is tested in `x.test.ts` in the same folder.
- **Backend:** `backend/Controllers/AuthController.cs` is tested in `tests/ApplicationTracker.Api.Tests/Controllers/AuthControllerTests.cs`. Shared setup lives in `Helpers/`.

All checks run automatically on every pull request, and `main` only accepts changes that pass them.
