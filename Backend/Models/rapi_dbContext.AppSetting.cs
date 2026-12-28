using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;

namespace Backend.Models;

/// <summary>
/// Konfigurasi tambahan untuk rapi_dbContext, di luar file hasil scaffold
/// EF Core Power Tools. Dengan cara ini, regenerasi model tidak menghapus
/// pemetaan tabel app_setting.
/// </summary>
public partial class rapi_dbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // Tabel charset utf8mb4 (bukan latin1 seperti sebagian besar tabel POS),
        // agar nama toko bisa memuat karakter non-latin.
        modelBuilder
            .Entity<app_setting>()
            .UseCollation("utf8mb4_general_ci")
            .HasCharSet("utf8mb4");

        modelBuilder.Entity<app_setting>(entity =>
        {
            entity.HasKey(e => e.setting_key).HasName("PRIMARY");

            entity.Property(e => e.setting_key)
                .HasMaxLength(50)
                .ValueGeneratedNever();

            entity.Property(e => e.setting_value)
                .HasMaxLength(255)
                .HasDefaultValue(string.Empty);

            // Nilai default/ON UPDATE diurus oleh MySQL, bukan oleh EF.
            entity.Property(e => e.updated_at)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .ValueGeneratedOnAddOrUpdate();
        });

        // Pemetaan tabel pendukung harga master barang ada di file terpisah:
        // rapi_dbContext.MasterBarangHarga.cs (rapi_brg_harga_qty, rapi_harga_level).
        OnModelCreatingMasterBarangHarga(modelBuilder);

        // Pemetaan master supplier ada di file terpisah:
        // rapi_dbContext.Supplier.cs (rapi_supplier).
        OnModelCreatingSupplier(modelBuilder);

        // Pemetaan tabel nota baru ada di file terpisah:
        // rapi_dbContext.Nota.cs (nota_retail, nota_grosir, nota_detail).
        OnModelCreatingNota(modelBuilder);

        // Pemetaan master jenis bayar ada di file terpisah:
        // rapi_dbContext.JenisBayar.cs (rapi_jenisbayar).
        OnModelCreatingJenisBayar(modelBuilder);

        // Pemetaan kartu stok ada di file terpisah:
        // rapi_dbContext.KartuStok.cs (kartustok).
        OnModelCreatingKartuStok(modelBuilder);

        // Pemetaan pembelian ada di file terpisah:
        // rapi_dbContext.Pembelian.cs (tb_beli, tb_detail_beli).
        OnModelCreatingPembelian(modelBuilder);

        // Pemetaan master customer ada di file terpisah:
        // rapi_dbContext.Customer.cs (customer).
        OnModelCreatingCustomer(modelBuilder);

        // Pemetaan kartu hutang ada di file terpisah:
        // rapi_dbContext.KartuHutang.cs (tb_kartuhutang, tb_kartuhutang_detail).
        OnModelCreatingKartuHutang(modelBuilder);
    }

    /// <summary>
    /// Implementasi ada di rapi_dbContext.MasterBarangHarga.cs.
    /// </summary>
    partial void OnModelCreatingMasterBarangHarga(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.Supplier.cs.
    /// </summary>
    partial void OnModelCreatingSupplier(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.Nota.cs.
    /// </summary>
    partial void OnModelCreatingNota(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.JenisBayar.cs.
    /// </summary>
    partial void OnModelCreatingJenisBayar(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.KartuStok.cs.
    /// </summary>
    partial void OnModelCreatingKartuStok(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.Pembelian.cs.
    /// </summary>
    partial void OnModelCreatingPembelian(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.Customer.cs.
    /// </summary>
    partial void OnModelCreatingCustomer(ModelBuilder modelBuilder);

    /// <summary>
    /// Implementasi ada di rapi_dbContext.KartuHutang.cs.
    /// </summary>
    partial void OnModelCreatingKartuHutang(ModelBuilder modelBuilder);
}
