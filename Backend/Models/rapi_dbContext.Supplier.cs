using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel master supplier (rapi_supplier). Ditambahkan manual di luar
/// file hasil scaffold EF Core Power Tools agar regenerasi model tidak
/// menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<rapi_supplier> rapi_supplier { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingSupplier(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<rapi_supplier>(entity =>
        {
            entity.HasKey(e => e.id_supplier).HasName("PRIMARY");

            entity
                .HasCharSet("latin1")
                .UseCollation("latin1_swedish_ci");

            entity.Property(e => e.id_supplier)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.supplier).HasMaxLength(255);
            entity.Property(e => e.no_hp).HasMaxLength(255);
            entity.Property(e => e.alamat).HasMaxLength(255);
            entity.Property(e => e.kota).HasMaxLength(255);
            entity.Property(e => e.norek).HasMaxLength(255);
            entity.Property(e => e.bank).HasMaxLength(255);
            entity.Property(e => e.atasnama).HasMaxLength(255);
            entity.Property(e => e.tampil)
                .HasDefaultValueSql("'1'")
                .HasColumnType("int(11)");
        });
    }
}
