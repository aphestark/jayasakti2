# Database - jayasakti2

Skrip perubahan skema untuk database `rapi_db` (lihat connection string di
`Backend/appsettings.json`).

## 20261222_01_master_barang_harga.sql

Menambahkan dukungan **3 level harga (harga1/harga2/harga3)**, **harga multi
satuan**, dan **harga berdasarkan qty (qty break)** pada master barang.
Bersifat aditif + idempotent (aman dijalankan berulang, kolom/tabel lama tidak
dihapus).

### Struktur setelah migrasi

| Tabel | Isi |
| --- | --- |
| `rapi_brg` | Master barang (header). Tambahan: `harga_default` (level harga default 1/2/3). |
| `rapi_brg_detail` | Harga per **satuan** (multi satuan). Tambahan: `id` (PK), `satuan_dasar`, `harga1`, `harga2`, `harga3`, `pakai_harga_qty`. |
| `rapi_brg_harga_qty` | Harga per **qty** (qty break) per satuan: `min_qty` + `harga1..harga3`. |
| `rapi_harga_level` | Label 3 level harga (1 = Harga 1, 2 = Harga 2, 3 = Harga 3). |
| `rapi_brg_detail_bak20261222` | Backup `rapi_brg_detail` sebelum migrasi (boleh dihapus setelah dipastikan aman). |

Kolom harga lama (`hpp`, `p_l`, `sp`, `b1`, `b2`, `b3`, `ec`) tetap ada agar
aplikasi POS lama dan view `r_barang` / `v_cari_items` tidak rusak.

### Aturan penentuan harga

`harga(kode_brg, satuan, level, qty)`:

1. `level` = `rapi_brg.harga_default` (1/2/3) bila pelanggan tidak punya level khusus.
2. Bila `rapi_brg_detail.pakai_harga_qty = 1`: ambil baris `rapi_brg_harga_qty`
   untuk `(kode_brg, satuan)` dengan `min_qty` terbesar yang masih `<= qty`.
3. Bila baris ditemukan dan kolom `harga{level}`-nya tidak NULL, pakai nilai itu.
4. Selain itu pakai `rapi_brg_detail.harga{level}`.

Logika yang sama sudah tersedia di kontrak `BarangDetailDto.HargaUntuk(level, qty)`
(`Contracts/Barang/BarangContracts.cs`) dan diuji di `Tests/Unit/ContractsTests.cs`.

### Contoh data qty break (satuan PCS)

```sql
-- Aktifkan harga per qty untuk barang AB0001 satuan PCS
UPDATE rapi_brg_detail SET pakai_harga_qty = 1
WHERE kode_brg = 'AB0001' AND satuan = 'PCS';

-- 1..9 -> 30.000 | 10..49 -> 28.500 | >= 50 -> 27.000 (level 1)
INSERT INTO rapi_brg_harga_qty (kode_brg, satuan, min_qty, harga1, keterangan) VALUES
  ('AB0001', 'PCS', 1,  30000, 'ecer'),
  ('AB0001', 'PCS', 10, 28500, 'grosir'),
  ('AB0001', 'PCS', 50, 27000, 'partai');
```

### Pemetaan backfill dari kolom harga lama

`harga1 (retail) <- ec`, `harga2 (grosir) <- b3`, `harga3 (partai) <- b1`
(dengan fallback ke kolom lain bila bernilai 0/NULL). Kolom lama tidak diubah.

### Menjalankan

```powershell
# butuh client MySQL/MariaDB
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261222_01_master_barang_harga.sql
```

## 20261222_02_jayasakti2_master_barang.sql

Membuat **struktur + contoh data** master barang di database `jayasakti2`
(sandbox/uji coba). Struktur tabel identik dengan hasil migrasi di `rapi_db`
(`rapi_brg`, `rapi_brg_detail`, `rapi_brg_harga_qty`, `rapi_harga_level`),
ditambah 6 barang contoh:

| Kode | Nama | Demonstrasi |
| --- | --- | --- |
| `SM0001` | SEMEN TIGA RODA | 1 satuan (SAK), 3 level harga |
| `CT0001` | CAT TEMBOK VINILEX | multi satuan PCS & DUS (1 DUS = 4 PCS) |
| `BT0001` | BAUT MUR | harga per qty: 4 tier (1, 10, 50, 100) × 3 level harga |
| `PP0001` | PIPA PVC | multi satuan BATANG/IKAT + qty break di BATANG (3 tier) |
| `KR0001` | KERAMIK PUTIH | `harga_default = 2` (default grosir), multi satuan |
| `LB0001` | LAKBAN BENING | hanya `harga1` terisi (`harga2`/`harga3` NULL) |

Skrip memakai `CREATE TABLE IF NOT EXISTS` + `INSERT IGNORE` (id detail ditulis
eksplisit), jadi aman dijalankan berulang. Untuk reset data contoh, hapus
barisnya lalu jalankan ulang skrip.

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p jayasakti2 < Database\20261222_02_jayasakti2_master_barang.sql
```

Untuk mengarahkan Backend ke `jayasakti2` tanpa mengubah `appsettings.json`,
set environment variable (nilai menimpa `ConnectionStrings:DefaultConnection`):

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=kurniawandavid.my.id;Database=jayasakti2;User Id=rapiteknik;Password=rapiteknik;'
```

## 20261224_01_master_barang_foto.sql

Adds optional `rapi_brg.foto` LONGBLOB storage for product photos displayed in the Master Barang card catalog. Run once per database (`rapi_db` and `jayasakti2`); `ADD COLUMN IF NOT EXISTS` makes the migration safe to rerun.

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261224_01_master_barang_foto.sql
mysql -h kurniawandavid.my.id -u jayasakti2 -p jayasakti2 < Database\20261224_01_master_barang_foto.sql
```

## 20261223_01_app_setting.sql

Membuat tabel `app_setting` (key/value) yang dipakai `AppSettingService` untuk
identitas toko (`GET`/`PUT /api/settings/store`). Sebelumnya tabel ini belum
ada di `rapi_db` maupun `jayasakti2`, sehingga endpoint mengembalikan 500.

| Kolom | Tipe | Keterangan |
| --- | --- | --- |
| `setting_key` | `varchar(50)` PK | Kunci setting (`store.name`, `store.tagline`). |
| `setting_value` | `varchar(255)` default `''` | Nilai setting. |
| `updated_at` | `datetime` default/on update `CURRENT_TIMESTAMP` | Waktu terakhir diubah. |

Seed awal: `store.name` = `Jaya Sakti 2`, `store.tagline` = `Panel Administrasi`
(`INSERT IGNORE`, jadi nilai yang sudah diubah user tidak tertimpa).

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261223_01_app_setting.sql
mysql -h kurniawandavid.my.id -u jayasakti2 -p jayasakti2 < Database\20261223_01_app_setting.sql
```

## API & halaman WebApp Master Barang

Backend (`Backend/Program.cs`) menyediakan endpoint berikut:

| Method | Path | Keterangan |
| --- | --- | --- |
| `GET` | `/api/master-barang?page=&pageSize=&search=` | Daftar barang (paging + cari kode/nama/kelompok). |
| `GET` | `/api/master-barang/{kode}` | Detail 1 barang beserta seluruh satuan & tier qty. |
| `GET` | `/api/master-barang/harga-level` | Label 3 level harga (`rapi_harga_level`). |
| `POST` | `/api/master-barang` | Tambah barang (wajib Bearer token). |
| `PUT` | `/api/master-barang/{kode}` | Ubah barang + ganti seluruh satuan/tier qty (wajib Bearer token). |
| `DELETE` | `/api/master-barang/{kode}` | Hapus barang beserta satuan & tier qty (wajib Bearer token). |

Token didapat dari `POST /api/operator/auth/login` (`{ userId, password }`).

Halaman WebApp: `/master-barang` (menu sidebar **Master Barang**), berisi tabel
barang dengan ringkasan harga per satuan, pencarian, paging, serta modal
tambah/ubah/hapus yang mendukung multi satuan, 3 level harga, dan tier harga
sesuai qty.

## 20261225_01_harga_qty_satu_harga.sql

Menyederhanakan harga qty (qty break) menjadi **satu harga**: `rapi_brg_harga_qty`
hanya memakai kolom `harga1`. Nilai `harga2`/`harga3` lama dipindahkan ke `harga1`
bila `harga1` NULL, lalu kolom `harga2` dan `harga3` dihapus. Aman dijalankan
berulang.

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261225_01_harga_qty_satu_harga.sql
mysql -h kurniawandavid.my.id -u rapiteknik -p jayasakti2 < Database\20261225_01_harga_qty_satu_harga.sql
```

## 20261224_02_rapi_supplier.sql

Membuat tabel master supplier `rapi_supplier` (`id_supplier` PK, `supplier`,
`no_hp`, `alamat`, `kota`, `norek`, `bank`, `atasnama`, `tampil`). Tabel ini
hanya ada di `rapi_db`, sehingga saat Backend terhubung ke `jayasakti2`
endpoint supplier mengembalikan HTTP 500 (`Table 'jayasakti2.rapi_supplier'
doesn't exist`) dan halaman `/supplier` gagal dimuat. DDL skrip ini disalin
persis dari struktur di `rapi_db`. Skrip memakai `CREATE TABLE IF NOT EXISTS`
+ `INSERT IGNORE` (2 contoh supplier untuk sandbox), jadi aman dijalankan
berulang dan tidak menyentuh tabel yang sudah ada.

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261224_02_rapi_supplier.sql
mysql -h kurniawandavid.my.id -u jayasakti2 -p jayasakti2 < Database\20261224_02_rapi_supplier.sql
```

## API & halaman WebApp Supplier

| Method | Path | Keterangan |
| --- | --- | --- |
| `GET` | `/api/supplier?page=&pageSize=&search=` | Daftar supplier (paging + cari kode/nama/kota/no HP). |
| `GET` | `/api/supplier/{id}` | Detail 1 supplier. |
| `POST` | `/api/supplier` | Tambah supplier (wajib Bearer token; kode kosong = otomatis, mis. `S00003`). |
| `PUT` | `/api/supplier/{id}` | Ubah supplier (wajib Bearer token; kode di URL = kode di body). |
| `DELETE` | `/api/supplier/{id}` | Hapus supplier (wajib Bearer token). |

Halaman WebApp: `/supplier` (menu sidebar **Supplier**), berisi tabel supplier
dengan pencarian, paging, serta modal tambah/ubah/hapus. Pada form Tambah,
kode supplier dibuat otomatis oleh server (`S` + nomor urut 5 digit) dan
tidak perlu diketik. Kode supplier dipakai di URL API sehingga tidak boleh
mengandung spasi atau garis miring.

## 20261228_01_customer.sql

Tabel master customer `customer` baru ada di `jayasakti2` (`idcustomer`,
`nama`, `alamat`, `telp`). Skrip ini membuat tabel yang sama (dengan
`idcustomer` sebagai PRIMARY KEY) di database lain, mis. `rapi_db`, agar
pemetaan EF Core di `Backend/Models/rapi_dbContext.Customer.cs` cocok.
Skrip memakai `CREATE TABLE IF NOT EXISTS`, jadi tabel `customer` yang sudah
ada di `jayasakti2` tidak disentuh.

| Kolom | Tipe | Keterangan |
| --- | --- | --- |
| `idcustomer` | `varchar(50)` PK | Kode customer, mis. `CS20260001`. |
| `nama` | `varchar(255)` | Nama customer. |
| `alamat` | `varchar(255)` | Alamat customer. |
| `telp` | `varchar(255)` | Telepon customer. |

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261228_01_customer.sql
mysql -h kurniawandavid.my.id -u jayasakti2 -p jayasakti2 < Database\20261228_01_customer.sql
```

## 20261228_02_tb_kartuhutang.sql

Tabel kartu hutang `tb_kartuhutang` (header pelunasan hutang ke supplier) dan
`tb_kartuhutang_detail` (nota yang dilunasi) sudah ada di `jayasakti2` serta
database lama (`pembelian`, `sumberjadi_*`), tetapi belum ada di `rapi_db`.
Skrip ini membuat kedua tabel dengan struktur yang sama (disalin dari
`jayasakti2`) di database tujuan. Skrip memakai `CREATE TABLE IF NOT EXISTS`,
jadi tabel yang sudah ada tidak disentuh dan skrip aman dijalankan berulang.

| Tabel | Kolom | Keterangan |
| --- | --- | --- |
| `tb_kartuhutang` | `no_bukti` (PK), `tgl_pelunasan`, `tgl_posting`, `keterangan`, `pembayaran_dengan`, `kode_supplier`, `total_nota_pelunasan`, `total_retur`, `total_potongan`, `total_potongan_percent`, `pembulatan`, `total_pelunasan` | Header bukti pelunasan hutang. |
| `tb_kartuhutang_detail` | `urut` + `no_bukti` (PK), `no_nota`, `total_nota`, `sudah_bayar`, `sisa_bayar` | Rincian nota yang dilunasi per bukti pelunasan. |

```powershell
mysql -h kurniawandavid.my.id -u rapiteknik -p rapi_db < Database\20261228_02_tb_kartuhutang.sql
mysql -h kurniawandavid.my.id -u jayasakti2 -p jayasakti2 < Database\20261228_02_tb_kartuhutang.sql
```

## API Customer

| Method | Path | Keterangan |
| --- | --- | --- |
| `GET` | `/api/customer?page=&pageSize=&search=` | Daftar customer (paging + cari kode/nama/alamat/telp). |
| `GET` | `/api/customer/{id}` | Detail 1 customer. |
| `POST` | `/api/customer` | Tambah customer (wajib Bearer token; kode kosong = otomatis, mis. `CS20260002`). |
| `PUT` | `/api/customer/{id}` | Ubah customer (wajib Bearer token; kode di URL = kode di body). |
| `DELETE` | `/api/customer/{id}` | Hapus customer (wajib Bearer token). |

