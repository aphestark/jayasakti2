using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel pembelian (tb_beli, tb_detail_beli). Ditambahkan manual di
/// luar file hasil scaffold EF Core Power Tools agar regenerasi model tidak
/// menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<tb_beli> tb_beli { get; set; }

    public virtual DbSet<tb_detail_beli> tb_detail_beli { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingPembelian(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<tb_beli>(entity =>
        {
            entity.HasKey(e => e.no_tran).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb3")
                .UseCollation("utf8mb3_general_ci");

            entity.Property(e => e.no_tran)
                .HasMaxLength(50)
                .ValueGeneratedNever();

            entity.Property(e => e.kd_supplier).HasMaxLength(50);
            entity.Property(e => e.tgl).HasColumnType("datetime");
            entity.Property(e => e.no_bukti).HasMaxLength(50);

            entity.Property(e => e.jumlah).HasPrecision(20, 2);
            entity.Property(e => e.potongan_harga_beli).HasPrecision(20, 2);
            entity.Property(e => e.potongan_tambahan).HasPrecision(20, 2);
            entity.Property(e => e.nilai_netto).HasPrecision(20, 2);
            entity.Property(e => e.retur).HasPrecision(20, 2);
            entity.Property(e => e.sudah_bayar).HasPrecision(20, 2);
            entity.Property(e => e.sisa_hutang)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");
            entity.Property(e => e.top).HasColumnType("int(11)");
            entity.Property(e => e.tgl_jatuhtempo).HasColumnType("date");
            entity.Property(e => e.selisih)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");
            entity.Property(e => e.total_biaya)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");
            entity.Property(e => e.ppn_masukan)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");
            entity.Property(e => e.total_beli)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");

            entity.HasMany(d => d.tb_detail_beli)
                .WithOne()
                .HasForeignKey(d => d.no_tran)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_tb_detail_beli_beli");
        });

        modelBuilder.Entity<tb_detail_beli>(entity =>
        {
            // Tabel di DB tidak punya primary key; pakai (no_tran, urut)
            // sebagai kunci supaya EF bisa melacak baris saat insert.
            entity.HasKey(e => new { e.no_tran, e.urut });

            entity
                .HasCharSet("utf8mb3")
                .UseCollation("utf8mb3_general_ci");

            entity.Property(e => e.urut).HasColumnType("int(11)");
            entity.Property(e => e.no_tran).HasMaxLength(40);
            entity.Property(e => e.kode_brg).HasMaxLength(20);
            entity.Property(e => e.qty).HasColumnType("double");
            entity.Property(e => e.satuan).HasMaxLength(50);
            entity.Property(e => e.isi_satuan).HasColumnType("double");
            entity.Property(e => e.harga_jual).HasPrecision(20, 2);
            entity.Property(e => e.potongan)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");
            entity.Property(e => e.jumlah_harga_jual).HasPrecision(20, 2);
            entity.Property(e => e.harga_beli).HasPrecision(20, 2);
            entity.Property(e => e.jumlah_harga_beli).HasPrecision(20, 2);
        });
    }
}
