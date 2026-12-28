namespace JayaSakti.Contracts;

/// <summary>Nota pembelian yang masih punya sisa hutang (tb_beli dengan sisa_hutang &gt; 0).</summary>
public class NotaHutangDto
{
    public string NoTran { get; set; } = string.Empty;
    public DateTime? Tgl { get; set; }
    public string NoBukti { get; set; } = string.Empty;
    public decimal? TotalBeli { get; set; }
    public decimal? SudahBayar { get; set; }
    public decimal? Retur { get; set; }
    public decimal? SisaHutang { get; set; }
    public DateOnly? TglJatuhTempo { get; set; }
}

/// <summary>Baris nota pada satu bukti pelunasan (tabel tb_kartuhutang_detail).</summary>
public class KartuHutangDetailDto
{
    public int Urut { get; set; }
    public string NoBukti { get; set; } = string.Empty;
    public string NoNota { get; set; } = string.Empty;
    public decimal TotalNota { get; set; }
    public decimal SudahBayar { get; set; }
    public decimal SisaBayar { get; set; }
}

/// <summary>Header bukti pelunasan hutang (tabel tb_kartuhutang) beserta detail nota.</summary>
public class KartuHutangDto
{
    public string NoBukti { get; set; } = string.Empty;
    public DateTime TglPelunasan { get; set; }
    public DateTime TglPosting { get; set; }
    public string Keterangan { get; set; } = string.Empty;
    public string PembayaranDengan { get; set; } = string.Empty;
    public string KodeSupplier { get; set; } = string.Empty;
    public string NamaSupplier { get; set; } = string.Empty;
    public decimal TotalNotaPelunasan { get; set; }
    public decimal TotalRetur { get; set; }
    public decimal TotalPotongan { get; set; }
    public double TotalPotonganPercent { get; set; }
    public decimal Pembulatan { get; set; }
    public decimal TotalPelunasan { get; set; }
    public List<KartuHutangDetailDto> Details { get; set; } = new();
}

/// <summary>Nominal yang dibayarkan untuk satu nota.</summary>
public class CreateKartuHutangDetailRequest
{
    public string NoNota { get; set; } = string.Empty;
    public decimal Bayar { get; set; }
}

/// <summary>Request menyimpan pembayaran tagihan pembelian untuk satu supplier.</summary>
public class CreateKartuHutangRequest
{
    public string KodeSupplier { get; set; } = string.Empty;
    public DateTime? TglPelunasan { get; set; }
    public string Keterangan { get; set; } = string.Empty;
    public string PembayaranDengan { get; set; } = string.Empty;
    public List<CreateKartuHutangDetailRequest> Details { get; set; } = new();
}
