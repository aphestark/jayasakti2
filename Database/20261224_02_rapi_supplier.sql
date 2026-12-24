-- =============================================================================
-- JayaSakti - Tabel master supplier (rapi_supplier)
-- Target  : rapi_db dan jayasakti2 (MariaDB 10.11)
-- Tanggal : 2026-12-24
-- Sifat   : aditif + idempotent. Tabel yang sudah ada TIDAK disentuh.
--
-- Masalah yang diperbaiki:
--   Tabel rapi_supplier hanya ada di rapi_db. Backend saat ini terhubung ke
--   jayasakti2 (lihat Backend/appsettings.json), sehingga GET /api/supplier
--   dan POST /api/supplier mengembalikan HTTP 500:
--     Table 'jayasakti2.rapi_supplier' doesn't exist
--   Halaman /supplier tampil "Terjadi kesalahan di server" dan form
--   Tambah Supplier tidak bisa disimpan.
--
-- DDL di bawah disalin persis dari struktur rapi_supplier di rapi_db
-- (SHOW CREATE TABLE, 2026-12-24), agar pemetaan EF Core di
-- Backend/Models/rapi_dbContext.Supplier.cs cocok di kedua database.
--
-- Dipakai oleh Backend/Services/SupplierService.cs:
--   GET    /api/supplier
--   GET    /api/supplier/{id}
--   POST   /api/supplier
--   PUT    /api/supplier/{id}
--   DELETE /api/supplier/{id}
-- =============================================================================

CREATE TABLE IF NOT EXISTS rapi_supplier (
  id_supplier VARCHAR(50)  NOT NULL COMMENT 'Kode supplier (PK), mis. S00001',
  supplier    VARCHAR(255) DEFAULT NULL COMMENT 'Nama supplier',
  no_hp       VARCHAR(255) DEFAULT NULL,
  alamat      VARCHAR(255) DEFAULT NULL,
  kota        VARCHAR(255) DEFAULT NULL,
  norek       VARCHAR(255) DEFAULT NULL COMMENT 'Nomor rekening bank',
  bank        VARCHAR(255) DEFAULT NULL,
  atasnama    VARCHAR(255) DEFAULT NULL COMMENT 'Nama pemilik rekening',
  tampil      INT(11)      DEFAULT 1 COMMENT '1 = tampil di daftar pilihan supplier',
  PRIMARY KEY (id_supplier)
) ENGINE=InnoDB DEFAULT CHARSET=latin1 COLLATE=latin1_swedish_ci
  COMMENT='Master supplier';

-- Contoh data untuk jayasakti2 (sandbox). INSERT IGNORE: aman dijalankan
-- ulang dan tidak menimpa data yang sudah ada. Di rapi_db, baris-baris ini
-- hanya ditambahkan bila kodenya belum dipakai.
INSERT IGNORE INTO rapi_supplier
  (id_supplier, supplier, no_hp, alamat, kota, norek, bank, atasnama, tampil) VALUES
  ('S00001', 'PT Contoh Bangunan', '081200000001', 'Jl. Contoh No. 1', 'Jakarta', '1234567890', 'BCA', 'PT Contoh Bangunan', 1),
  ('S00002', 'CV Contoh Jaya', '081200000002', 'Jl. Contoh No. 2', 'Bandung', '0987654321', 'MANDIRI', 'CV Contoh Jaya', 1);
