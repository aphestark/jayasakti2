using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel kartu stok (kartustok). Ditambahkan manual di luar file
/// hasil scaffold EF Core Power Tools agar regenerasi model tidak menghapus
/// pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<kartustok> kartustok { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingKartuStok(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<kartustok>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb3")
                .UseCollation("utf8mb3_general_ci");

            entity.Property(e => e.Id)
                .HasColumnType("bigint(20)")
                .ValueGeneratedOnAdd();

            entity.Property(e => e.tgl)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("current_timestamp()")
                .HasColumnType("timestamp");

            entity.Property(e => e.noreferensi)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.kode_brg)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.masuk)
                .HasPrecision(10, 2)
                .HasDefaultValueSql("'0.00'");

            entity.Property(e => e.keluar)
                .HasPrecision(10, 2)
                .HasDefaultValueSql("'0.00'");

            entity.Property(e => e.sisa_stok)
                .HasPrecision(10, 2)
                .HasDefaultValueSql("'0.00'");
        });
    }
}
