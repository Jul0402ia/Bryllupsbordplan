using Bryllupsbordplan.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bryllupsbordplan.Infrastructure;

public sealed class PlannerDbContext(DbContextOptions<PlannerDbContext> options) : DbContext(options)
{
    public DbSet<PlanTable> Tables => Set<PlanTable>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<TableLink> TableLinks => Set<TableLink>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var tables = model.Entity<PlanTable>();
        tables.Property(table => table.Id).ValueGeneratedNever();
        tables.HasIndex(table => table.NameKey).IsUnique();
        tables.HasMany(table => table.Seats).WithOne()
            .HasForeignKey(seat => seat.TableId).OnDelete(DeleteBehavior.Cascade);
        tables.Navigation(table => table.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);

        var links = model.Entity<TableLink>();
        links.HasKey(link => link.LeftTableId);
        links.Property(link => link.LeftTableId).ValueGeneratedNever();
        links.HasIndex(link => link.RightTableId).IsUnique();
        links.HasOne<PlanTable>().WithOne().HasForeignKey<TableLink>(link => link.LeftTableId)
            .OnDelete(DeleteBehavior.Cascade);
        links.HasOne<PlanTable>().WithOne().HasForeignKey<TableLink>(link => link.RightTableId)
            .OnDelete(DeleteBehavior.Cascade);
        links.ToTable("TableLinks", table => table.HasCheckConstraint("DifferentTables", "LeftTableId <> RightTableId"));

        var seats = model.Entity<Seat>();
        seats.Property(seat => seat.Id).ValueGeneratedNever();
        seats.HasIndex(seat => new { seat.TableId, seat.Number }).IsUnique();
        seats.ToTable("Seats", table => table.HasCheckConstraint("SeatNumber", "Number BETWEEN 1 AND 20"));

        var guests = model.Entity<Guest>();
        guests.Ignore(guest => guest.Appearance);
        guests.Property(guest => guest.Id).ValueGeneratedNever();
        guests.HasIndex(guest => guest.NameKey).IsUnique();
        guests.HasIndex(guest => guest.SeatId).IsUnique();
        guests.HasOne<Seat>().WithOne().HasForeignKey<Guest>(guest => guest.SeatId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
