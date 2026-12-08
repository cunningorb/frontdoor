using Npgsql;

namespace Frontdoor.Tests;

/// <summary>The app's database login can do its job and nothing more.</summary>
[Collection("Postgres")]
public sealed class DatabaseRoleTests(PostgresFixture db)
{
    [Theory]
    [InlineData("DELETE FROM submissions")]                        // History is never deleted by the app
    [InlineData("ALTER TABLE submissions ADD COLUMN extra text")] // Only migrations change tables
    [InlineData("DROP TABLE submissions")]
    [InlineData("CREATE TABLE scratch (id int)")]
    public async Task The_app_login_cannot(string sql)
    {
        await using var connection = new NpgsqlConnection(db.AppConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }
}
