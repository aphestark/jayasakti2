-- =============================================================================
-- JayaSakti - Harga qty hanya 1 harga (harga1)
-- Target  : rapi_db / jayasakti2 (MariaDB 10.11)
-- Tanggal : 2026-12-25
-- Sifat   : idempotent. Isi harga1 dari harga2/harga3 bila harga1 NULL,
--           lalu hapus kolom harga2 dan harga3 dari rapi_brg_harga_qty.
-- =============================================================================

SET @has_harga2 := (
  SELECT COUNT(*) FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'rapi_brg_harga_qty'
    AND COLUMN_NAME = 'harga2'
);
SET @has_harga3 := (
  SELECT COUNT(*) FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'rapi_brg_harga_qty'
    AND COLUMN_NAME = 'harga3'
);

-- Simpan dulu harga lama ke harga1 agar data qty yang sudah ada tidak hilang.
SET @sql := CONCAT(
  'UPDATE rapi_brg_harga_qty SET harga1 = COALESCE(harga1',
  IF(@has_harga2 > 0, ', harga2', ''),
  IF(@has_harga3 > 0, ', harga3', ''),
  ') WHERE harga1 IS NULL'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

ALTER TABLE rapi_brg_harga_qty
  DROP COLUMN IF EXISTS harga2,
  DROP COLUMN IF EXISTS harga3;
