using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel pendukung harga master barang: 3 level harga
/// (harga1/harga2/harga3) per satuan, harga berdasarkan qty (qty break),
/// dan label level harga. Ditambahkan manual di luar file hasil scaffold
/// EF Core Power Tools agar regenerasi model tidak menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<rapi_brg_harga_qty> rapi_brg_harga_qty { get; set; }

    public virtual DbSet<rapi_harga_level> rapi_harga_level { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingMasterBarangHarga(ModelBuilder modelBuilder)
    {
        // Kolom baru pada tabel yang sudah ada (rapi_brg & rapi_brg_detail).
        // Tipe/precision disamakan dengan DDL di Database/20261222_01_master_barang_harga.sql.
        modelBuilder.Entity<rapi_brg>(entity =>
        {
            entity.Property(e => e.harga_default).HasColumnType("tinyint(4)");
        });

        modelBuilder.Entity<rapi_brg_detail>(entity =>
        {
            entity.Property(e => e.satuan_dasar).HasColumnType("tinyint(4)");
            entity.Property(e => e.harga1).HasPrecision(20, 2);
            entity.Property(e => e.harga2).HasPrecision(20, 2);
            entity.Property(e => e.harga3).HasPrecision(20, 2);
            entity.Property(e => e.pakai_harga_qty).HasColumnType("tinyint(4)");
        });

        modelBuilder.Entity<rapi_brg_harga_qty>(entity =>
        {
            entity.HasKey(e => e.id).HasName("PRIMARY");

            entity
                .HasCharSet("latin1")
                .UseCollation("latin1_swedish_ci");

            entity.HasIndex(e => new { e.kode_brg, e.satuan, e.min_qty }, "uq_brg_satuan_minqty")
                .IsUnique();

            entity.HasOne(d => d.rapi_brg)
                .WithMany(p => p.rapi_brg_harga_qty)
                .HasForeignKey(d => d.kode_brg)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_brg_harga_qty_brg");

            entity.Property(e => e.id).HasColumnType("int(11)");
            entity.Property(e => e.kode_brg)
                .IsRequired()
                .HasMaxLength(50);
            entity.Property(e => e.satuan)
                .IsRequired()
                .HasMaxLength(50);
            entity.Property(e => e.harga1).HasPrecision(20, 2);
            entity.Property(e => e.harga2).HasPrecision(20, 2);
            entity.Property(e => e.harga3).HasPrecision(20, 2);
            entity.Property(e => e.keterangan).HasMaxLength(255);
        });

        modelBuilder.Entity<rapi_harga_level>(entity =>
        {
            entity.HasKey(e => e.level).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb4")
                .UseCollation("utf8mb4_general_ci");

            entity.Property(e => e.level)
                .HasColumnType("tinyint(4)")
                .ValueGeneratedNever();
            entity.Property(e => e.nama)
                .IsRequired()
                .HasMaxLength(50);
            entity.Property(e => e.keterangan).HasMaxLength(255);
        });
    }
}
