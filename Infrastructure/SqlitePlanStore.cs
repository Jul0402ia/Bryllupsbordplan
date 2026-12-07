using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Bryllupsbordplan.Infrastructure;

public sealed class SqlitePlanStore(SqlitePlanCatalog catalog) : IPlanStore
{
    public Task<SeatingPlan> ReadAsync(Guid planId) => catalog.UsePlanAsync(planId, ReadPlanAsync);

    private static async Task<SeatingPlan> ReadPlanAsync(PlannerDbContext db)
    {
        await db.Database.OpenConnectionAsync();
        var connection = (SqliteConnection)db.Database.GetDbConnection();

        // Read one saved state without reserving the SQLite writer lock.
        await using var transaction = connection.BeginTransaction(deferred: true);
        await db.Database.UseTransactionAsync(transaction);
        var tables = await db.Tables.AsNoTracking().Include(table => table.Seats).ToArrayAsync();
        var guests = await db.Guests.AsNoTracking().ToArrayAsync();
        var links = await db.TableLinks.AsNoTracking().ToArrayAsync();
        var room = await db.RoomSettings.AsNoTracking().SingleAsync();
        var decorations = await db.Decorations.AsNoTracking().ToArrayAsync();
        var needs = await db.GuestNeeds.AsNoTracking().ToArrayAsync();
        var assignments = await db.GuestNeedAssignments.AsNoTracking().ToArrayAsync();
        var conflicts = await db.GuestConflicts.AsNoTracking().ToArrayAsync();
        await transaction.CommitAsync();
        return new SeatingPlan(tables, guests, links, room, decorations, needs, assignments, conflicts);
    }

    public Task<SeatingPlan> UpdateAsync(Guid planId, Action<SeatingPlan> change) =>
        catalog.UsePlanAsync(planId, db => UpdatePlanAsync(db, change));

    private static async Task<SeatingPlan> UpdatePlanAsync(PlannerDbContext db, Action<SeatingPlan> change)
    {
        // SQLite reserves the writer lock before domain rules read the current assignments.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var tables = await db.Tables.Include(table => table.Seats).ToArrayAsync();
        var seats = tables.SelectMany(table => table.Seats).ToArray();
        var guests = await db.Guests.ToArrayAsync();
        var links = await db.TableLinks.ToArrayAsync();
        var room = await db.RoomSettings.SingleAsync();
        var decorations = await db.Decorations.ToArrayAsync();
        var needs = await db.GuestNeeds.ToArrayAsync();
        var assignments = await db.GuestNeedAssignments.ToArrayAsync();
        var conflicts = await db.GuestConflicts.ToArrayAsync();
        var plan = new SeatingPlan(tables, guests, links, room, decorations, needs, assignments, conflicts);

        change(plan);

        Sync(db.Tables, tables, plan.Tables);
        Sync(db.Seats, seats, plan.Tables.SelectMany(table => table.Seats).ToArray());
        Sync(db.Guests, guests, plan.Guests);
        Sync(db.TableLinks, links, plan.Links);
        Sync(db.Decorations, decorations, plan.Decorations);
        Sync(db.GuestNeedAssignments, assignments, plan.NeedAssignments);
        Sync(db.GuestNeeds, needs, plan.Needs);
        Sync(db.GuestConflicts, conflicts, plan.Conflicts);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return plan;
    }

    private static void Sync<TEntity>(
        DbSet<TEntity> set, IReadOnlyCollection<TEntity> before, IReadOnlyCollection<TEntity> after)
        where TEntity : class
    {
        set.RemoveRange(before.Except(after));
        set.AddRange(after.Except(before));
    }
}
