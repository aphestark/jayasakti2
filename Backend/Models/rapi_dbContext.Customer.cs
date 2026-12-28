using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel master customer (customer). Ditambahkan manual di luar
/// file hasil scaffold EF Core Power Tools agar regenerasi model tidak
/// menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<customer> customer { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingCustomer(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<customer>(entity =>
        {
            entity.HasKey(e => e.idcustomer).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb3")
                .UseCollation("utf8mb3_general_ci");

            entity.Property(e => e.idcustomer)
                .IsRequired()
                .HasMaxLength(50)
                .ValueGeneratedNever();

            entity.Property(e => e.nama).HasMaxLength(255);
            entity.Property(e => e.alamat).HasMaxLength(255);
            entity.Property(e => e.telp).HasMaxLength(255);
        });
    }
}
