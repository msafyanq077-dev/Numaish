# Numaish

ASP.NET MVC (`net10.0`) application with PostgreSQL and a Playwright end-to-end test suite.

## Prerequisites
- .NET SDK (`net10.0`)
- PostgreSQL running with database `numaish_db`
- Mailpit running on `http://127.0.0.1:8025`
- Node.js + npm (for `tests/e2e`)

## Configuration
Copy `.env.example` to `.env` and fill in local values (do not commit `.env`).

## Build
~~~bash
dotnet restore Numaish.sln
dotnet build Numaish.sln --no-restore
~~~

## Run App (for E2E)
~~~bash
dotnet run --project src/Numaish/Numaish.csproj --no-build --urls "http://127.0.0.1:5131"
~~~

## Run Playwright E2E Tests
In a separate terminal while the app, PostgreSQL, and Mailpit are running:
~~~bash
cd tests/e2e
npx playwright test
~~~
