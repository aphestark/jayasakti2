using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan master barang (header + multi satuan + qty break).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class MasterBarangValidator
{
    public static string? Validate(MasterBarangRequest? request, bool isUpdate)
    {
        if (request == null)
            return "Data barang tidak valid.";

        var kode = request.KodeBrg?.Trim() ?? string.Empty;
        if (kode.Length == 0)
            return isUpdate
                ? "Kode barang pada body tidak boleh kosong."
                : "Kode barang tidak boleh kosong.";

        if (kode.Length > 50)
            return "Kode barang maksimal 50 karakter.";

        var nama = request.NamaBrg?.Trim() ?? string.Empty;
        if (nama.Length == 0)
            return "Nama barang tidak boleh kosong.";
        if (nama.Length > 255)
            return "Nama barang maksimal 255 karakter.";

        if (TextLength(request.Ukuran) > 255) return "Ukuran maksimal 255 karakter.";
        if (TextLength(request.Supplier) > 255) return "Supplier maksimal 255 karakter.";
        if (TextLength(request.Merk) > 255) return "Merk maksimal 255 karakter.";
        if (TextLength(request.Kelompok) > 255) return "Kelompok maksimal 255 karakter.";
        if (TextLength(request.Catatan) > 1000) return "Catatan maksimal 1000 karakter.";
        if (TextLength(request.Foto) > 7_000_000) return "Ukuran foto maksimal 5 MB.";
        if (!string.IsNullOrWhiteSpace(request.Foto))
        {
            var foto = request.Foto.Trim();
            var comma = foto.IndexOf(',');
            if (foto.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
                foto = foto[(comma + 1)..];
            try { _ = Convert.FromBase64String(foto); }
            catch (FormatException) { return "Format foto Base64 tidak valid."; }
        }

        if (request.Stok is double s && (double.IsNaN(s) || double.IsInfinity(s)))
            return "Stok tidak valid.";

        if (request.StokAwal is double sa && (double.IsNaN(sa) || double.IsInfinity(sa)))
            return "Stok awal tidak valid.";

        if (request.Details == null || request.Details.Count == 0)
            return "Minimal harus ada 1 satuan barang.";

        var seenSatuan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dasarCount = 0;

        foreach (var d in request.Details)
        {
            var satuan = d.Satuan?.Trim() ?? string.Empty;
            if (satuan.Length == 0)
                return "Satuan tidak boleh kosong.";
            if (satuan.Length > 50)
                return "Satuan maksimal 50 karakter.";

            if (!seenSatuan.Add(satuan))
                return $"Satuan '{satuan}' duplikat (beda huruf besar/kecil dianggap sama).";

            if (d.SatuanDasar == 1)
                dasarCount++;

            if (d.IsiSatuan == null || d.IsiSatuan <= 0 ||
                double.IsNaN(d.IsiSatuan.Value) || double.IsInfinity(d.IsiSatuan.Value))
                return $"Isi satuan untuk '{satuan}' harus lebih dari 0.";

            if (d.Hpp is < 0 || d.PL is < 0 || d.Sp is < 0 ||
                d.B1 is < 0 || d.B2 is < 0 || d.B3 is < 0 || d.Ec is < 0)
                return $"Harga (HPP/PL/SP/B1/B2/B3/EC) untuk '{satuan}' tidak boleh negatif.";

            if (d.Harga is < 0 || d.Harga2 is < 0 || d.Harga3 is < 0)
                return $"Harga jual untuk '{satuan}' tidak boleh negatif.";

            if (d.PakaiHargaQty == 1)
            {
                if (d.HargaQty == null || d.HargaQty.Count == 0)
                    return $"Satuan '{satuan}' pakai harga qty tetapi belum ada baris harga qty.";

                var seenMinQty = new HashSet<double>();
                foreach (var q in d.HargaQty)
                {
                    if (q.MinQty <= 0 || double.IsNaN(q.MinQty) || double.IsInfinity(q.MinQty))
                        return $"Min qty pada satuan '{satuan}' harus lebih dari 0.";

                    if (!seenMinQty.Add(q.MinQty))
                        return $"Min qty {FormatQty(q.MinQty)} pada satuan '{satuan}' duplikat.";

                    if (q.Harga is < 0 || q.Harga2 is < 0 || q.Harga3 is < 0)
                        return $"Harga qty untuk '{satuan}' tidak boleh negatif.";

                    if (TextLength(q.Keterangan) > 255)
                        return $"Keterangan harga qty pada '{satuan}' maksimal 255 karakter.";
                }
            }
        }

        if (dasarCount > 1)
            return "Hanya boleh ada 1 satuan dasar.";

        return null;
    }

    private static int TextLength(string? text) => text?.Trim().Length ?? 0;

    private static string FormatQty(double qty) => qty.ToString("0.##");
}
