-- =============================================================================
-- JayaSakti - Tabel master customer (customer)
-- Target  : jayasakti2 dan rapi_db (MariaDB 10.11)
-- Tanggal : 2026-12-28
-- Sifat   : aditif + idempotent. Tabel yang sudah ada TIDAK disentuh.
--
-- Tabel `customer` baru sudah ada di jayasakti2 dengan kolom:
--   idcustomer varchar(50), nama varchar(255), alamat varchar(255), telp varchar(255)
-- Skrip ini membuat tabel yang sama di database lain (mis. rapi_db) agar
-- pemetaan EF Core di Backend/Models/rapi_dbContext.Customer.cs cocok.
--
-- Di jayasakti2, tabel `customer` belum punya PRIMARY KEY. Skrip ini memakai
-- CREATE TABLE IF NOT EXISTS, jadi tabel yang sudah ada tidak diubah. Pada
-- database yang belum punya tabel, `idcustomer` dijadikan PRIMARY KEY.
--
-- Dipakai oleh Backend/Services/CustomerService.cs:
--   GET    /api/customer
--   GET    /api/customer/{id}
--   POST   /api/customer
--   PUT    /api/customer/{id}
--   DELETE /api/customer/{id}
-- =============================================================================

CREATE TABLE IF NOT EXISTS `customer` (
  `idcustomer` VARCHAR(50)  NOT NULL COMMENT 'Kode customer (PK), mis. CS20260001',
  `nama`       VARCHAR(255) DEFAULT NULL COMMENT 'Nama customer',
  `alamat`     VARCHAR(255) DEFAULT NULL COMMENT 'Alamat customer',
  `telp`       VARCHAR(255) DEFAULT NULL COMMENT 'Telepon customer',
  PRIMARY KEY (`idcustomer`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci
  COMMENT='Master customer';
