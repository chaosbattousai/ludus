using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Ludus.Data;

public class Database(string path)
{
    // Without offset, in a fixed width so that text order is time order.
    private const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff";

    private readonly string _connectionString = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString();

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    /// <summary>Runs, once each and in name order, the embedded scripts that the database does not have yet.</summary>
    public void Migrate()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        var assembly = typeof(Database).Assembly;
        var prefix = $"{typeof(Database).Namespace}.Migrations.";
        var resources = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        using var connection = Open();
        foreach (var resource in resources)
        {
            var name = resource[prefix.Length..];
            using var transaction = connection.BeginTransaction();
            if (IsApplied(connection, transaction, name))
            {
                continue;
            }

            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            using var script = CreateCommand(connection, reader.ReadToEnd());
            script.Transaction = transaction;
            script.ExecuteNonQuery();

            using var record = CreateCommand(
                connection,
                "INSERT INTO schema_versions (name, applied_at) VALUES ($name, $appliedAt)",
                ("$name", name),
                ("$appliedAt", ToText(DateTime.Now)));
            record.Transaction = transaction;
            record.ExecuteNonQuery();

            transaction.Commit();
        }
    }

    internal int Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = Open();
        using var command = CreateCommand(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    /// <summary>One command of a transaction. Returns the number of its first row and column, or null.</summary>
    internal delegate long? Run(string sql, (string Name, object? Value)[] parameters);

    /// <summary>Everything that the work runs is saved, or nothing if it fails.</summary>
    internal T InTransaction<T>(Func<Run, T> work)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var result = work((sql, parameters) =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            command.Transaction = transaction;
            return command.ExecuteScalar() as long?;
        });
        transaction.Commit();
        return result;
    }

    internal List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string Name, object? Value)[] parameters)
    {
        using var connection = Open();
        using var command = CreateCommand(connection, sql, parameters);
        using var reader = command.ExecuteReader();

        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    internal static string ToText(DateTime value) => value.ToString(DateTimeFormat, CultureInfo.InvariantCulture);

    internal static string? ToText(DateTime? value) => value is { } date ? ToText(date) : null;

    internal static DateTime ToDateTime(string text) =>
        DateTime.ParseExact(text, DateTimeFormat, CultureInfo.InvariantCulture);

    internal static DateTime? ToDateTime(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : ToDateTime(reader.GetString(column));

    internal static string? ToNullableText(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : reader.GetString(column);

    private static bool IsApplied(SqliteConnection connection, SqliteTransaction transaction, string name)
    {
        // The first script creates schema_versions, so a new database does not have it.
        using var table = CreateCommand(connection, "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'schema_versions'");
        table.Transaction = transaction;
        if (table.ExecuteScalar() is null)
        {
            return false;
        }

        using var version = CreateCommand(connection, "SELECT 1 FROM schema_versions WHERE name = $name", ("$name", name));
        version.Transaction = transaction;
        return version.ExecuteScalar() is not null;
    }

    private static SqliteCommand CreateCommand(
        SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
