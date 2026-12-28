using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan pembelian (tb_beli, tb_detail_beli).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class PembelianValidator
{
    public static string? Validate(CreatePembelianRequest? request)
    {
        if (request == null)
            return "Data pembelian tidak valid.";

        var noTran = request.NoTran?.Trim() ?? string.Empty;
        // Kolom tb_detail_beli.no_tran varchar(40), jadi batasnya 40.
        if (noTran.Length > 40)
            return "No transaksi maksimal 40 karakter.";

        var supplier = request.KdSupplier?.Trim() ?? string.Empty;
        if (supplier.Length > 50)
            return "Kode supplier maksimal 50 karakter.";

        var noBukti = request.NoBukti?.Trim() ?? string.Empty;
        if (noBukti.Length > 50)
            return "No bukti maksimal 50 karakter.";

        if (request.Top is < 0)
            return "TOP tidak boleh negatif.";

        if (request.PotonganHargaBeli is < 0 || request.PotonganTambahan is < 0)
            return "Potongan tidak boleh negatif.";
        if (request.Retur is < 0 || request.SudahBayar is < 0)
            return "Retur dan sudah bayar tidak boleh negatif.";
        if (request.TotalBiaya is < 0 || request.PpnMasukan is < 0)
            return "Total biaya dan PPN tidak boleh negatif.";

        if (request.Details == null || request.Details.Count == 0)
            return "Minimal harus ada 1 detail item pembelian.";

        for (var i = 0; i < request.Details.Count; i++)
        {
            var item = request.Details[i];
            if (item == null)
                return $"Detail baris {i + 1} tidak valid.";

            var kode = item.KodeBrg?.Trim() ?? string.Empty;
            if (kode.Length == 0)
                return $"Kode barang baris {i + 1} tidak boleh kosong.";
            if (kode.Length > 20)
                return $"Kode barang baris {i + 1} maksimal 20 karakter.";

            var satuan = item.Satuan?.Trim() ?? string.Empty;
            if (satuan.Length > 50)
                return $"Satuan baris {i + 1} maksimal 50 karakter.";

            if (item.Qty <= 0)
                return $"Qty baris {i + 1} harus lebih besar dari 0.";
            if (item.HargaBeli is < 0)
                return $"Harga beli baris {i + 1} tidak boleh negatif.";
            if (item.HargaJual is < 0)
                return $"Harga jual baris {i + 1} tidak boleh negatif.";
            if (item.Potongan is < 0)
                return $"Potongan baris {i + 1} tidak boleh negatif.";
        }

        return null;
    }
}
