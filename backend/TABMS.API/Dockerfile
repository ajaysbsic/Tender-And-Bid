# Multi-stage build for TABMS.API (.NET 8 Modular Monolith)
# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build

WORKDIR /src

# Copy project files
COPY ["backend/TABMS.API/TABMS.API.csproj", "TABMS.API/"]

# Restore dependencies
RUN dotnet restore "TABMS.API/TABMS.API.csproj"

# Copy all source code
COPY backend/TABMS.API/ TABMS.API/

# Build the application
WORKDIR "/src/TABMS.API"
RUN dotnet build "TABMS.API.csproj" -c Release -o /app/build

# Stage 2: Publish
FROM build AS publish
RUN dotnet publish "TABMS.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 3: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final

WORKDIR /app

# Install curl for health checks
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

# Copy published application
COPY --from=publish /app/publish .

# Expose port
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

# Health check
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -f http://localhost:8080/health || exit 1

# Run the application
ENTRYPOINT ["dotnet", "TABMS.API.dll"]
