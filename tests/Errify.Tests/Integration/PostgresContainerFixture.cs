using Npgsql;
using Respawn;
using Respawn.Graph;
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
    }

    public async Task ResetDatabaseAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        _respawner ??= await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public", "identity", "user_profile", "question_bank", "learning", "error_analysis", "adaptive_learning", "gamification", "notifications", "ai_integration"],
            TablesToIgnore =
            [
                new Table("__ef_migrations_history"),
                new Table("public", "__ef_migrations_history"),
                new Table("identity", "__ef_migrations_history"),
                new Table("user_profile", "__ef_migrations_history"),
                new Table("question_bank", "__ef_migrations_history"),
                new Table("learning", "__ef_migrations_history"),
                new Table("error_analysis", "__ef_migrations_history"),
                new Table("adaptive_learning", "__ef_migrations_history"),
                new Table("gamification", "__ef_migrations_history"),
                new Table("notifications", "__ef_migrations_history"),
                new Table("ai_integration", "__ef_migrations_history")
            ]
        });

        await _respawner.ResetAsync(connection);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}
