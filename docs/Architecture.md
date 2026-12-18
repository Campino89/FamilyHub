# FamilyHub architecture

- src/FamilyHub.Domain: domain model and business rules
- src/FamilyHub.Infrastructure: EF Core, PostgreSQL, migrations
- src/FamilyHub.Api: REST API
- src/FamilyHub.Web: Blazor Server
- tests/FamilyHub.Domain.Tests: domain unit tests
- tools/FamilyHub.Import: CSV import utility

Run commands from the repository root:

    dotnet build FamilyHub.slnx
    dotnet test FamilyHub.slnx
    docker compose up -d
    dotnet ef database update --project src/FamilyHub.Infrastructure --startup-project src/FamilyHub.Api
    dotnet run --project src/FamilyHub.Api
    dotnet run --project src/FamilyHub.Web
    dotnet run --project tools/FamilyHub.Import -- tools/FamilyHub.Import/gerichte.csv

The Application layer and further tests will be added when needed.
The restructuring does not change the database schema.
