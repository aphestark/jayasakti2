using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan penjualan (nota_retail + nota_detail).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class PenjualanValidator
{
    /// <summary>
    /// Qty stok berkurang = qty x isi satuan (minimal 1 bila isi kosong/0).
    /// Contoh: Dus isi 4, qty jual 2 -> 8 satuan terkecil.
    /// </summary>
    public static decimal QtyKeluar(double qty, double? isiSatuan)
    {
        var factor = isiSatuan.GetValueOrDefault(1);
        if (factor <= 0) factor = 1;
        return (decimal)qty * (decimal)factor;
    }

    public static string? Validate(CreatePenjualanRequest? request)
    {
        if (request == null)
            return "Data penjualan tidak valid.";

        var invoice = request.Invoice?.Trim() ?? string.Empty;
        if (invoice.Length == 0)
            return "Invoice tidak boleh kosong.";
        // Kolom nota_retail.invoice varchar(40).
        if (invoice.Length > 40)
            return "Invoice maksimal 40 karakter.";

        if ((request.UserId?.Trim() ?? string.Empty).Length > 20)
            return "User maksimal 20 karakter.";
        if ((request.IdCustomer?.Trim() ?? string.Empty).Length > 40)
            return "Customer maksimal 40 karakter.";
        if ((request.KodeSales?.Trim() ?? string.Empty).Length > 20)
            return "Kode sales maksimal 20 karakter.";

        if (request.DiskonNota is < 0)
            return "Diskon tidak boleh negatif.";
        if (request.Bayar is < 0)
            return "Bayar tidak boleh negatif.";

        if (request.Details == null || request.Details.Count == 0)
            return "Minimal harus ada 1 detail item.";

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

            if (item.Qty is < 0)
                return $"Qty baris {i + 1} tidak boleh negatif.";
            if (item.Harga is < 0)
                return $"Harga baris {i + 1} tidak boleh negatif.";
            if (item.Hpp is < 0)
                return $"HPP baris {i + 1} tidak boleh negatif.";
        }

        return null;
    }
}
