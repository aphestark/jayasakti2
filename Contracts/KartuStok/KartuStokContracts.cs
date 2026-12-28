namespace JayaSakti.Contracts;

/// <summary>
/// Satu baris kartu stok (tabel kartustok).
/// Kolom: Id, tgl, noreferensi, kode_brg, masuk, keluar, sisa_stok.
/// </summary>
public class KartuStokDto
{
    public long Id { get; set; }

    /// <summary>Tanggal mutasi (kolom tgl).</summary>
    public DateTime Tgl { get; set; }

    /// <summary>Nomor referensi transaksi (kolom noreferensi).</summary>
    public string NoReferensi { get; set; } = string.Empty;

    /// <summary>Kode barang (kolom kode_brg).</summary>
    public string KodeBrg { get; set; } = string.Empty;

    public decimal Masuk { get; set; }

    public decimal Keluar { get; set; }

    public decimal SisaStok { get; set; }
}

/// <summary>Request simpan (create/update) satu baris kartu stok.</summary>
public class KartuStokRequest
{
    /// <summary>Tanggal mutasi. Null saat create = waktu sekarang.</summary>
    public DateTime? Tgl { get; set; }

    public string NoReferensi { get; set; } = string.Empty;

    public string KodeBrg { get; set; } = string.Empty;

    public decimal Masuk { get; set; }

    public decimal Keluar { get; set; }

    public decimal SisaStok { get; set; }
}
