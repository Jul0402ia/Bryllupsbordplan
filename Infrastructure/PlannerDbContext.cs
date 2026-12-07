using Bryllupsbordplan.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bryllupsbordplan.Infrastructure;

public sealed class PlannerDbContext(DbContextOptions<PlannerDbContext> options) : DbContext(options)
{
    public DbSet<PlanTable> Tables => Set<PlanTable>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<TableLink> TableLinks => Set<TableLink>();
    public DbSet<PlanRoom> RoomSettings => Set<PlanRoom>();
    public DbSet<RoomDecoration> Decorations => Set<RoomDecoration>();

    public DbSet<GuestConflict> GuestConflicts => Set<GuestConflict>();
    public DbSet<GuestNeed> GuestNeeds => Set<GuestNeed>();
    public DbSet<GuestNeedAssignment> GuestNeedAssignments => Set<GuestNeedAssignment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var room = model.Entity<PlanRoom>();
        room.Property(settings => settings.Id).ValueGeneratedNever();
        room.Ignore(settings => settings.Size);
        room.Property(settings => settings.WidthCm).HasDefaultValue(RoomSize.DefaultWidth);
        room.Property(settings => settings.DepthCm).HasDefaultValue(RoomSize.DefaultDepth);
        room.ToTable("RoomSettings", table => table.HasCheckConstraint("SingleRoom", "Id = 1"));
        room.HasData(new PlanRoom());

        model.Entity<RoomDecoration>().Property(decoration => decoration.Id).ValueGeneratedNever();

        var tables = model.Entity<PlanTable>();
        tables.Ignore(table => table.Size);
        tables.Property(table => table.Id).ValueGeneratedNever();
        tables.Property(table => table.SeatSpacingCm).HasDefaultValue(RoomGeometry.MinimumSeatSpacingCm);
        tables.HasIndex(table => table.NameKey).IsUnique();
        tables.HasMany(table => table.Seats).WithOne()
            .HasForeignKey(seat => seat.TableId).OnDelete(DeleteBehavior.Cascade);
        tables.Navigation(table => table.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);

        var links = model.Entity<TableLink>();
        links.HasKey(link => new { link.FirstTableId, link.SecondTableId });
        links.HasOne<PlanTable>().WithMany().HasForeignKey(link => link.FirstTableId)
            .OnDelete(DeleteBehavior.Cascade);
        links.HasOne<PlanTable>().WithMany().HasForeignKey(link => link.SecondTableId)
            .OnDelete(DeleteBehavior.Cascade);
        links.ToTable("TableConnections",
            table => table.HasCheckConstraint("DifferentTables", "FirstTableId <> SecondTableId"));

        var seats = model.Entity<Seat>();
        seats.Property(seat => seat.Id).ValueGeneratedNever();
        seats.HasIndex(seat => new { seat.TableId, seat.Number }).IsUnique();
        seats.ToTable("Seats", table => table.HasCheckConstraint("SeatNumber", "Number BETWEEN 1 AND 20"));

        var needs = model.Entity<GuestNeed>();
        needs.HasKey(need => need.Key);
        needs.Property(need => need.Color).HasDefaultValue(GuestNeedColor.Brown);
        var assignments = model.Entity<GuestNeedAssignment>();
        assignments.HasKey(assignment => new { assignment.GuestId, assignment.NeedKey });
        assignments.HasOne<Guest>().WithMany().HasForeignKey(assignment => assignment.GuestId)
            .OnDelete(DeleteBehavior.Cascade);
        assignments.HasOne<GuestNeed>().WithMany().HasForeignKey(assignment => assignment.NeedKey)
            .OnDelete(DeleteBehavior.Restrict);

        var conflicts = model.Entity<GuestConflict>();
        conflicts.HasKey(conflict => new { conflict.FirstGuestId, conflict.SecondGuestId });
        conflicts.HasOne<Guest>().WithMany().HasForeignKey(conflict => conflict.FirstGuestId)
            .OnDelete(DeleteBehavior.Cascade);
        conflicts.HasOne<Guest>().WithMany().HasForeignKey(conflict => conflict.SecondGuestId)
            .OnDelete(DeleteBehavior.Cascade);
        conflicts.ToTable("GuestConflicts", table =>
        {
            table.HasCheckConstraint("DifferentGuests", "FirstGuestId <> SecondGuestId");
            table.HasCheckConstraint("NonnegativeDistance", "MinimumBetween >= 0");
        });

        var guests = model.Entity<Guest>();
        guests.Ignore(guest => guest.Appearance);
        guests.Property(guest => guest.Id).ValueGeneratedNever();
        guests.HasIndex(guest => guest.NameKey).IsUnique();
        guests.HasIndex(guest => guest.SeatId).IsUnique();
        guests.HasOne<Seat>().WithOne().HasForeignKey<Guest>(guest => guest.SeatId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
