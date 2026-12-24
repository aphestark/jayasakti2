-- =============================================================================
-- JayaSakti - CONTOH barang KABEL dengan multi harga (harga1/harga2/harga3),
-- harga beda per satuan, dan harga beda per qty. Target: database `jayasakti2`.
-- Tanggal : 2026-12-23
-- Sifat   : idempotent (baris contoh KL0001 dihapus lalu ditulis ulang)
--
-- Barang: KL0001 KABEL NYM 2 X 1.5 MM (kelompok KABEL)
--   Satuan METER (dasar, isi 1)  : harga1 7.000 | harga2 6.750 | harga3 6.500
--   Satuan ROLL  (isi 100 METER) : harga1 650.000 | harga2 630.000 | harga3 610.000
--
-- Harga per qty (rapi_brg_harga_qty), tiap level harga ikut turun:
--   METER : 1 -> 7.000/6.750/6.500 | 50 -> 6.800/6.500/6.250 | 100 -> 6.600/6.300/6.000
--   ROLL  : 1 -> 650.000/630.000/610.000 | 2 -> 635.000/615.000/595.000
--           5 -> 620.000/600.000/580.000
--
-- Level: 1 = umum/retail, 2 = grosir, 3 = distributor/borongan.
-- Kolom legacy (p_l, sp, b1, b2, b3, ec) ikut diisi seperti data POS asli:
--   ec = harga1, b3 = harga2, b1 = harga3.
-- =============================================================================

USE `jayasakti2`;

-- 1) Header barang -------------------------------------------------------------
INSERT INTO rapi_brg
  (kode_brg, nama_brg, ukuran, sup, merk, kelompok, stok, tgl_awal, stok_awal,
   dijual, harga_default, catatan)
VALUES
  ('KL0001', 'KABEL NYM 2 X 1.5 MM', '2 X 1.5 MM', 'SUP005', 'SUPREME', 'KABEL',
   500, '2026-01-01', 0, 1, 1,
   'Contoh: kabel multi harga 1/2/3, beda per satuan & qty')
ON DUPLICATE KEY UPDATE
  nama_brg = VALUES(nama_brg),
  ukuran = VALUES(ukuran),
  sup = VALUES(sup),
  merk = VALUES(merk),
  kelompok = VALUES(kelompok),
  stok = VALUES(stok),
  tgl_awal = VALUES(tgl_awal),
  stok_awal = VALUES(stok_awal),
  dijual = VALUES(dijual),
  harga_default = VALUES(harga_default),
  catatan = VALUES(catatan);

-- 2) Harga per satuan (multi satuan + 3 level harga) --------------------------
DELETE FROM rapi_brg_harga_qty WHERE kode_brg = 'KL0001';
DELETE FROM rapi_brg_detail WHERE kode_brg = 'KL0001';

INSERT INTO rapi_brg_detail
  (kode_brg, satuan, isi_satuan, satuan_dasar, hpp, p_l, sp, b1, b2, b3, ec,
   harga1, harga2, harga3, pakai_harga_qty)
VALUES
  -- METER: satuan dasar (acuan stok), pakai harga qty
  ('KL0001', 'METER', 1, 1, 5500, 7500, 7250, 6500, 6900, 6750, 7000,
   7000, 6750, 6500, 1),
  -- ROLL: 1 ROLL = 100 METER, pakai harga qty
  ('KL0001', 'ROLL', 100, 0, 520000, 680000, 665000, 610000, 645000, 630000, 650000,
   650000, 630000, 610000, 1);

-- 3) Harga berdasarkan qty (qty break) per satuan, 3 level harga --------------
INSERT INTO rapi_brg_harga_qty
  (kode_brg, satuan, min_qty, harga1, harga2, harga3, keterangan)
VALUES
  ('KL0001', 'METER', 1, 7000, 6750, 6500, 'Harga normal'),
  ('KL0001', 'METER', 50, 6800, 6500, 6250, 'Mulai 50 meter'),
  ('KL0001', 'METER', 100, 6600, 6300, 6000, 'Mulai 100 meter'),
  ('KL0001', 'ROLL', 1, 650000, 630000, 610000, 'Harga normal'),
  ('KL0001', 'ROLL', 2, 635000, 615000, 595000, 'Mulai 2 roll'),
  ('KL0001', 'ROLL', 5, 620000, 600000, 580000, 'Mulai 5 roll');
