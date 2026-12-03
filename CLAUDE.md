# CLAUDE.md

Regler for Claude når du jobber i dette prosjektet. Les hele fila før du begynner.

## Om prosjektet

minesoknader.no lar brukere holde oversikt over jobbsøknadene sine. Siden har ekte brukere, så endringer må være trygge.

- `frontend/`: React, Vite, TypeScript, Tailwind og shadcn/ui. Kjører på Vercel.
- `backend/`: ASP.NET Core 8, EF Core og PostgreSQL. Kjører på Railway.
- `tests/ApplicationTracker.Api.Tests/`: backend-tester (xUnit).

## Kode

- Koden skal være lesbar, testbar og skalerbar, og så enkel at en junior forstår den.
- Ingen kompliserte mønstre. Velg den enkleste løsningen som fungerer.
- Gjenbruk det som finnes før du lager noe nytt.
- Kommentarer i koden skal være på engelsk.
- Tekst brukeren ser på siden skal være på norsk.

## Tester

- Ny funksjonalitet skal ha tester.
- Testene ligger der koden de tester hører hjemme:
  - Frontend: `x.test.ts` rett ved siden av `x.ts`.
  - Backend: `tests/ApplicationTracker.Api.Tests/` har samme mappestruktur som `backend/`, med én `XTests`-fil per klasse. Felles oppsett ligger i `Helpers/`.
- Kjør tester, lint og typesjekk før du sier at noe er ferdig.

## Git og GitHub

- Du committer og pusher aldri. Det gjør jeg selv.
- Når du er ferdig, gi meg:
  1. navn på branch
  2. commit-melding på engelsk
  3. kommandoene jeg skal kjøre
  4. forslag til PR med tittel og en kort beskrivelse på norsk som ikke er teknisk
- Ingen spor av AI i commits eller PR-er: ingen `Co-Authored-By`, ingen «Generated with».

## Sikkerhet

- Rør aldri produksjonsdatabasen, `.env`-filer, passord eller `DATABASE_URL`.
- Database-backuper inneholder brukerdata og skal aldri inn i repoet.
- Spør meg før du legger til nye npm- eller NuGet-pakker.

## Hvordan du svarer

- Svar kort og på norsk.
- Forklar kort hva du gjorde og hvorfor, som til en junior utvikler.
- Si ifra hvis du er uenig med meg. Vær ærlig.

## Kommandoer

Frontend (fra `frontend/`):

```
npm run dev
npm run lint
npx tsc --noEmit -p tsconfig.app.json
npm test
npm run build
```

Backend (fra roten av prosjektet):

```
dotnet test tests/ApplicationTracker.Api.Tests
dotnet ef migrations add NavnPåEndringen --project backend
```

GitHub Actions kjører de samme sjekkene på hver PR, og alt må være grønt før merge til `main`.
