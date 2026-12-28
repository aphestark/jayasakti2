namespace JayaSakti.Contracts;

/// <summary>
/// Ringkasan dashboard beranda: KPI hari ini, tren 7 hari, metode bayar,
/// produk terlaris, transaksi terbaru, dan peringatan stok.
/// </summary>
public class DashboardSummary
{
    /// <summary>Total penjualan (total_grand) hari ini.</summary>
    public decimal TodaySales { get; set; }

    /// <summary>Total penjualan kemarin (pembanding delta).</summary>
    public decimal YesterdaySales { get; set; }

    /// <summary>Laba kotor hari ini = total_grand - total_hpp.</summary>
    public decimal TodayGrossProfit { get; set; }

    /// <summary>Laba kotor kemarin (pembanding delta).</summary>
    public decimal YesterdayGrossProfit { get; set; }

    /// <summary>Jumlah nota hari ini.</summary>
    public int TodayTransactions { get; set; }

    /// <summary>Jumlah nota kemarin (pembanding delta).</summary>
    public int YesterdayTransactions { get; set; }

    /// <summary>Banyak produk dengan stok &lt;= batas menipis.</summary>
    public int LowStockCount { get; set; }

    /// <summary>Batas stok menipis yang dipakai (stok &lt;= nilai ini).</summary>
    public double LowStockMinimum { get; set; }

    /// <summary>Tren penjualan harian, urut dari tanggal terlama sampai hari ini.</summary>
    public List<DashboardSalesPoint> SalesTrend { get; set; } = new();

    /// <summary>Omzet per jenis bayar (7 hari terakhir).</summary>
    public List<DashboardPaymentItem> PaymentMethods { get; set; } = new();

    /// <summary>Produk terlaris berdasarkan qty terjual (7 hari terakhir).</summary>
    public List<DashboardTopProduct> TopProducts { get; set; } = new();

    /// <summary>Transaksi terbaru (urut waktu terbaru).</summary>
    public List<DashboardRecentTransaction> RecentTransactions { get; set; } = new();

    /// <summary>Produk dengan stok menipis, urut dari stok terkecil.</summary>
    public List<DashboardLowStockItem> LowStockItems { get; set; } = new();
}

/// <summary>Satu titik tren penjualan harian.</summary>
public class DashboardSalesPoint
{
    public DateTime Date { get; set; }

    /// <summary>Label hari singkat Indonesia, mis. "Sen".</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Total penjualan (total_grand) pada tanggal ini.</summary>
    public decimal Total { get; set; }
}

/// <summary>Omzet satu jenis bayar untuk grafik metode pembayaran.</summary>
public class DashboardPaymentItem
{
    public string Nama { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int JumlahNota { get; set; }

    /// <summary>Persentase dari total omzet (0-100).</summary>
    public double Percent { get; set; }
}

/// <summary>Produk terlaris (akumulasi qty terjual).</summary>
public class DashboardTopProduct
{
    public string KodeBrg { get; set; } = string.Empty;
    public string Nama { get; set; } = string.Empty;
    public double Qty { get; set; }
    public decimal Total { get; set; }
}

/// <summary>Satu transaksi terbaru untuk daftar di dashboard.</summary>
public class DashboardRecentTransaction
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime TglJual { get; set; }
    public string UserId { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public bool Paid { get; set; }
}

/// <summary>Produk dengan stok menipis.</summary>
public class DashboardLowStockItem
{
    public string KodeBrg { get; set; } = string.Empty;
    public string Nama { get; set; } = string.Empty;
    public double Stok { get; set; }
    public double Minimum { get; set; }
    public bool Critical { get; set; }
}
