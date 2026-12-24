-- =============================================================================
-- JayaSakti - Tabel app_setting (identitas toko, key/value)
-- Target  : rapi_db dan jayasakti2 (MariaDB 10.11)
-- Tanggal : 2026-12-23
-- Sifat   : aditif + idempotent. Tabel lama TIDAK disentuh.
--
-- Dipakai oleh Backend/Services/AppSettingService.cs:
--   GET  /api/settings/store
--   PUT  /api/settings/store
--
-- Kunci yang dipakai aplikasi:
--   store.name     -> nama toko (default "Jaya Sakti 2")
--   store.tagline  -> tagline    (default "Panel Administrasi")
-- =============================================================================

CREATE TABLE IF NOT EXISTS app_setting (
  setting_key   VARCHAR(50)  NOT NULL COMMENT 'Kunci setting, mis. store.name',
  setting_value VARCHAR(255) NOT NULL DEFAULT '' COMMENT 'Nilai setting',
  updated_at    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
                             ON UPDATE CURRENT_TIMESTAMP COMMENT 'Waktu terakhir diubah',
  PRIMARY KEY (setting_key)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci
  COMMENT='Setting aplikasi (key/value), mis. identitas toko';

INSERT IGNORE INTO app_setting (setting_key, setting_value) VALUES
  ('store.name',    'Jaya Sakti 2'),
  ('store.tagline', 'Panel Administrasi');
