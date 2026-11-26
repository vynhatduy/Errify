#!/usr/bin/env bash
set -euo pipefail

if [[ "${HOME:-}" == "/tmp" || ! -w "${HOME:-/nonexistent}" ]]; then
  export HOME="/tmp/errify-home"
  export DOTNET_CLI_HOME="/tmp/errify-cli"
  export TMPDIR="/tmp/errify-tmp"
  export XDG_DATA_HOME="${HOME}/.local/share"
  export NUGET_PACKAGES="${HOME}/.nuget/packages"
  mkdir -p "${HOME}" "${DOTNET_CLI_HOME}/.dotnet" "${TMPDIR}" "${XDG_DATA_HOME}" "${NUGET_PACKAGES}"
  touch "${DOTNET_CLI_HOME}/.dotnet/$(dotnet --version).dotnetFirstUseSentinel"
fi
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export MSBUILDDISABLENODEREUSE=1
export DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1

MODULES=(
  "Identity"
  "UserProfile"
  "Learning"
  "QuestionBank"
  "ErrorAnalysis"
  "AdaptiveLearning"
  "AIIntegration"
  "Gamification"
  "Notifications"
)

# 1. Global Config (.editorconfig, Directory.Build.props, .dockerignore)
cat << 'EOF' > .editorconfig
root = true

[*]
charset = utf-8
end_of_line = lf
insert_final_newline = true
trim_trailing_whitespace = true
indent_style = space
indent_size = 4

[*.{yml,yaml,json,xml,csproj,props,targets,razor,cshtml}]
indent_size = 2

[Makefile]
indent_style = tab

[*.cs]
indent_size = 4

# Strict Nullable & Compiler Warnings
dotnet_diagnostic.CS8600.severity = error
dotnet_diagnostic.CS8601.severity = error
dotnet_diagnostic.CS8602.severity = error
dotnet_diagnostic.CS8603.severity = error
dotnet_diagnostic.CS8604.severity = error
dotnet_diagnostic.CS8618.severity = error
dotnet_diagnostic.CS8625.severity = error

# .NET 8 C# Code Style
csharp_style_namespace_declarations = file_scoped:warning
csharp_prefer_braces = true:warning
csharp_style_var_for_built_in_types = false:suggestion
csharp_style_var_when_type_is_apparent = true:suggestion
csharp_style_var_elsewhere = false:suggestion
csharp_using_directive_placement = outside_namespace:warning
dotnet_sort_system_directives_first = true
dotnet_separate_import_directive_groups = false
csharp_style_pattern_matching_over_is_with_cast_check = true:warning
csharp_style_pattern_matching_over_as_with_null_check = true:warning
csharp_style_prefer_is_null_check_over_reference_equality_method = true:warning
EOF

cat << 'EOF' > Directory.Build.props
<Project>
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
</Project>
EOF

cat << 'EOF' > .dockerignore
**/.git
**/.vs
**/.vscode
**/bin
**/obj
**/TestResults
**/*.user
**/*.suo
EOF

# 2. Solution
dotnet new sln -n Errify --force

# 3. SharedKernel (IRandom + SystemRandom + TimeProvider convention)
SHARED_KERNEL_DIR="src/SharedKernel/Errify.SharedKernel"
SHARED_KERNEL_CSPROJ="${SHARED_KERNEL_DIR}/Errify.SharedKernel.csproj"

mkdir -p "${SHARED_KERNEL_DIR}/Abstractions" "${SHARED_KERNEL_DIR}/Time"
dotnet new classlib -n Errify.SharedKernel -o "${SHARED_KERNEL_DIR}" -f net8.0 --no-restore --force
rm -f "${SHARED_KERNEL_DIR}/Class1.cs"
dotnet sln Errify.sln add "${SHARED_KERNEL_CSPROJ}" --solution-folder "src/SharedKernel"

cat << 'EOF' > "${SHARED_KERNEL_DIR}/Abstractions/IRandom.cs"
namespace Errify.SharedKernel.Abstractions;

public interface IRandom
{
    int Next(int maxValue);
    int Next(int minValue, int maxValue);
    double NextDouble();
}
EOF

cat << 'EOF' > "${SHARED_KERNEL_DIR}/Time/SystemRandom.cs"
using Errify.SharedKernel.Abstractions;

namespace Errify.SharedKernel.Time;

public sealed class SystemRandom : IRandom
{
    public int Next(int maxValue) => Random.Shared.Next(maxValue);

    public int Next(int minValue, int maxValue) => Random.Shared.Next(minValue, maxValue);

    public double NextDouble() => Random.Shared.NextDouble();
}
EOF

# 4. 9 Modules x 4 Clean Architecture Layers
for MODULE in "${MODULES[@]}"; do
  MODULE_BASE="src/Modules/${MODULE}"

  DOMAIN_DIR="${MODULE_BASE}/Errify.${MODULE}.Domain"
  APP_DIR="${MODULE_BASE}/Errify.${MODULE}.Application"
  INFRA_DIR="${MODULE_BASE}/Errify.${MODULE}.Infrastructure"
  CONTRACTS_DIR="${MODULE_BASE}/Errify.${MODULE}.Contracts"

  DOMAIN_CSPROJ="${DOMAIN_DIR}/Errify.${MODULE}.Domain.csproj"
  APP_CSPROJ="${APP_DIR}/Errify.${MODULE}.Application.csproj"
  INFRA_CSPROJ="${INFRA_DIR}/Errify.${MODULE}.Infrastructure.csproj"
  CONTRACTS_CSPROJ="${CONTRACTS_DIR}/Errify.${MODULE}.Contracts.csproj"

  dotnet new classlib -n "Errify.${MODULE}.Domain" -o "${DOMAIN_DIR}" -f net8.0 --no-restore --force
  dotnet new classlib -n "Errify.${MODULE}.Application" -o "${APP_DIR}" -f net8.0 --no-restore --force
  dotnet new classlib -n "Errify.${MODULE}.Infrastructure" -o "${INFRA_DIR}" -f net8.0 --no-restore --force
  dotnet new classlib -n "Errify.${MODULE}.Contracts" -o "${CONTRACTS_DIR}" -f net8.0 --no-restore --force

  rm -f "${DOMAIN_DIR}/Class1.cs" "${APP_DIR}/Class1.cs" "${INFRA_DIR}/Class1.cs" "${CONTRACTS_DIR}/Class1.cs"

  dotnet sln Errify.sln add "${DOMAIN_CSPROJ}" --solution-folder "src/Modules/${MODULE}"
  dotnet sln Errify.sln add "${APP_CSPROJ}" --solution-folder "src/Modules/${MODULE}"
  dotnet sln Errify.sln add "${INFRA_CSPROJ}" --solution-folder "src/Modules/${MODULE}"
  dotnet sln Errify.sln add "${CONTRACTS_CSPROJ}" --solution-folder "src/Modules/${MODULE}"

  # Clean Architecture References (Domain -> SharedKernel; Application -> Domain; Infrastructure -> Application + Contracts)
  dotnet add "${DOMAIN_CSPROJ}" reference "${SHARED_KERNEL_CSPROJ}"
  dotnet add "${APP_CSPROJ}" reference "${DOMAIN_CSPROJ}"
  dotnet add "${INFRA_CSPROJ}" reference "${APP_CSPROJ}" "${CONTRACTS_CSPROJ}"

  dotnet add "${INFRA_CSPROJ}" package Npgsql.EntityFrameworkCore.PostgreSQL -v "8.0.*" --no-restore
done

# 5. Host API (Errify.Api) & Blazor Web App (Errify.Web)
API_DIR="src/Host/Errify.Api"
API_CSPROJ="${API_DIR}/Errify.Api.csproj"

dotnet new webapi -n Errify.Api -o "${API_DIR}" -f net8.0 --no-restore --force
dotnet sln Errify.sln add "${API_CSPROJ}" --solution-folder "src/Host"
dotnet add "${API_CSPROJ}" reference "${SHARED_KERNEL_CSPROJ}"

for MODULE in "${MODULES[@]}"; do
  dotnet add "${API_CSPROJ}" reference \
    "src/Modules/${MODULE}/Errify.${MODULE}.Infrastructure/Errify.${MODULE}.Infrastructure.csproj" \
    "src/Modules/${MODULE}/Errify.${MODULE}.Contracts/Errify.${MODULE}.Contracts.csproj"
done

cat << 'EOF' > "${API_DIR}/Program.cs"
using Errify.SharedKernel.Abstractions;
using Errify.SharedKernel.Time;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IRandom, SystemRandom>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health", (TimeProvider timeProvider) =>
    Results.Ok(new
    {
        Status = "Healthy",
        Timestamp = timeProvider.GetUtcNow()
    }))
    .WithName("HealthCheck")
    .WithOpenApi();

app.Run();

public partial class Program;
EOF

cat << 'EOF' > "${API_DIR}/Dockerfile"
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY src/ src/

RUN dotnet restore src/Host/Errify.Api/Errify.Api.csproj
RUN dotnet publish src/Host/Errify.Api/Errify.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Errify.Api.dll"]
EOF

WEB_DIR="src/Host/Errify.Web"
WEB_CSPROJ="${WEB_DIR}/Errify.Web.csproj"

dotnet new blazor -n Errify.Web -o "${WEB_DIR}" -f net8.0 --no-restore --force
dotnet sln Errify.sln add "${WEB_CSPROJ}" --solution-folder "src/Host"

cat << 'EOF' > "${WEB_DIR}/Dockerfile"
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY src/Host/Errify.Web/ src/Host/Errify.Web/

RUN dotnet restore src/Host/Errify.Web/Errify.Web.csproj
RUN dotnet publish src/Host/Errify.Web/Errify.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Errify.Web.dll"]
EOF

# 6. Test Infrastructure (Errify.Tests: Unit + Integration separated by Trait)
TEST_DIR="tests/Errify.Tests"
TEST_CSPROJ="${TEST_DIR}/Errify.Tests.csproj"

dotnet new xunit -n Errify.Tests -o "${TEST_DIR}" -f net8.0 --no-restore --force
rm -f "${TEST_DIR}/UnitTest1.cs"
dotnet sln Errify.sln add "${TEST_CSPROJ}" --solution-folder "tests"

dotnet add "${TEST_CSPROJ}" reference "${API_CSPROJ}" "${SHARED_KERNEL_CSPROJ}"
for MODULE in "${MODULES[@]}"; do
  dotnet add "${TEST_CSPROJ}" reference \
    "src/Modules/${MODULE}/Errify.${MODULE}.Domain/Errify.${MODULE}.Domain.csproj" \
    "src/Modules/${MODULE}/Errify.${MODULE}.Application/Errify.${MODULE}.Application.csproj"
done

dotnet add "${TEST_CSPROJ}" package Testcontainers.PostgreSql -v "3.10.0" --no-restore
dotnet add "${TEST_CSPROJ}" package Respawn -v "6.2.1" --no-restore
dotnet add "${TEST_CSPROJ}" package FluentAssertions -v "6.12.2" --no-restore
dotnet add "${TEST_CSPROJ}" package NSubstitute -v "5.3.0" --no-restore
dotnet add "${TEST_CSPROJ}" package Npgsql -v "8.0.*" --no-restore
dotnet add "${TEST_CSPROJ}" package Microsoft.AspNetCore.Mvc.Testing -v "8.0.*" --no-restore

mkdir -p "${TEST_DIR}/Unit" "${TEST_DIR}/Integration"

cat << 'EOF' > "${TEST_DIR}/Unit/SystemRandomTests.cs"
using Errify.SharedKernel.Time;
using FluentAssertions;

namespace Errify.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class SystemRandomTests
{
    [Fact]
    public void Next_ShouldReturnValueWithinRange()
    {
        var random = new SystemRandom();

        int value = random.Next(1, 10);

        value.Should().BeGreaterThanOrEqualTo(1).And.BeLessThan(10);
    }
}
EOF

cat << 'EOF' > "${TEST_DIR}/Integration/PostgresContainerFixture.cs"
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace Errify.Tests.Integration;

public sealed class PostgresContainerFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("errify_test")
        .WithUsername("errify")
        .WithPassword("errify_test_password")
        .Build();

    private Respawner? _respawner;

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"]
        });
    }

    public async Task ResetDatabaseAsync()
    {
        if (_respawner is null)
        {
            return;
        }

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}
EOF

# 7. Docker Compose (postgres, redis, backend-api, frontend-blazor)
cat << 'EOF' > docker-compose.yml
services:
  postgres:
    image: postgres:16-alpine
    container_name: errify-postgres
    environment:
      POSTGRES_DB: errify
      POSTGRES_USER: errify
      POSTGRES_PASSWORD: errify_dev_password
    ports:
      - "5432:5432"
    volumes:
      - postgres_data:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U errify -d errify"]
      interval: 5s
      timeout: 5s
      retries: 5
    networks:
      - errify-net

  redis:
    image: redis:7-alpine
    container_name: errify-redis
    ports:
      - "6379:6379"
    volumes:
      - redis_data:/data
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 5s
      timeout: 5s
      retries: 5
    networks:
      - errify-net

  backend-api:
    build:
      context: .
      dockerfile: src/Host/Errify.Api/Dockerfile
    container_name: errify-api
    ports:
      - "5000:8080"
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ASPNETCORE_HTTP_PORTS: "8080"
      ConnectionStrings__Postgres: "Host=postgres;Port=5432;Database=errify;Username=errify;Password=errify_dev_password"
      ConnectionStrings__Redis: "redis:6379"
    depends_on:
      postgres:
        condition: service_healthy
      redis:
        condition: service_healthy
    networks:
      - errify-net

  frontend-blazor:
    build:
      context: .
      dockerfile: src/Host/Errify.Web/Dockerfile
    container_name: errify-web
    ports:
      - "5001:8080"
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ASPNETCORE_HTTP_PORTS: "8080"
      ApiSettings__BaseUrl: "http://backend-api:8080"
    depends_on:
      - backend-api
    networks:
      - errify-net

volumes:
  postgres_data:
  redis_data:

networks:
  errify-net:
    driver: bridge
EOF

# 8. Makefile (up, down, test, test-unit with valid TAB indentation)
cat << 'EOF' | sed 's/^    /\t/' > Makefile
.PHONY: up down test test-unit

up:
    docker compose up -d --build

down:
    docker compose down

test:
    dotnet test Errify.sln

test-unit:
    dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit"
EOF

# 9. Restore, Build & Verify Unit Tests
dotnet restore Errify.sln
dotnet build Errify.sln --no-restore
dotnet test tests/Errify.Tests/Errify.Tests.csproj --no-build --filter "Category=Unit"
