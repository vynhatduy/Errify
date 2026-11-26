.PHONY: up down test test-unit

up:
	docker compose up -d --build

down:
	docker compose down

test:
	dotnet test Errify.sln

test-unit:
	dotnet test tests/Errify.Tests/Errify.Tests.csproj --filter "Category=Unit"
