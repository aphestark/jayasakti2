-- =============================================================================
-- JayaSakti - Master Barang: 3 level harga, multi satuan, harga berdasarkan qty
-- Target  : rapi_db (MariaDB 10.11) - lihat Backend/appsettings.json
-- Tanggal : 2026-12-22
-- Sifat   : aditif + idempotent. Kolom/tabel lama TIDAK dihapus.
--
-- Struktur:
--   rapi_brg              : master barang (header) + level harga default
--   rapi_brg_detail       : harga per satuan (multi satuan) + harga1/harga2/harga3
--   rapi_brg_harga_qty    : harga per qty (qty break) per satuan, 3 level harga
--   rapi_harga_level      : nama/label 3 level harga
--
-- Aturan penentuan harga (dipakai aplikasi):
--   harga(kode_brg, satuan, level, qty)
--     level = rapi_brg.harga_default (1/2/3) bila pelanggan tidak punya level khusus
--     Bila rapi_brg_detail.pakai_harga_qty = 1:
--         ambil baris rapi_brg_harga_qty dengan min_qty terbesar yang <= qty
--         untuk (kode_brg, satuan) tersebut. Bila kolom harga{level} baris itu
--         NULL / tidak ada baris, pakai harga{level} di rapi_brg_detail.
--     Bila pakai_harga_qty = 0: pakai harga{level} di rapi_brg_detail.
-- =============================================================================

-- 0) Backup tabel detail lama (aman dijalankan ulang, hanya dibuat sekali).
CREATE TABLE IF NOT EXISTS rapi_brg_detail_bak20261222 AS SELECT * FROM rapi_brg_detail;

-- 1) Master barang: level harga default yang dipakai saat transaksi.
ALTER TABLE rapi_brg
  ADD COLUMN IF NOT EXISTS harga_default TINYINT(4) NOT NULL DEFAULT 1
    COMMENT 'Level harga default: 1=harga1, 2=harga2, 3=harga3' AFTER dijual;

-- 2) Lookup nama level harga (label bisa diubah tanpa ubah kode).
CREATE TABLE IF NOT EXISTS rapi_harga_level (
  level TINYINT(4) NOT NULL COMMENT '1..3, samakan dengan rapi_brg.harga_default',
  nama VARCHAR(50) NOT NULL,
  keterangan VARCHAR(255) DEFAULT '-',
  PRIMARY KEY (level)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci
  COMMENT='Label 3 level harga jual barang';

INSERT IGNORE INTO rapi_harga_level (level, nama, keterangan) VALUES
  (1, 'Harga 1', 'Harga umum / retail / ecer'),
  (2, 'Harga 2', 'Harga grosir / pelanggan tetap'),
  (3, 'Harga 3', 'Harga distributor / borongan partai');

-- 3) Harga per satuan (multi satuan).
--    id       : primary key (dipakai EF Core, sebelumnya belum ada di DB)
--    satuan_dasar : penanda satuan acuan (isi_satuan terkecil / bernilai 1)
--    harga1..3 : harga jual 3 level untuk satuan ini
ALTER TABLE rapi_brg_detail
  ADD COLUMN IF NOT EXISTS id INT(11) NOT NULL AUTO_INCREMENT PRIMARY KEY FIRST,
  ADD COLUMN IF NOT EXISTS satuan_dasar TINYINT(4) NOT NULL DEFAULT 0
    COMMENT '1 = satuan dasar (isi_satuan terkecil / acuan stok)' AFTER isi_satuan,
  ADD COLUMN IF NOT EXISTS harga1 DECIMAL(20,2) DEFAULT NULL
    COMMENT 'Harga jual level 1 (umum/retail)' AFTER ec,
  ADD COLUMN IF NOT EXISTS harga2 DECIMAL(20,2) DEFAULT NULL
    COMMENT 'Harga jual level 2 (grosir)' AFTER harga1,
  ADD COLUMN IF NOT EXISTS harga3 DECIMAL(20,2) DEFAULT NULL
    COMMENT 'Harga jual level 3 (distributor/borongan)' AFTER harga2,
  ADD COLUMN IF NOT EXISTS pakai_harga_qty TINYINT(4) NOT NULL DEFAULT 0
    COMMENT '1 = harga satuan ini mengikuti qty break di rapi_brg_harga_qty' AFTER harga3,
  ADD INDEX IF NOT EXISTS idx_brg_detail_kode_satuan (kode_brg, satuan);

-- 4) Harga berdasarkan qty (qty break) per satuan.
--    Satu baris = satu batas qty. Baris dengan min_qty = 1 adalah harga dasar.
--    Contoh (PCS): min_qty 1 -> 1000, min_qty 10 -> 950, min_qty 100 -> 900
CREATE TABLE IF NOT EXISTS rapi_brg_harga_qty (
  id INT(11) NOT NULL AUTO_INCREMENT,
  kode_brg VARCHAR(50) NOT NULL,
  satuan VARCHAR(50) NOT NULL,
  min_qty DOUBLE NOT NULL DEFAULT 1
    COMMENT 'Harga berlaku mulai qty ini (inklusif)',
  harga1 DECIMAL(20,2) DEFAULT NULL COMMENT 'Harga jual level 1',
  harga2 DECIMAL(20,2) DEFAULT NULL COMMENT 'Harga jual level 2',
  harga3 DECIMAL(20,2) DEFAULT NULL COMMENT 'Harga jual level 3',
  keterangan VARCHAR(255) DEFAULT '-',
  PRIMARY KEY (id),
  UNIQUE KEY uq_brg_satuan_minqty (kode_brg, satuan, min_qty),
  CONSTRAINT fk_brg_harga_qty_brg FOREIGN KEY (kode_brg)
    REFERENCES rapi_brg (kode_brg) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=latin1 COLLATE=latin1_swedish_ci
  COMMENT='Harga barang berdasarkan qty (qty break) untuk tiap satuan, 3 level harga';

-- 5) Backfill harga1..3 dari kolom harga legacy (hanya untuk baris yang belum terisi).
--    Pemetaan (harga1 >= harga2 >= harga3):
--      harga1 (retail)       <- ec  (ec = harga ecer, harga tertinggi)
--      harga2 (grosir)       <- b3
--      harga3 (partai)       <- b1  (b1 = borongan terendah)
--    Kolom legacy hpp/p_l/sp/b1/b2/b3/ec tetap dipertahankan apa adanya.
UPDATE rapi_brg_detail SET
  harga1 = COALESCE(NULLIF(ec, 0), NULLIF(p_l, 0), NULLIF(sp, 0), NULLIF(b3, 0),
                    NULLIF(b2, 0), NULLIF(b1, 0), NULLIF(hpp, 0)),
  harga2 = COALESCE(NULLIF(b3, 0), NULLIF(b2, 0), NULLIF(p_l, 0), NULLIF(b1, 0),
                    NULLIF(ec, 0), NULLIF(hpp, 0)),
  harga3 = COALESCE(NULLIF(b1, 0), NULLIF(sp, 0), NULLIF(hpp, 0), NULLIF(b2, 0),
                    NULLIF(p_l, 0))
WHERE harga1 IS NULL AND harga2 IS NULL AND harga3 IS NULL;

-- 6) Tandai satuan dasar per barang (isi_satuan positif terkecil).
UPDATE rapi_brg_detail d
JOIN (
  SELECT kode_brg, MIN(CASE WHEN isi_satuan > 0 THEN isi_satuan END) AS isi_min
  FROM rapi_brg_detail
  GROUP BY kode_brg
) m ON m.kode_brg = d.kode_brg
SET d.satuan_dasar = IF(d.isi_satuan IS NOT NULL AND d.isi_satuan = m.isi_min, 1, 0);

-- Barang yang hanya punya 1 baris satuan: baris itu pasti satuan dasar.
UPDATE rapi_brg_detail d
JOIN (
  SELECT kode_brg FROM rapi_brg_detail GROUP BY kode_brg HAVING COUNT(*) = 1
) s ON s.kode_brg = d.kode_brg
SET d.satuan_dasar = 1;
