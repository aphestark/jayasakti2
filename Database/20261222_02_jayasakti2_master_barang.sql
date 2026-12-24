-- =============================================================================
-- JayaSakti - Struktur + CONTOH DATA master barang untuk database `jayasakti2`
-- Target  : jayasakti2 (MariaDB 10.11, server sama dengan rapi_db)
-- Tanggal : 2026-12-22
-- Sifat   : CREATE TABLE IF NOT EXISTS + INSERT IGNORE (aman dijalankan ulang)
--
-- Struktur tabel identik dengan hasil migrasi di rapi_db
-- (Database/20261222_01_master_barang_harga.sql), berisi:
--   rapi_brg           : master barang + harga_default (level 1/2/3)
--   rapi_brg_detail    : harga per satuan (multi satuan) + harga1/harga2/harga3
--   rapi_brg_harga_qty : harga berdasarkan qty (qty break) per satuan
--   rapi_harga_level   : label 3 level harga
--
-- Contoh data mencakup:
--   SM0001 SEMEN TIGA RODA     : 1 satuan, 3 level harga
--   CT0001 CAT TEMBOK VINILEX   : multi satuan (PCS, DUS)
--   BT0001 BAUT MUR             : harga berdasarkan qty (4 tier, 3 level harga)
--   PP0001 PIPA PVC             : multi satuan + qty break di satuan BATANG
--   KR0001 KERAMIK PUTIH        : harga_default = 2 (default grosir), multi satuan
--   LB0001 LAKBAN BENING        : hanya harga1 terisi (harga2 & harga3 NULL)
-- =============================================================================

USE `jayasakti2`;

-- 1) Master barang ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS rapi_brg (
  kode_brg varchar(50) NOT NULL,
  nama_brg varchar(255) DEFAULT NULL,
  ukuran varchar(255) DEFAULT '-',
  sup varchar(255) DEFAULT '-',
  merk varchar(255) DEFAULT '-',
  kelompok varchar(255) DEFAULT '-',
  stok double DEFAULT NULL,
  tgl_awal date DEFAULT NULL,
  stok_awal double DEFAULT NULL,
  dijual tinyint(4) DEFAULT 1,
  harga_default tinyint(4) NOT NULL DEFAULT 1 COMMENT 'Level harga default: 1=harga1, 2=harga2, 3=harga3',
  catatan varchar(255) DEFAULT '-',
  PRIMARY KEY (kode_brg)
) ENGINE=InnoDB DEFAULT CHARSET=latin1 COLLATE=latin1_swedish_ci;

-- 2) Label 3 level harga ------------------------------------------------------
CREATE TABLE IF NOT EXISTS rapi_harga_level (
  level tinyint(4) NOT NULL COMMENT '1..3, samakan dengan rapi_brg.harga_default',
  nama varchar(50) NOT NULL,
  keterangan varchar(255) DEFAULT '-',
  PRIMARY KEY (level)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci
  COMMENT='Label 3 level harga jual barang';

INSERT IGNORE INTO rapi_harga_level (level, nama, keterangan) VALUES
  (1, 'Harga 1', 'Harga umum / retail / ecer'),
  (2, 'Harga 2', 'Harga grosir / pelanggan tetap'),
  (3, 'Harga 3', 'Harga distributor / borongan partai');

-- 3) Harga per satuan (multi satuan) -----------------------------------------
CREATE TABLE IF NOT EXISTS rapi_brg_detail (
  id int(11) NOT NULL AUTO_INCREMENT,
  kode_brg varchar(50) DEFAULT NULL,
  satuan varchar(50) DEFAULT NULL,
  isi_satuan double DEFAULT NULL,
  satuan_dasar tinyint(4) NOT NULL DEFAULT 0 COMMENT '1 = satuan dasar (isi_satuan terkecil / acuan stok)',
  hpp decimal(20,0) DEFAULT NULL,
  p_l decimal(20,0) DEFAULT NULL,
  sp decimal(20,0) DEFAULT NULL,
  b1 decimal(20,0) DEFAULT NULL,
  b2 decimal(20,0) DEFAULT NULL,
  b3 decimal(20,0) DEFAULT NULL,
  ec decimal(20,0) DEFAULT NULL,
  harga1 decimal(20,2) DEFAULT NULL COMMENT 'Harga jual level 1 (umum/retail)',
  harga2 decimal(20,2) DEFAULT NULL COMMENT 'Harga jual level 2 (grosir)',
  harga3 decimal(20,2) DEFAULT NULL COMMENT 'Harga jual level 3 (distributor/borongan)',
  pakai_harga_qty tinyint(4) NOT NULL DEFAULT 0 COMMENT '1 = harga satuan ini mengikuti qty break di rapi_brg_harga_qty',
  PRIMARY KEY (id),
  KEY satuan (satuan),
  KEY FK__rapi_brg (kode_brg),
  KEY idx_brg_detail_kode_satuan (kode_brg, satuan)
) ENGINE=InnoDB DEFAULT CHARSET=latin1 COLLATE=latin1_swedish_ci;

-- 4) Harga berdasarkan qty (qty break) ---------------------------------------
CREATE TABLE IF NOT EXISTS rapi_brg_harga_qty (
  id int(11) NOT NULL AUTO_INCREMENT,
  kode_brg varchar(50) NOT NULL,
  satuan varchar(50) NOT NULL,
  min_qty double NOT NULL DEFAULT 1 COMMENT 'Harga berlaku mulai qty ini (inklusif)',
  harga1 decimal(20,2) DEFAULT NULL COMMENT 'Harga jual level 1',
  harga2 decimal(20,2) DEFAULT NULL COMMENT 'Harga jual level 2',
  harga3 decimal(20,2) DEFAULT NULL COMMENT 'Harga jual level 3',
  keterangan varchar(255) DEFAULT '-',
  PRIMARY KEY (id),
  UNIQUE KEY uq_brg_satuan_minqty (kode_brg, satuan, min_qty),
  CONSTRAINT fk_brg_harga_qty_brg FOREIGN KEY (kode_brg)
    REFERENCES rapi_brg (kode_brg) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=latin1 COLLATE=latin1_swedish_ci
  COMMENT='Harga barang berdasarkan qty (qty break) untuk tiap satuan, 3 level harga';

-- 5) CONTOH DATA master barang -----------------------------------------------
INSERT IGNORE INTO rapi_brg
  (kode_brg, nama_brg, ukuran, sup, merk, kelompok, stok, tgl_awal, stok_awal, dijual, harga_default, catatan)
VALUES
  ('SM0001', 'SEMEN TIGA RODA', '50 KG', 'SUP001', 'TIGA RODA', 'SEMEN', 120, '2026-01-01', 0, 1, 1,
   'Contoh: 1 satuan, 3 level harga'),
  ('CT0001', 'CAT TEMBOK VINILEX', '25 KG', 'SUP002', 'VINILEX', 'CAT', 40, '2026-01-01', 0, 1, 1,
   'Contoh: multi satuan PCS & DUS'),
  ('BT0001', 'BAUT MUR', '10 MM', 'SUP003', '-', 'BAUT', 5000, '2026-01-01', 0, 1, 1,
   'Contoh: harga berdasarkan qty'),
  ('PP0001', 'PIPA PVC', '3/4 INCI', 'SUP003', 'RUCIKA', 'PIPA', 300, '2026-01-01', 0, 1, 1,
   'Contoh: multi satuan + qty break di satuan BATANG'),
  ('KR0001', 'KERAMIK PUTIH', '40 X 40 CM', 'SUP004', 'GRANITO', 'KERAMIK', 800, '2026-01-01', 0, 1, 2,
   'Contoh: harga default level 2 (grosir), multi satuan'),
  ('LB0001', 'LAKBAN BENING', '1 INCI', '-', 'DAIMARU', 'ATK', 60, '2026-01-01', 0, 1, 1,
   'Contoh: hanya harga1 terisi, harga2 & harga3 NULL');

-- id ditulis eksplisit agar INSERT IGNORE idempotent (dijalankan ulang = skip).
-- hpp = harga pokok, harga1 = harga umum/retail, harga2 = grosir, harga3 = partai.
-- Kolom legacy (p_l, sp, b1, b2, b3, ec) ikut diisi agar mirip data POS asli.
INSERT IGNORE INTO rapi_brg_detail
  (id, kode_brg, satuan, isi_satuan, satuan_dasar, hpp, p_l, sp, b1, b2, b3, ec,
   harga1, harga2, harga3, pakai_harga_qty)
VALUES
  -- SM0001: 1 satuan, 3 level harga
  (1, 'SM0001', 'SAK', 1, 1, 52000, 58000, 57000, 55000, 55750, 56500, 58000,
   58000, 56500, 55000, 0),
  -- CT0001: multi satuan, 1 DUS = 4 PCS
  (2, 'CT0001', 'PCS', 1, 1, 210000, 245000, 241000, 230000, 234000, 238000, 245000,
   245000, 238000, 230000, 0),
  (3, 'CT0001', 'DUS', 4, 0, 820000, 950000, 935000, 900000, 912500, 925000, 950000,
   950000, 925000, 900000, 0),
  -- BT0001: harga mengikuti qty (lihat rapi_brg_harga_qty)
  (4, 'BT0001', 'PCS', 1, 1, 1200, 1500, 1450, 1300, 1350, 1400, 1500,
   1500, 1400, 1300, 1),
  -- PP0001: multi satuan, 1 IKAT = 10 BATANG, qty break hanya di BATANG
  (5, 'PP0001', 'BATANG', 1, 1, 32000, 38000, 37000, 35000, 35750, 36500, 38000,
   38000, 36500, 35000, 1),
  (6, 'PP0001', 'IKAT', 10, 0, 300000, 360000, 355000, 335000, 341500, 348000, 360000,
   360000, 348000, 335000, 0),
  -- KR0001: harga_default = 2 (grosir), multi satuan 1 DUS = 4 PCS
  (7, 'KR0001', 'PCS', 1, 1, 6500, 8500, 8200, 7800, 8000, 8200, 8500,
   8500, 8200, 7800, 0),
  (8, 'KR0001', 'DUS', 4, 0, 25000, 33000, 32000, 30000, 31000, 32000, 33000,
   33000, 32000, 30000, 0),
  -- LB0001: hanya harga1 terisi
  (9, 'LB0001', 'PCS', 1, 1, 9500, 12000, 0, 0, 0, 0, 12000,
   12000, NULL, NULL, 0);

-- 6) CONTOH DATA harga berdasarkan qty --------------------------------------
-- Aturan: baris dipakai bila min_qty <= qty, diambil min_qty terbesar.
-- Contoh BT0001 PCS: qty 1-9 -> 1500 | 10-49 -> 1450 | 50-99 -> 1400 | >=100 -> 1350
INSERT IGNORE INTO rapi_brg_harga_qty
  (kode_brg, satuan, min_qty, harga1, harga2, harga3, keterangan)
VALUES
  ('BT0001', 'PCS', 1, 1500, 1400, 1300, 'Harga normal'),
  ('BT0001', 'PCS', 10, 1450, 1350, 1250, 'Mulai 10 PCS'),
  ('BT0001', 'PCS', 50, 1400, 1300, 1200, 'Mulai 50 PCS'),
  ('BT0001', 'PCS', 100, 1350, 1250, 1150, 'Mulai 100 PCS'),
  ('PP0001', 'BATANG', 1, 38000, 36500, 35000, 'Harga normal'),
  ('PP0001', 'BATANG', 5, 37000, 35500, 34000, 'Mulai 5 batang'),
  ('PP0001', 'BATANG', 20, 35500, 34000, 32500, 'Mulai 20 batang');

