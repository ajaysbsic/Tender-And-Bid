# TABMS Development Setup Guide

Complete guide to set up development environment for local development.

## Prerequisites

### System Requirements
- **OS:** Windows 10+, macOS 11+, or Ubuntu 20.04+
- **RAM:** 8GB minimum (16GB recommended)
- **Disk:** 10GB free space

### Required Software

#### .NET 8 SDK
```bash
# Windows (using Chocolatey)
choco install dotnet-sdk-8.0

# macOS (using Homebrew)
brew install dotnet

# Linux (Ubuntu)
sudo apt-get install dotnet-sdk-8.0

# Verify installation
dotnet --version  # Should be 8.0.x
```

#### Node.js 20+
```bash
# Download from https://nodejs.org/
# Or use package manager

# macOS (Homebrew)
brew install node@20

# Linux (Ubuntu)
sudo apt-get install nodejs npm

# Verify installation
node --version   # Should be v20.x.x
npm --version    # Should be 10.x.x
```

#### Docker & Docker Compose
```bash
# Download from https://www.docker.com/products/docker-desktop/
# Or https://docs.docker.com/engine/install/

# Verify installation
docker --version
docker-compose --version
```

#### Git
```bash
# macOS
brew install git

# Linux
sudo apt-get install git

# Verify installation
git --version
```

#### SQL Server (for local development without Docker)
- **Option 1:** SQL Server 2022 Express (free) - https://www.microsoft.com/sql-server/sql-server-downloads
- **Option 2:** LocalDB (included with Visual Studio)
- **Option 3:** Use Docker container (recommended for isolation)

#### Redis (optional, for caching)
- **Option 1:** Docker container (recommended)
- **Option 2:** Redis standalone - https://redis.io/download

---

## Setup Steps

### 1. Clone Repository
```bash
git clone <repository-url>
cd Tender-Bid-Management-System
```

### 2. Option A: Full Stack with Docker (Recommended)

#### Start All Services
```bash
docker-compose up -d

# View logs
docker-compose logs -f

# Check service status
docker-compose ps
```

**Access URLs:**
- Frontend: http://localhost
- API: http://localhost:8080
- API Docs: http://localhost:8080/swagger
- Hangfire Dashboard: http://localhost:8080/hangfire
- SQL Server: `localhost:1433` (user: `sa`, password: `YourStrong@Password123`)
- Redis: `localhost:6379`

#### Stop Services
```bash
docker-compose down

# Remove volumes (careful - deletes data)
docker-compose down -v
```

---

### 2. Option B: Local Development (Without Docker)

#### Backend (.NET 8 API)

##### Prerequisites
- .NET 8 SDK
- SQL Server LocalDB or Express
- Redis (if using caching)

##### Setup
```bash
cd backend/TABMS.API

# Restore NuGet packages
dotnet restore TABMS.API.csproj

# Update connection string in appsettings.json
# Change DefaultConnection to your local SQL Server

# Create database and run migrations
dotnet ef database update

# Run the API
dotnet run

# API will be available at http://localhost:5000 (https) or http://localhost:5001
```

##### Using SQL Server LocalDB
```bash
# Connection string for LocalDB
"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=TabmsDb;Integrated Security=true;TrustServerCertificate=true;"
```

##### Using SQL Server Express
```bash
# Connection string for SQL Server Express
"DefaultConnection": "Server=.\\SQLEXPRESS;Database=TabmsDb;Trusted_Connection=true;TrustServerCertificate=true;"
```

#### Frontend (Angular 18)

##### Prerequisites
- Node.js 20+
- npm or yarn

##### Setup
```bash
cd frontend

# Install dependencies
npm install

# Update API endpoint in environment.ts
# Change apiUrl to http://localhost:5001

# Start development server
npm start

# Frontend will be available at http://localhost:4200
```

---

## Environment Configuration

### Backend Configuration

#### appsettings.json
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=TabmsDb;Integrated Security=true;TrustServerCertificate=true;",
    "Redis": "localhost:6379"
  },
  "Jwt": {
    "SecretKey": "your-super-secret-key-min-32-characters-for-HS256",
    "Issuer": "TABMS.API",
    "Audience": "TABMS.Client"
  },
  "OpenAI": {
    "ApiKey": "sk-...",  // Get from https://platform.openai.com/account/api-keys
    "Endpoint": "https://api.openai.com/v1/",
    "Model": "gpt-4"
  }
}
```

#### Environment Variables
```bash
# Linux/macOS
export OPENAI_API_KEY=sk-...
export AZURE_STORAGE_CONNECTION_STRING=...

# Windows (PowerShell)
$env:OPENAI_API_KEY = "sk-..."
$env:AZURE_STORAGE_CONNECTION_STRING = "..."
```

### Frontend Configuration

#### environment.ts (Development)
```typescript
export const environment = {
  production: false,
  apiUrl: 'http://localhost:5001/api',
  signalRUrl: 'http://localhost:5001'
};
```

#### environment.prod.ts (Production)
```typescript
export const environment = {
  production: true,
  apiUrl: 'https://api.example.com/api',
  signalRUrl: 'https://api.example.com'
};
```

---

## Database Setup

### Option 1: EF Core Migrations (Recommended)
```bash
cd backend/TABMS.API

# Create initial migration
dotnet ef migrations add Initial

# Apply migrations to database
dotnet ef database update

# View migration history
dotnet ef migrations list
```

### Option 2: Manual SQL Server Setup
1. Open SQL Server Management Studio
2. Create new database: `CREATE DATABASE TabmsDb;`
3. Run migration scripts from `backend/TABMS.API/Migrations/`

### Option 3: Docker SQL Server
```bash
# SQL Server container (if using docker-compose, already running)
docker exec -it tabms-mssql /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P YourStrong@Password123

# In sqlcmd prompt
CREATE DATABASE TabmsDb;
GO
```

---

## Running Tests

### Backend Unit Tests
```bash
cd backend

# Run all unit tests
dotnet test tests/TABMS.Unit.Tests/

# Run with coverage
dotnet test /p:CollectCoverage=true /p:CoverageOutputFormat=opencover

# Run specific test
dotnet test tests/TABMS.Unit.Tests/ --filter "FullyQualifiedName~DocumentParsingServiceTests"
```

### Backend Integration Tests
```bash
# Requires database running
dotnet test tests/TABMS.Integration.Tests/ --logger "console;verbosity=detailed"
```

### Frontend Unit Tests
```bash
cd frontend

# Run all tests
npm test

# Run with coverage
npm test -- --code-coverage

# Run in watch mode
npm test -- --watch
```

### Frontend E2E Tests
```bash
# Requires API running
npm run e2e
```

---

## Common Tasks

### Rebuild Database
```bash
cd backend/TABMS.API

# Remove all migrations
dotnet ef migrations remove --force

# Reset database (careful!)
dotnet ef database drop --force

# Create initial migration
dotnet ef migrations add Initial

# Apply migration
dotnet ef database update
```

### Clean Build
```bash
# Backend
cd backend/TABMS.API
dotnet clean
dotnet build

# Frontend
cd frontend
rm -rf node_modules dist
npm install
npm run build
```

### View Database
```bash
# Using Docker
docker exec -it tabms-mssql /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P YourStrong@Password123 -d TabmsDb

# Query example
SELECT * FROM [dbo].[Tender];
GO
```

### View Redis
```bash
# Using Docker
docker exec -it tabms-redis redis-cli

# Command examples
KEYS *
GET <key>
FLUSHDB  # Clear all data
```

### View Hangfire Jobs
```
http://localhost:8080/hangfire (if using docker-compose)
http://localhost:5001/hangfire (if running locally)
```

---

## Troubleshooting

### Issue: Port Already in Use
```bash
# Find process using port
# Windows (PowerShell)
Get-NetTCPConnection -LocalPort 8080

# Linux/macOS
lsof -i :8080

# Kill process
# Windows
Stop-Process -Id <PID> -Force

# Linux/macOS
kill -9 <PID>
```

### Issue: Database Connection Failed
```bash
# Check connection string in appsettings.json
# Test with SSMS (SQL Server Management Studio)
# Verify SQL Server is running: docker-compose ps
```

### Issue: npm install Fails
```bash
# Clear npm cache
npm cache clean --force

# Remove package-lock.json
rm frontend/package-lock.json

# Reinstall
npm install
```

### Issue: Angular Build Fails
```bash
# Clear Angular cache
rm -rf frontend/.angular

# Rebuild
npm run build
```

### Issue: .NET Build Fails
```bash
# Clear NuGet cache
dotnet nuget locals all --clear

# Restore and build
dotnet restore
dotnet build --no-restore
```

---

## IDE Setup

### Visual Studio Code (Recommended)

#### Extensions
- C# DevKit
- Prettier - Code formatter
- ESLint
- Docker
- SQL Server (mssql)
- REST Client
- Thunder Client

#### Workspace Settings (.vscode/settings.json)
```json
{
  "editor.formatOnSave": true,
  "[csharp]": {
    "editor.defaultFormatter": "ms-dotnettools.csharp"
  },
  "[typescript]": {
    "editor.defaultFormatter": "esbenp.prettier-vscode"
  },
  "dotnet.defaultSolutionOrFolder": "backend/TABMS.API"
}
```

### Visual Studio 2022

#### Recommended Workloads
- ASP.NET and web development
- .NET desktop development
- Data storage and processing

#### Extensions
- SQL Server Data Tools
- Prettier
- ESLint

---

## Git Workflow

### Create Feature Branch
```bash
git checkout -b feature/your-feature-name

# Follow naming convention:
# feature/module-name/description
# example: feature/document-intelligence/ocr-integration
```

### Commit Changes
```bash
git add .
git commit -m "feat: Your feature description"

# Follow conventional commits:
# feat: feature
# fix: bug fix
# docs: documentation
# style: formatting
# refactor: code restructuring
# test: adding tests
# chore: build, dependencies
```

### Push and Create PR
```bash
git push origin feature/your-feature-name

# Create Pull Request on GitHub
# Link to issue (if applicable)
# Request review from team
```

---

## Performance Tips

### Backend
- Use SQL Server query profiling (SSMS)
- Monitor Hangfire queue length
- Cache frequently accessed data in Redis
- Log slow queries: add to appsettings.json `"LogLevel": {"Microsoft.EntityFrameworkCore": "Debug"}`

### Frontend
- Monitor bundle size: `npm run build --stats`
- Use Chrome DevTools Performance tab
- Check Network tab for slow API calls
- Lazy load feature modules in Angular

---

## Additional Resources

- .NET Documentation: https://docs.microsoft.com/dotnet/
- Angular Documentation: https://angular.io/docs
- Docker Documentation: https://docs.docker.com/
- Entity Framework Core: https://docs.microsoft.com/ef/core/
- TypeScript Handbook: https://www.typescriptlang.org/docs/

---

## Getting Help

1. Check existing GitHub Issues
2. Ask in team Slack channel
3. Review documentation in `/docs` folder
4. Create new GitHub Issue with details (steps, error message, environment)

---

**Happy coding! 🚀**
