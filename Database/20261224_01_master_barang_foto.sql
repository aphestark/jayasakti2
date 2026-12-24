-- Add optional product photo storage to rapi_brg.
-- Safe to run against both rapi_db and jayasakti2 after verifying the target database.
ALTER TABLE rapi_brg
  ADD COLUMN IF NOT EXISTS foto LONGBLOB NULL;
