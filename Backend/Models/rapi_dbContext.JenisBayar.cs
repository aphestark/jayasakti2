using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel master jenis bayar (jenis_bayar). Ditambahkan manual
/// di luar file hasil scaffold EF Core Power Tools agar regenerasi model
/// tidak menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<jenis_bayar> jenis_bayar { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingJenisBayar(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<jenis_bayar>(entity =>
        {
            entity.HasKey(e => e.id).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb4")
                .UseCollation("utf8mb4_general_ci");

            entity.Property(e => e.id)
                .HasColumnType("int(11)")
                .ValueGeneratedOnAdd();

            entity.Property(e => e.create_time).HasColumnType("datetime");

            entity.Property(e => e.name).HasMaxLength(255);

            entity.Property(e => e.photo).HasColumnType("longtext");
        });
    }
}
