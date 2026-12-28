using Microsoft.EntityFrameworkCore;


namespace Shared.Data;

public class SensorDbContext(DbContextOptions<SensorDbContext> options) : DbContext(options)
{
    public DbSet<Sensor> Sensors => Set<Sensor>();
    public DbSet<Measurement> Measurements => Set<Measurement>();
    public DbSet<ConsensusValue> ConsensusValues => Set<ConsensusValue>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Sensor>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).HasMaxLength(64);
            e.Property(s => s.TimeZoneId).HasMaxLength(64);
            e.Property(s => s.Quality).HasConversion<string>().HasMaxLength(16);
            e.Property(s => s.State).HasConversion<string>().HasMaxLength(16);
        });

        b.Entity<Measurement>(e =>
        {
            e.HasOne(m => m.Sensor).WithMany(s => s.Measurements).HasForeignKey(m => m.SensorId);
            e.Property(m => m.Quality).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(m => m.MeasuredAtUtc);                     // ConsensusService čita po minutu
            e.HasIndex(m => new { m.SensorId, m.MeasuredAtUtc });  // istorija jednog senzora
        });

        b.Entity<ConsensusValue>(e => e.HasIndex(c => c.WindowStartUtc).IsUnique());
    }
}