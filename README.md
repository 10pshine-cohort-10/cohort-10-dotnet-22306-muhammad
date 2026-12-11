# Task Management Tool

Full-stack task management app (cohort-10-dotnet-22306-muhammad).

## Stack
- Backend: ASP.NET Core Web API (`net11.0`), EF Core + SQL Server LocalDB, JWT auth, Serilog
- Frontend: React + TypeScript + Vite
- Tests: xUnit + FluentAssertions + EF Core InMemory

## Backend
```powershell
cd backend
dotnet restore TaskManagement.slnx
dotnet run --project TaskManagement.API
```
- API: `http://localhost:5176`
- OpenAPI (dev): `http://localhost:5176/openapi/v1.json`

Config notes:
- `Jwt:Key` is not stored in tracked appsettings; set via user-secrets/env (`Jwt__Key`).
- Optional first-admin bootstrap: set `SeedAdmin:Email` and `SeedAdmin:Password` (password <= 72 UTF-8 bytes).

## Frontend
```powershell
cd frontend
npm install
npm run dev
```
- App: `http://localhost:5173`
- API base URL is configured in `frontend/src/api/authApi.ts` (`http://localhost:5176/api`)

## Tests
```powershell
dotnet test backend/TaskManagement.slnx
```

## Key API endpoints
- `POST /api/auth/register` (self-register as RegularUser)
- `POST /api/auth/login`
- `GET /api/auth/me`
- `PATCH /api/auth/users/{userId}/promote` (Admin)
- `GET /api/dashboard/stats` (role-scoped counts)
- `GET/POST /api/tasks`, `GET/PUT/DELETE /api/tasks/{id}`, `PATCH /api/tasks/{id}/status`, `GET /api/tasks/assignees`

## SonarQube
Use **SonarScanner for .NET** (`dotnet-sonarscanner`) for backend C# analysis (it ignores `sonar-project.properties`, so pass scanner properties via `/d:` flags, and run `sonar-scanner` separately for `frontend/` using `sonar-project.properties`):

```powershell
dotnet tool install --global dotnet-sonarscanner
dotnet sonarscanner begin `
  /k:"taskmanagementtool" `
  /n:"Task Management Tool" `
  /d:sonar.cs.opencover.reportsPaths="backend/TaskManagement.Tests/TestResults/**/coverage.opencover.xml" `
  /d:sonar.exclusions="**/bin/**,**/obj/**,**/Migrations/**,frontend/**"
dotnet build backend/TaskManagement.slnx --no-incremental
dotnet test backend/TaskManagement.slnx --no-build --collect:"XPlat Code Coverage;Format=opencover" --results-directory backend/TaskManagement.Tests/TestResults
dotnet sonarscanner end
```
