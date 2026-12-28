-- =============================================================================
-- JayaSakti - Tabel kartu hutang (tb_kartuhutang, tb_kartuhutang_detail)
-- Target  : rapi_db dan jayasakti2 (MariaDB 10.11)
-- Tanggal : 2026-12-28
-- Sifat   : aditif + idempotent. Tabel yang sudah ada TIDAK disentuh.
--
-- Tabel sudah ada di jayasakti2 serta database lama (pembelian, sumberjadi_*),
-- tetapi belum ada di rapi_db. DDL di bawah disalin persis dari struktur di
-- jayasakti2 agar database lain (mis. rapi_db) punya tabel yang sama.
--
--   tb_kartuhutang        : header pelunasan hutang ke supplier
--                           (PK no_bukti)
--   tb_kartuhutang_detail : nota yang dilunasi oleh satu bukti pelunasan
--                           (PK gabungan urut + no_bukti)
-- =============================================================================

CREATE TABLE IF NOT EXISTS `tb_kartuhutang` (
  `no_bukti` varchar(50) NOT NULL,
  `tgl_pelunasan` datetime NOT NULL,
  `tgl_posting` datetime NOT NULL,
  `keterangan` varchar(50) NOT NULL,
  `pembayaran_dengan` varchar(255) NOT NULL DEFAULT '0',
  `kode_supplier` varchar(255) NOT NULL DEFAULT '-',
  `total_nota_pelunasan` decimal(20,2) NOT NULL,
  `total_retur` decimal(20,2) NOT NULL,
  `total_potongan` decimal(20,2) NOT NULL DEFAULT 0.00,
  `total_potongan_percent` double NOT NULL,
  `pembulatan` decimal(20,2) NOT NULL,
  `total_pelunasan` decimal(20,2) NOT NULL,
  PRIMARY KEY (`no_bukti`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;

CREATE TABLE IF NOT EXISTS `tb_kartuhutang_detail` (
  `urut` int(11) NOT NULL,
  `no_bukti` varchar(50) NOT NULL,
  `no_nota` varchar(50) NOT NULL,
  `total_nota` decimal(20,2) NOT NULL,
  `sudah_bayar` decimal(20,2) NOT NULL,
  `sisa_bayar` decimal(20,2) NOT NULL,
  PRIMARY KEY (`urut`,`no_bukti`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
