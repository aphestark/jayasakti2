using Microsoft.EntityFrameworkCore;

namespace Backend.Models;

/// <summary>
/// Pemetaan tabel nota baru: nota_retail, nota_grosir, dan nota_detail.
/// Ditambahkan manual di luar file hasil scaffold EF Core Power Tools agar
/// regenerasi model tidak menghapus pemetaan ini.
/// </summary>
public partial class rapi_dbContext
{
    public virtual DbSet<nota_retail> nota_retail { get; set; }

    public virtual DbSet<nota_grosir> nota_grosir { get; set; }

    public virtual DbSet<nota_detail> nota_detail { get; set; }

    /// <summary>
    /// Dipanggil dari <see cref="OnModelCreatingPartial"/> (rapi_dbContext.AppSetting.cs).
    /// </summary>
    partial void OnModelCreatingNota(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<nota_retail>(entity =>
        {
            entity.HasKey(e => e.invoice).HasName("PRIMARY");

            entity
                .ToTable("nota_retail", tb => tb.HasComment("Retail; :tutup kasir berlaku hanya untuk retail,nomer nota :/R,1 Reta\r\n"))
                .HasCharSet("latin1")
                .UseCollation("latin1_swedish_ci");

            entity.Property(e => e.invoice).HasMaxLength(40);
            entity.Property(e => e.tgl_jual).HasColumnType("datetime");
            entity.Property(e => e.tgljatuhtempo).HasColumnType("tinyblob");
            entity.Property(e => e.user_id).HasMaxLength(20);
            entity.Property(e => e.id_customer)
                .HasMaxLength(40)
                .HasDefaultValueSql("'RETAIL'");
            entity.Property(e => e.kode_sales)
                .HasMaxLength(20)
                .HasDefaultValueSql("'COBA'");
            entity.Property(e => e.total_nota).HasPrecision(30);
            entity.Property(e => e.diskon_nota).HasPrecision(30);
            entity.Property(e => e.total_grand).HasPrecision(30);
            entity.Property(e => e.total_hpp).HasPrecision(30);
            entity.Property(e => e.bayar).HasPrecision(30);
            entity.Property(e => e.jenis_tran).HasColumnType("tinyint(4)");
            entity.Property(e => e.jenis_bayar).HasColumnType("int(11)");
            entity.Property(e => e.status_lunas).HasColumnType("tinyint(4)");
            entity.Property(e => e.status_data).HasColumnType("tinyint(4)");
        });

        modelBuilder.Entity<nota_grosir>(entity =>
        {
            entity.HasKey(e => e.invoice).HasName("PRIMARY");

            entity
                .ToTable("nota_grosir", tb => tb.HasComment("Retail; :tutup kasir berlaku hanya untuk retail,nomer nota :/R,1 Reta\r\n"))
                .HasCharSet("latin1")
                .UseCollation("latin1_swedish_ci");

            entity.Property(e => e.invoice).HasMaxLength(40);
            entity.Property(e => e.tgl_jual).HasColumnType("datetime");
            entity.Property(e => e.tgljatuhtempo).HasColumnType("tinyblob");
            entity.Property(e => e.user_id).HasMaxLength(20);
            entity.Property(e => e.id_customer)
                .HasMaxLength(40)
                .HasDefaultValueSql("'RETAIL'");
            entity.Property(e => e.kode_sales)
                .HasMaxLength(20)
                .HasDefaultValueSql("'COBA'");
            entity.Property(e => e.total_nota).HasPrecision(30);
            entity.Property(e => e.diskon_nota).HasPrecision(30);
            entity.Property(e => e.total_grand).HasPrecision(30);
            entity.Property(e => e.total_hpp).HasPrecision(30);
            entity.Property(e => e.bayar).HasPrecision(30);
            entity.Property(e => e.jenis_tran).HasColumnType("tinyint(4)");
            entity.Property(e => e.status_lunas).HasColumnType("tinyint(4)");
            entity.Property(e => e.status_data).HasColumnType("tinyint(4)");
        });

        modelBuilder.Entity<nota_detail>(entity =>
        {
            entity.HasKey(e => e.id).HasName("PRIMARY");

            entity
                .ToTable("nota_detail")
                .HasCharSet("latin1")
                .UseCollation("latin1_swedish_ci");

            entity.HasIndex(e => e.invoice, "FK_nota_detail_nota");

            entity.Property(e => e.id)
                .HasColumnType("bigint(20)")
                .ValueGeneratedOnAdd();
            entity.Property(e => e.nourut).HasColumnType("smallint(6)");
            entity.Property(e => e.invoice).HasMaxLength(40);
            entity.Property(e => e.kodebrg).HasMaxLength(20);
            entity.Property(e => e.qty).HasColumnType("double");
            entity.Property(e => e.satuan).HasMaxLength(50);
            entity.Property(e => e.isi_satuan).HasColumnType("double");
            entity.Property(e => e.harga).HasPrecision(20, 2);
            entity.Property(e => e.jumlah).HasPrecision(20, 2);
            entity.Property(e => e.hpp).HasPrecision(20, 2);
            entity.Property(e => e.coli).HasColumnType("double");
            entity.Property(e => e.catatan_sj).HasMaxLength(255);
        });
    }
}
