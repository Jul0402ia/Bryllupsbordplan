using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Bryllupsbordplan.Infrastructure;

public sealed class SqlitePlanCatalog(string directory, ILogger<SqlitePlanCatalog> logger) : IPlanCatalog
{
    private static readonly Guid OriginalPlan = Guid.Empty;

    public Task InitializeAsync() => WithCatalogAsync(async transaction =>
    {
        await using var schema = Command(transaction, """
            CREATE TABLE IF NOT EXISTS Plans (
                Id TEXT PRIMARY KEY NOT NULL,
                Name TEXT NOT NULL,
                NameKey TEXT NOT NULL UNIQUE
            );
            CREATE TABLE IF NOT EXISTS ActivePlan (
                Slot INTEGER PRIMARY KEY CHECK (Slot = 1),
                PlanId TEXT NOT NULL REFERENCES Plans(Id)
            );
            CREATE TABLE IF NOT EXISTS DeletedPlans (Id TEXT PRIMARY KEY NOT NULL);
            """);
        await schema.ExecuteNonQueryAsync();

        var plans = await ReadPlansAsync(transaction);
        if (plans.Count == 0)
        {
            await MigrateAsync(OriginalPlan, allowCreate: true);
            await InsertAsync(transaction, new SavedPlan(OriginalPlan, "Min bordplan"));
            await SetActiveAsync(transaction, OriginalPlan);
        }
        else
        {
            foreach (var plan in plans)
                await MigrateAsync(plan.Id);
        }

        await CleanDeletedAsync(transaction);
        return true;
    });

    public Task<PlanCatalog> ReadAsync() => WithCatalogAsync(ReadCatalogAsync);

    public Task SelectAsync(Guid id) => WithCatalogAsync(async transaction =>
    {
        await RequirePlanAsync(transaction, id);
        await SetActiveAsync(transaction, id);
        return true;
    });

    public Task<Guid> CreateAsync(string name, Guid? copyFrom = null) => WithCatalogAsync(async transaction =>
    {
        string label = await UniqueNameAsync(transaction, name);
        Guid id = Guid.NewGuid();
        try
        {
            if (copyFrom is Guid sourceId)
            {
                await RequirePlanAsync(transaction, sourceId);
                await using var source = new SqliteConnection(ConnectionString(PathFor(sourceId), SqliteOpenMode.ReadOnly));
                await source.OpenAsync();
                await using var target = new SqliteConnection(ConnectionString(PathFor(id), SqliteOpenMode.ReadWriteCreate));
                await target.OpenAsync();
                source.BackupDatabase(target);
            }
            else
            {
                await MigrateAsync(id, allowCreate: true);
            }

            await InsertAsync(transaction, new SavedPlan(id, label));
            await SetActiveAsync(transaction, id);
            return id;
        }
        catch
        {
            // This ID cannot be visible to another session before the catalog transaction commits.
            TryDeleteFiles(id);
            throw;
        }
    });

    public Task<PlanCatalog> RenameAsync(Guid id, string name) => WithCatalogAsync(async transaction =>
    {
        await RequirePlanAsync(transaction, id);
        string label = await UniqueNameAsync(transaction, name, id);
        await using var command = Command(transaction, """
            UPDATE Plans SET Name = $name, NameKey = $key WHERE Id = $id
            """, ("$name", label), ("$key", PlanNames.Key(label)), ("$id", id.ToString("D")));
        await command.ExecuteNonQueryAsync();
        return await ReadCatalogAsync(transaction);
    });

    public async Task<Guid> DeleteAsync(Guid id)
    {
        var next = await WithCatalogAsync(async transaction =>
        {
            var catalog = await ReadCatalogAsync(transaction);
            if (catalog.Plans.All(plan => plan.Id != id))
                throw new PlanRuleException("Bordplanen findes ikke længere.");
            if (catalog.Plans.Count == 1)
                throw new PlanRuleException("Opret en anden bordplan, før du sletter den sidste.");

            Guid next = catalog.ActivePlanId == id
                ? catalog.Plans.First(plan => plan.Id != id).Id : catalog.ActivePlanId;
            await SetActiveAsync(transaction, next);
            await using var command = Command(transaction, """
                DELETE FROM Plans WHERE Id = $id;
                INSERT INTO DeletedPlans (Id) VALUES ($id);
                """, ("$id", id.ToString("D")));
            await command.ExecuteNonQueryAsync();
            return next;
        });

        try
        {
            await WithCatalogAsync(async transaction =>
            {
                await CleanDeletedAsync(transaction);
                return true;
            });
        }
        catch (SqliteException exception)
        {
            logger.LogWarning(exception, "Could not finish removing deleted plan files. Cleanup will retry on startup.");
        }
        return next;
    }

    internal Task<TResult> UsePlanAsync<TResult>(Guid id, Func<PlannerDbContext, Task<TResult>> operation) =>
        WithCatalogAsync(async transaction =>
        {
            // Holding a catalog transaction keeps the plan registered and its file available
            // until the operation completes, even when another session deletes it.
            await RequirePlanAsync(transaction, id);
            await using var db = CreateContext(ConnectionString(PathFor(id), SqliteOpenMode.ReadWrite));
            return await operation(db);
        });

    private async Task<TResult> WithCatalogAsync<TResult>(Func<SqliteTransaction, Task<TResult>> action)
    {
        await using var connection = new SqliteConnection(ConnectionString(Path.Combine(directory, "bordplaner.db"),
            SqliteOpenMode.ReadWriteCreate));
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        TResult result = await action(transaction);
        await transaction.CommitAsync();
        return result;
    }

    internal static string ConnectionString(string path, SqliteOpenMode mode) => new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = mode,
        ForeignKeys = true,
        DefaultTimeout = 10,
        Pooling = false
    }.ToString();

    private string PathFor(Guid id) => Path.Combine(directory,
        id == OriginalPlan ? "bordplan.db" : $"bordplan-{id:N}.db");

    private static PlannerDbContext CreateContext(string connection) =>
        new(new DbContextOptionsBuilder<PlannerDbContext>().UseSqlite(connection).Options);

    private async Task MigrateAsync(Guid id, bool allowCreate = false)
    {
        await using var db = CreateContext(ConnectionString(PathFor(id),
            allowCreate ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite));
        await db.Database.MigrateAsync();
    }

    private static async Task<PlanCatalog> ReadCatalogAsync(SqliteTransaction transaction)
    {
        var plans = await ReadPlansAsync(transaction);
        await using var command = Command(transaction, "SELECT PlanId FROM ActivePlan WHERE Slot = 1");
        return new PlanCatalog(plans, Guid.Parse((string)(await command.ExecuteScalarAsync())!));
    }

    private static async Task<List<SavedPlan>> ReadPlansAsync(SqliteTransaction transaction)
    {
        await using var command = Command(transaction, "SELECT Id, Name FROM Plans ORDER BY rowid");
        await using var reader = await command.ExecuteReaderAsync();
        var plans = new List<SavedPlan>();
        while (await reader.ReadAsync())
            plans.Add(new SavedPlan(Guid.Parse(reader.GetString(0)), reader.GetString(1)));
        return plans;
    }

    private static async Task RequirePlanAsync(SqliteTransaction transaction, Guid id)
    {
        await using var command = Command(transaction, "SELECT 1 FROM Plans WHERE Id = $id", ("$id", id.ToString("D")));
        if (await command.ExecuteScalarAsync() is null)
            throw new PlanRuleException("Bordplanen findes ikke længere. Genindlæs siden for at vælge en anden.");
    }

    private static async Task<string> UniqueNameAsync(SqliteTransaction transaction, string name, Guid? renamedId = null)
    {
        string label = PlanNames.SavedPlan(name);
        await using var command = Command(transaction, "SELECT Id FROM Plans WHERE NameKey = $key",
            ("$key", PlanNames.Key(label)));
        if (await command.ExecuteScalarAsync() is string id && Guid.Parse(id) != renamedId)
            throw new PlanRuleException("Der findes allerede en bordplan med det navn.");
        return label;
    }

    private static async Task InsertAsync(SqliteTransaction transaction, SavedPlan plan)
    {
        await using var command = Command(transaction, "INSERT INTO Plans (Id, Name, NameKey) VALUES ($id, $name, $key)",
            ("$id", plan.Id.ToString("D")), ("$name", plan.Name), ("$key", PlanNames.Key(plan.Name)));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task SetActiveAsync(SqliteTransaction transaction, Guid id)
    {
        await using var command = Command(transaction, """
            INSERT INTO ActivePlan (Slot, PlanId) VALUES (1, $id)
            ON CONFLICT (Slot) DO UPDATE SET PlanId = excluded.PlanId
            """, ("$id", id.ToString("D")));
        await command.ExecuteNonQueryAsync();
    }

    private async Task CleanDeletedAsync(SqliteTransaction transaction)
    {
        var deleted = new List<Guid>();
        await using (var command = Command(transaction, "SELECT Id FROM DeletedPlans"))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                deleted.Add(Guid.Parse(reader.GetString(0)));
        }

        foreach (var id in deleted)
        {
            if (!TryDeleteFiles(id))
                continue;
            await using var command = Command(transaction, "DELETE FROM DeletedPlans WHERE Id = $id", ("$id", id.ToString("D")));
            await command.ExecuteNonQueryAsync();
        }
    }

    private bool TryDeleteFiles(Guid id)
    {
        string path = PathFor(id);
        try
        {
            File.Delete(path);
            File.Delete(path + "-wal");
            File.Delete(path + "-shm");
            File.Delete(path + "-journal");
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Could not remove database files for plan {PlanId}.", id);
            return false;
        }
    }

    private static SqliteCommand Command(SqliteTransaction transaction, string sql, params (string Name, string Value)[] parameters)
    {
        var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return command;
    }
}
