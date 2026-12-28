using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel kartu hutang (tb_kartuhutang, tb_kartuhutang_detail).
/// Ditambahkan manual di luar file hasil scaffold EF Core Power Tools agar
/// regenerasi model tidak menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<tb_kartuhutang> tb_kartuhutang { get; set; }

    public virtual DbSet<tb_kartuhutang_detail> tb_kartuhutang_detail { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingKartuHutang(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<tb_kartuhutang>(entity =>
        {
            entity.HasKey(e => e.no_bukti).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb3")
                .UseCollation("utf8mb3_general_ci");

            entity.Property(e => e.no_bukti)
                .HasMaxLength(50)
                .ValueGeneratedNever();

            entity.Property(e => e.tgl_pelunasan).HasColumnType("datetime");
            entity.Property(e => e.tgl_posting).HasColumnType("datetime");

            entity.Property(e => e.keterangan)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.pembayaran_dengan)
                .IsRequired()
                .HasMaxLength(255)
                .HasDefaultValueSql("'0'");

            entity.Property(e => e.kode_supplier)
                .IsRequired()
                .HasMaxLength(255)
                .HasDefaultValueSql("'-'");

            entity.Property(e => e.total_nota_pelunasan).HasPrecision(20, 2);
            entity.Property(e => e.total_retur).HasPrecision(20, 2);

            entity.Property(e => e.total_potongan)
                .HasPrecision(20, 2)
                .HasDefaultValueSql("'0.00'");

            entity.Property(e => e.total_potongan_percent).HasColumnType("double");
            entity.Property(e => e.pembulatan).HasPrecision(20, 2);
            entity.Property(e => e.total_pelunasan).HasPrecision(20, 2);

            entity.HasMany(d => d.tb_kartuhutang_detail)
                .WithOne()
                .HasForeignKey(d => d.no_bukti)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_tb_kartuhutang_detail_kartuhutang");
        });

        modelBuilder.Entity<tb_kartuhutang_detail>(entity =>
        {
            entity.HasKey(e => new { e.urut, e.no_bukti }).HasName("PRIMARY");

            entity
                .HasCharSet("utf8mb3")
                .UseCollation("utf8mb3_general_ci");

            entity.Property(e => e.urut)
                .HasColumnType("int(11)")
                .ValueGeneratedNever();

            entity.Property(e => e.no_bukti)
                .HasMaxLength(50)
                .ValueGeneratedNever();

            entity.Property(e => e.no_nota)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.total_nota).HasPrecision(20, 2);
            entity.Property(e => e.sudah_bayar).HasPrecision(20, 2);
            entity.Property(e => e.sisa_bayar).HasPrecision(20, 2);
        });
    }
}
