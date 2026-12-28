namespace JayaSakti.Contracts;

/// <summary>Detail item pembelian (tabel tb_detail_beli).</summary>
public class PembelianDetailDto
{
    public int Urut { get; set; }
    public string NoTran { get; set; } = string.Empty;
    public string KodeBrg { get; set; } = string.Empty;
    public string NamaBrg { get; set; } = string.Empty;
    public double? Qty { get; set; }
    public string Satuan { get; set; } = string.Empty;
    public double? IsiSatuan { get; set; }
    public decimal? HargaJual { get; set; }
    public decimal? Potongan { get; set; }
    public decimal? JumlahHargaJual { get; set; }
    public decimal? HargaBeli { get; set; }
    public decimal? JumlahHargaBeli { get; set; }
}

/// <summary>Header pembelian (tabel tb_beli) beserta detail item.</summary>
public class PembelianDto
{
    public string NoTran { get; set; } = string.Empty;
    public string KdSupplier { get; set; } = string.Empty;
    public string NamaSupplier { get; set; } = string.Empty;
    public DateTime? Tgl { get; set; }
    public string NoBukti { get; set; } = string.Empty;
    public decimal? Jumlah { get; set; }
    public decimal? PotonganHargaBeli { get; set; }
    public decimal? PotonganTambahan { get; set; }
    public decimal? NilaiNetto { get; set; }
    public decimal? Retur { get; set; }
    public decimal? SudahBayar { get; set; }
    public decimal? SisaHutang { get; set; }
    public int? Top { get; set; }
    public DateOnly? TglJatuhTempo { get; set; }
    public decimal? Selisih { get; set; }
    public decimal? TotalBiaya { get; set; }
    public decimal? PpnMasukan { get; set; }
    public decimal? TotalBeli { get; set; }
    public List<PembelianDetailDto> Details { get; set; } = new();
}

/// <summary>Request detail item pembelian baru.</summary>
public class CreatePembelianDetailRequest
{
    public string KodeBrg { get; set; } = string.Empty;
    public double Qty { get; set; }
    public string Satuan { get; set; } = string.Empty;
    public double? IsiSatuan { get; set; }
    public decimal? HargaJual { get; set; }
    public decimal? Potongan { get; set; }
    public decimal? HargaBeli { get; set; }
}

/// <summary>Request membuat transaksi pembelian baru (header + detail).</summary>
public class CreatePembelianRequest
{
    /// <summary>Kosong = nomor transaksi dibuat otomatis oleh server.</summary>
    public string NoTran { get; set; } = string.Empty;
    public string KdSupplier { get; set; } = string.Empty;
    public DateTime? Tgl { get; set; }
    public string NoBukti { get; set; } = string.Empty;
    public decimal? PotonganHargaBeli { get; set; }
    public decimal? PotonganTambahan { get; set; }
    public decimal? Retur { get; set; }
    public decimal? SudahBayar { get; set; }
    public int? Top { get; set; }
    public DateOnly? TglJatuhTempo { get; set; }
    public decimal? TotalBiaya { get; set; }
    public decimal? PpnMasukan { get; set; }
    public List<CreatePembelianDetailRequest> Details { get; set; } = new();
}
