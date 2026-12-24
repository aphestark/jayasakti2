using System.Globalization;
using ClosedXML.Excel;
using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Generator template Excel dan parser import master barang.
/// Template memakai layout tabel datar: satu baris = satu satuan atau satu
/// level harga qty. Baris dengan Kode Barang + Satuan yang sama digabung
/// menjadi satu barang (multi satuan) dengan daftar HargaQty per satuan.
/// </summary>
public static class MasterBarangExcel
{
    public const string TemplateFileName = "Template_Master_Barang.xlsx";
    public const string DataSheetName = "MasterBarang";
    private const int MaxImportRows = 5000;

    private enum Column
    {
        Kode, Nama, Ukuran, Merk, Supplier, Kelompok, TglAwal, StokAwal, Stok,
        Dijual, Catatan, Satuan, IsiSatuan, SatuanDasar, Hpp, Harga,
        Harga2, Harga3, PakaiQty, MinQty, HargaQty, HargaQty2, HargaQty3, KeteranganQty
    }

    private sealed record ColumnDef(Column Column, string Header, double Width, string Hint);

    private static readonly ColumnDef[] Columns =
    [
        new(Column.Kode, "Kode Barang *", 14, "Wajib. Kode unik barang, maks 50 karakter."),
        new(Column.Nama, "Nama Barang", 28, "Wajib di baris pertama tiap barang, maks 255 karakter."),
        new(Column.Ukuran, "Ukuran", 12, "Opsional."),
        new(Column.Merk, "Merk", 14, "Opsional."),
        new(Column.Supplier, "Supplier", 12, "Opsional."),
        new(Column.Kelompok, "Kelompok", 14, "Opsional."),
        new(Column.TglAwal, "Tanggal Awal", 14, "Opsional. Format yyyy-mm-dd."),
        new(Column.StokAwal, "Stok Awal", 10, "Opsional. Angka."),
        new(Column.Stok, "Stok", 10, "Opsional. Angka."),
        new(Column.Dijual, "Dijual (1/0)", 10, "Opsional. 1 = dijual (tampil di kasir), 0 = tidak."),
        new(Column.Catatan, "Catatan", 24, "Opsional. Maks 1000 karakter."),
        new(Column.Satuan, "Satuan *", 10, "Wajib. Nama satuan, mis. PCS / DUS / SAK."),
        new(Column.IsiSatuan, "Isi Satuan *", 10, "Wajib di baris pertama tiap satuan. Harus lebih dari 0."),
        new(Column.SatuanDasar, "Satuan Dasar (1/0)", 12, "1 = satuan dasar (acuan stok), maksimal 1 per barang."),
        new(Column.Hpp, "HPP", 12, "Opsional. Harga pokok."),
        new(Column.Harga, "Harga Jual *", 14, "Wajib di baris pertama tiap satuan. Harga per satuan (level 1)."),
        new(Column.Harga2, "Harga 2", 14, "Opsional. Harga jual level 2 (grosir)."),
        new(Column.Harga3, "Harga 3", 14, "Opsional. Harga jual level 3 (distributor/borongan)."),
        new(Column.PakaiQty, "Pakai Harga Qty (1/0)", 12, "1 = pakai harga sesuai qty (baris Min Qty di bawah)."),
        new(Column.MinQty, "Min Qty", 10, "Isi bila satuan punya harga qty. Harus lebih dari 0."),
        new(Column.HargaQty, "Harga Qty", 14, "Harga level 1 yang berlaku mulai Min Qty."),
        new(Column.HargaQty2, "Harga Qty 2", 14, "Opsional. Harga level 2 untuk Min Qty di atas."),
        new(Column.HargaQty3, "Harga Qty 3", 14, "Opsional. Harga level 3 untuk Min Qty di atas."),
        new(Column.KeteranganQty, "Keterangan Qty", 24, "Opsional. Maks 255 karakter.")
    ];

    private static readonly HashSet<Column> RequiredColumns =
    [
        Column.Kode, Column.Nama, Column.Satuan, Column.IsiSatuan, Column.Harga
    ];

    // ─── Template ──────────────────────────────────────────────────────────

    public static byte[] BuildTemplate(IReadOnlyList<MasterBarangDto>? existing = null)
    {
        using var wb = new XLWorkbook();

        var ws = wb.Worksheets.Add(DataSheetName);
        WriteHeaderRow(ws);

        // Barang yang sudah ada di database ditulis langsung ke sheet data agar
        // template terisi dan mudah ditiru/diubah.
        if (existing is { Count: > 0 })
            WriteExistingRows(ws, existing);

        var info = wb.Worksheets.Add("Petunjuk");
        BuildInstructions(info, existing?.Count ?? 0);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void WriteHeaderRow(IXLWorksheet ws)
    {
        for (var i = 0; i < Columns.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = Columns[i].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E79");
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.WrapText = true;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
            ws.Column(i + 1).Width = Columns[i].Width;
        }

        ws.Row(1).Height = 32;
        ws.SheetView.FreezeRows(1);

        // Tanggal Awal disimpan sebagai teks agar format yyyy-mm-dd konsisten.
        var tglAwalIndex = Array.FindIndex(Columns, c => c.Column == Column.TglAwal) + 1;
        ws.Column(tglAwalIndex).Style.NumberFormat.Format = "@";
    }

    private static int ColIndex(Column col) =>
        Array.FindIndex(Columns, c => c.Column == col) + 1;

    private static void WriteExistingRows(IXLWorksheet ws, IReadOnlyList<MasterBarangDto> items)
    {
        var row = 2;

        foreach (var item in items)
        {
            var headerWritten = false;

            foreach (var d in item.Details)
            {
                if (!headerWritten)
                {
                    WriteItemHeader(ws, row, item);
                    headerWritten = true;
                }

                ws.Cell(row, ColIndex(Column.Kode)).SetValue(item.KodeBrg);
                SetText(ws, row, Column.Satuan, d.Satuan);
                SetNumber(ws, row, Column.IsiSatuan, d.IsiSatuan);
                SetFlag(ws, row, Column.SatuanDasar, d.SatuanDasar);
                SetDecimal(ws, row, Column.Hpp, d.Hpp);
                SetDecimal(ws, row, Column.Harga, d.Harga);
                SetDecimal(ws, row, Column.Harga2, d.Harga2);
                SetDecimal(ws, row, Column.Harga3, d.Harga3);
                SetFlag(ws, row, Column.PakaiQty, d.PakaiHargaQty);
                row++;

                if (d.PakaiHargaQty != 1)
                    continue;

                foreach (var q in d.HargaQty)
                {
                    ws.Cell(row, ColIndex(Column.Kode)).SetValue(item.KodeBrg);
                    SetText(ws, row, Column.Satuan, d.Satuan);
                    SetNumber(ws, row, Column.MinQty, q.MinQty);
                    SetDecimal(ws, row, Column.HargaQty, q.Harga);
                    SetDecimal(ws, row, Column.HargaQty2, q.Harga2);
                    SetDecimal(ws, row, Column.HargaQty3, q.Harga3);
                    SetText(ws, row, Column.KeteranganQty, q.Keterangan);
                    row++;
                }
            }

            // Barang tanpa satuan tetap ditampilkan agar terlihat di referensi.
            if (!headerWritten)
                WriteItemHeader(ws, row++, item);
        }
    }

    private static void WriteItemHeader(IXLWorksheet ws, int row, MasterBarangDto item)
    {
        SetText(ws, row, Column.Kode, item.KodeBrg);
        SetText(ws, row, Column.Nama, item.NamaBrg);
        SetText(ws, row, Column.Ukuran, item.Ukuran);
        SetText(ws, row, Column.Merk, item.Merk);
        SetText(ws, row, Column.Supplier, item.Supplier);
        SetText(ws, row, Column.Kelompok, item.Kelompok);
        if (item.TglAwal != null)
            ws.Cell(row, ColIndex(Column.TglAwal)).SetValue(
                item.TglAwal.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        SetNumber(ws, row, Column.StokAwal, item.StokAwal);
        SetNumber(ws, row, Column.Stok, item.Stok);
        SetFlag(ws, row, Column.Dijual, item.Dijual);
        SetText(ws, row, Column.Catatan, item.Catatan);
    }

    private static void SetText(IXLWorksheet ws, int row, Column col, string? text)
    {
        var value = CleanText(text);
        if (value != null)
            ws.Cell(row, ColIndex(col)).SetValue(value);
    }

    private static void SetNumber(IXLWorksheet ws, int row, Column col, double? value)
    {
        if (value != null)
            ws.Cell(row, ColIndex(col)).SetValue(value.Value);
    }

    private static void SetDecimal(IXLWorksheet ws, int row, Column col, decimal? value)
    {
        if (value != null)
            ws.Cell(row, ColIndex(col)).SetValue(Convert.ToDouble(value.Value));
    }

    private static void SetFlag(IXLWorksheet ws, int row, Column col, sbyte? value)
    {
        if (value != null)
            ws.Cell(row, ColIndex(col)).SetValue(value.Value == 1 ? 1 : 0);
    }

    private static string? CleanText(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value == "-")
            return null;
        return value;
    }

    private static void BuildInstructions(IXLWorksheet ws, int existingCount)
    {
        var lines = new List<string>
        {
            "TEMPLATE IMPORT MASTER BARANG",
            "",
            "1. Isi data di sheet \"" + DataSheetName + "\". Jangan ubah nama kolom di baris 1.",
            "2. Satu baris = satu satuan barang ATAU satu level harga qty untuk satu satuan.",
            "3. Isi kolom header (Kode Barang s.d. Catatan) di baris pertama tiap barang. Baris berikutnya untuk barang yang sama cukup isi Kode Barang + kolom satuan/qty.",
            "4. Barang beda satuan (mis. PCS dan DUS): buat baris tambahan dengan Kode Barang sama, lalu isi Satuan, Isi Satuan, dan Harga Jual yang berbeda per satuan. Tandai 1 satuan dengan Satuan Dasar = 1.",
            "5. Harga sesuai qty: buat baris tambahan dengan Kode Barang + Satuan sama, lalu isi Min Qty, Harga Qty, dan Keterangan Qty. Isi Pakai Harga Qty = 1. Kolom Isi Satuan dan Harga Jual tidak perlu diulang.",
            "6. Harga 2 dan Harga 3 (juga Harga Qty 2 / Harga Qty 3) opsional: isi bila barang punya beberapa level harga. Kosongkan bila tidak dipakai.",
            "7. Kolom wajib: Kode Barang, Nama Barang (baris pertama tiap barang), Satuan, Isi Satuan, Harga Jual.",
            "8. Kolom Dijual, Satuan Dasar, dan Pakai Harga Qty: isi 1 = ya, 0 = tidak. Kosong dianggap 0 (kecuali Dijual dianggap 1).",
            "9. Kode Barang yang sudah ada akan DIPERBARUI: semua satuan dan daftar harga qty diganti sesuai isi template. Kode Barang baru akan DITAMBAH.",
            "10. Foto barang tidak diubah saat import.",
            "11. File harus berformat .xlsx dan maksimal 5 MB."
        };

        if (existingCount > 0)
            lines.Add($"12. Sheet \"{DataSheetName}\" sudah berisi {existingCount} barang yang ada di database saat ini. Ubah atau tambah baris sesuai kebutuhan, lalu upload. Baris yang tidak diubah akan disimpan dengan nilai yang sama.");
        else
            lines.Add($"12. Belum ada barang di database. Isi sheet \"{DataSheetName}\" mulai baris 2.");

        lines.Add("");
        lines.Add("CONTOH PENGISIAN (barang dengan 2 satuan dan harga qty di satuan PCS):");

        for (var i = 0; i < lines.Count; i++)
            ws.Cell(i + 1, 1).Value = lines[i];

        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Column(1).Width = 120;
        for (var i = 1; i <= lines.Count; i++)
            ws.Cell(i, 1).Style.Alignment.WrapText = true;

        // Tabel contoh di bawah petunjuk, memakai judul kolom yang sama.
        var startRow = lines.Count + 2;
        var exampleHeaders = new[]
        {
            "Kode Barang", "Nama Barang", "Ukuran", "Merk", "Supplier", "Kelompok",
            "Tanggal Awal", "Stok Awal", "Stok", "Dijual (1/0)", "Catatan",
            "Satuan", "Isi Satuan", "Satuan Dasar (1/0)", "HPP", "Harga Jual",
            "Harga 2", "Harga 3", "Pakai Harga Qty (1/0)", "Min Qty", "Harga Qty",
            "Harga Qty 2", "Harga Qty 3", "Keterangan Qty"
        };
        for (var i = 0; i < exampleHeaders.Length; i++)
        {
            var cell = ws.Cell(startRow, i + 1);
            cell.Value = exampleHeaders[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#DDEBF7");
        }

        var exampleRows = new string[][]
        {
            ["CONTOH1", "Baut Mur Contoh", "10 MM", "CONTOH", "SUP001", "BAUT",
                "2026-01-01", "0", "100", "1", "Contoh multi satuan + harga qty",
                "PCS", "1", "1", "1200", "1500", "1400", "1300", "1", "1", "1500", "1400", "1300", "Harga normal"],
            ["CONTOH1", "", "", "", "", "", "", "", "", "", "",
                "PCS", "", "", "", "", "", "", "", "10", "1450", "1350", "1250", "Mulai 10 PCS"],
            ["CONTOH1", "", "", "", "", "", "", "", "", "", "",
                "PCS", "", "", "", "", "", "", "", "50", "1400", "1300", "1200", "Mulai 50 PCS"],
            ["CONTOH1", "", "", "", "", "", "", "", "", "", "",
                "DUS", "24", "0", "28800", "36000", "35000", "34000", "0", "", "", "", "", ""]
        };

        for (var r = 0; r < exampleRows.Length; r++)
        {
            for (var c = 0; c < exampleRows[r].Length; c++)
            {
                var value = exampleRows[r][c];
                if (value.Length > 0)
                    ws.Cell(startRow + 1 + r, c + 1).Value = value;
            }
        }
    }

    // ─── Parser ────────────────────────────────────────────────────────────

    public sealed class ImportEntry
    {
        public int FirstRow { get; set; }
        public MasterBarangRequest Request { get; set; } = new();
        public List<string> Errors { get; set; } = new();
    }

    public sealed class ParseOutcome
    {
        public string? TemplateError { get; set; }
        public List<ImportEntry> Entries { get; set; } = new();
    }

    private sealed class EntryBuilder
    {
        public int FirstRow { get; set; }
        public string Kode { get; set; } = string.Empty;
        public MasterBarangRequest Request { get; } = new();
        public List<string> Errors { get; } = new();
        public bool DijualSet { get; set; }
        public Dictionary<string, DetailBuilder> Details { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<DetailBuilder> DetailOrder { get; } = new();
    }

    private sealed class DetailBuilder
    {
        public int FirstRow { get; set; }
        public MasterBarangDetailRequest Detail { get; } = new();
        public bool IsiSet { get; set; }
        public bool HargaSet { get; set; }
        public bool HppSet { get; set; }
        public bool DasarSet { get; set; }
        public bool PakaiSet { get; set; }
        public bool QtyUsed { get; set; }
    }

    private sealed class RowValues
    {
        public string? Nama, Ukuran, Merk, Supplier, Kelompok, Catatan, Satuan, KeteranganQty;
        public double? IsiSatuan, Stok, StokAwal, MinQty;
        public decimal? Harga, Harga2, Harga3, HargaQty, HargaQty2, HargaQty3, Hpp;
        public DateOnly? TglAwal;
        public sbyte? Dijual, SatuanDasar, PakaiQty;
    }

    /// <summary>
    /// Membaca file Excel hasil template. Kesalahan struktur/angka dicatat per
    /// barang di <see cref="ImportEntry.Errors"/>; validasi bisnis dilakukan
    /// oleh MasterBarangValidator saat penyimpanan.
    /// </summary>
    public static ParseOutcome Parse(Stream stream)
    {
        var outcome = new ParseOutcome();

        XLWorkbook wb;
        try
        {
            wb = new XLWorkbook(stream);
        }
        catch
        {
            outcome.TemplateError = "File Excel tidak dapat dibaca. Pastikan file berformat .xlsx dan tidak rusak.";
            return outcome;
        }

        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault(w =>
                         string.Equals(w.Name, DataSheetName, StringComparison.OrdinalIgnoreCase))
                     ?? wb.Worksheets.FirstOrDefault();

            if (ws == null)
            {
                outcome.TemplateError = $"Sheet \"{DataSheetName}\" tidak ditemukan di file Excel.";
                return outcome;
            }

            var lastRow = ws.LastRowUsed(XLCellsUsedOptions.AllContents)?.RowNumber() ?? 0;
            var lastCol = ws.LastColumnUsed(XLCellsUsedOptions.AllContents)?.ColumnNumber() ?? 0;
            if (lastRow < 2 || lastCol < 1)
            {
                outcome.TemplateError = "File Excel belum berisi data barang.";
                return outcome;
            }

            if (lastRow - 1 > MaxImportRows)
            {
                outcome.TemplateError = $"Jumlah baris terlalu banyak (maksimal {MaxImportRows} baris data).";
                return outcome;
            }

            var headerMap = MapHeaders(ws, lastCol);
            var missing = RequiredColumns.Where(c => !headerMap.ContainsKey(c)).ToList();
            if (missing.Count > 0)
            {
                var names = string.Join(", ", missing.Select(c =>
                    Columns.First(cd => cd.Column == c).Header.Replace("*", "").Trim()));
                outcome.TemplateError =
                    $"Kolom wajib tidak ditemukan di baris 1: {names}. Gunakan template terbaru.";
                return outcome;
            }

            var byKode = new Dictionary<string, EntryBuilder>(StringComparer.OrdinalIgnoreCase);
            var order = new List<EntryBuilder>();

            for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                IXLCell Cell(Column col) =>
                    headerMap.TryGetValue(col, out var idx) ? ws.Cell(rowNumber, idx) : ws.Cell(rowNumber, lastCol + 1);

                var kodeText = GetText(Cell(Column.Kode));

                // Lewati baris kosong.
                if (kodeText == null && IsRowBlank(ws, rowNumber, lastCol))
                    continue;

                if (kodeText == null)
                {
                    order.Add(new EntryBuilder
                    {
                        FirstRow = rowNumber,
                        Errors = { $"Baris {rowNumber}: Kode Barang wajib diisi." }
                    });
                    continue;
                }

                if (!byKode.TryGetValue(kodeText, out var entry))
                {
                    entry = new EntryBuilder { FirstRow = rowNumber, Kode = kodeText };
                    entry.Request.KodeBrg = kodeText;
                    byKode[kodeText] = entry;
                    order.Add(entry);
                }

                RowValues values;
                try
                {
                    values = ReadRow(Cell);
                }
                catch (FormatException ex)
                {
                    entry.Errors.Add($"Baris {rowNumber}: {ex.Message}");
                    continue;
                }

                ApplyHeader(entry, values);
                ApplyDetail(entry, rowNumber, values);
            }

            foreach (var builder in order)
            {
                foreach (var db in builder.DetailOrder)
                {
                    if (db.QtyUsed)
                        db.Detail.PakaiHargaQty = 1;

                    if (!db.HargaSet || db.Detail.Harga == null)
                        builder.Errors.Add($"Baris {db.FirstRow}: Harga Jual satuan '{db.Detail.Satuan}' wajib diisi.");

                    builder.Request.Details.Add(db.Detail);
                }

                outcome.Entries.Add(new ImportEntry
                {
                    FirstRow = builder.FirstRow,
                    Request = builder.Request,
                    Errors = builder.Errors
                });
            }
        }

        return outcome;
    }

    private static Dictionary<Column, int> MapHeaders(IXLWorksheet ws, int lastCol)
    {
        var map = new Dictionary<Column, int>();

        for (var col = 1; col <= lastCol; col++)
        {
            var raw = GetText(ws.Cell(1, col));
            if (raw == null)
                continue;

            var normalized = NormalizeHeader(raw);
            foreach (var def in Columns)
            {
                if (NormalizeHeader(def.Header) == normalized && !map.ContainsKey(def.Column))
                {
                    map[def.Column] = col;
                    break;
                }
            }
        }

        return map;
    }

    private static string NormalizeHeader(string text)
    {
        var value = text.Replace("*", " ").Trim().ToLowerInvariant();
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Buang keterangan format dalam kurung, mis. "(1/0)".
        var cleaned = new List<string>();
        foreach (var part in parts)
        {
            if (part.StartsWith('(') || part.EndsWith(')'))
                continue;
            cleaned.Add(part);
        }
        return string.Join(' ', cleaned);
    }

    private static bool IsRowBlank(IXLWorksheet ws, int row, int lastCol)
    {
        for (var col = 1; col <= lastCol; col++)
        {
            if (!ws.Cell(row, col).IsEmpty())
                return false;
        }
        return true;
    }

    private static RowValues ReadRow(Func<Column, IXLCell> cell)
    {
        return new RowValues
        {
            Nama = GetText(cell(Column.Nama)),
            Ukuran = GetText(cell(Column.Ukuran)),
            Merk = GetText(cell(Column.Merk)),
            Supplier = GetText(cell(Column.Supplier)),
            Kelompok = GetText(cell(Column.Kelompok)),
            Catatan = GetText(cell(Column.Catatan)),
            Satuan = GetText(cell(Column.Satuan)),
            KeteranganQty = GetText(cell(Column.KeteranganQty)),
            TglAwal = ParseOptionalDate(cell(Column.TglAwal), "Tanggal Awal"),
            StokAwal = ParseOptionalNumber(cell(Column.StokAwal), "Stok Awal"),
            Stok = ParseOptionalNumber(cell(Column.Stok), "Stok"),
            IsiSatuan = ParseOptionalNumber(cell(Column.IsiSatuan), "Isi Satuan"),
            MinQty = ParseOptionalNumber(cell(Column.MinQty), "Min Qty"),
            Harga = ParseOptionalDecimal(cell(Column.Harga), "Harga Jual"),
            Harga2 = ParseOptionalDecimal(cell(Column.Harga2), "Harga 2"),
            Harga3 = ParseOptionalDecimal(cell(Column.Harga3), "Harga 3"),
            HargaQty = ParseOptionalDecimal(cell(Column.HargaQty), "Harga Qty"),
            HargaQty2 = ParseOptionalDecimal(cell(Column.HargaQty2), "Harga Qty 2"),
            HargaQty3 = ParseOptionalDecimal(cell(Column.HargaQty3), "Harga Qty 3"),
            Hpp = ParseOptionalDecimal(cell(Column.Hpp), "HPP"),
            Dijual = ParseOptionalFlag(cell(Column.Dijual), "Dijual"),
            SatuanDasar = ParseOptionalFlag(cell(Column.SatuanDasar), "Satuan Dasar"),
            PakaiQty = ParseOptionalFlag(cell(Column.PakaiQty), "Pakai Harga Qty")
        };
    }

    private static void ApplyHeader(EntryBuilder entry, RowValues values)
    {
        var req = entry.Request;

        if (string.IsNullOrWhiteSpace(req.NamaBrg) && !string.IsNullOrWhiteSpace(values.Nama))
            req.NamaBrg = values.Nama!;
        if (string.IsNullOrWhiteSpace(req.Ukuran) && !string.IsNullOrWhiteSpace(values.Ukuran))
            req.Ukuran = values.Ukuran!;
        if (string.IsNullOrWhiteSpace(req.Merk) && !string.IsNullOrWhiteSpace(values.Merk))
            req.Merk = values.Merk!;
        if (string.IsNullOrWhiteSpace(req.Supplier) && !string.IsNullOrWhiteSpace(values.Supplier))
            req.Supplier = values.Supplier!;
        if (string.IsNullOrWhiteSpace(req.Kelompok) && !string.IsNullOrWhiteSpace(values.Kelompok))
            req.Kelompok = values.Kelompok!;
        if (string.IsNullOrWhiteSpace(req.Catatan) && !string.IsNullOrWhiteSpace(values.Catatan))
            req.Catatan = values.Catatan!;
        if (req.TglAwal == null && values.TglAwal != null)
            req.TglAwal = values.TglAwal;
        if (req.Stok == null && values.Stok != null)
            req.Stok = values.Stok;
        if (req.StokAwal == null && values.StokAwal != null)
            req.StokAwal = values.StokAwal;
        if (!entry.DijualSet && values.Dijual != null)
        {
            req.Dijual = values.Dijual.Value;
            entry.DijualSet = true;
        }
    }

    private static void ApplyDetail(EntryBuilder entry, int rowNumber, RowValues values)
    {
        var hasSatuanData =
            values.IsiSatuan != null || values.Harga != null ||
            values.Harga2 != null || values.Harga3 != null || values.Hpp != null ||
            values.SatuanDasar != null || values.PakaiQty != null ||
            values.MinQty != null || values.HargaQty != null ||
            values.HargaQty2 != null || values.HargaQty3 != null ||
            !string.IsNullOrWhiteSpace(values.KeteranganQty);

        if (string.IsNullOrWhiteSpace(values.Satuan))
        {
            if (hasSatuanData)
                entry.Errors.Add($"Baris {rowNumber}: Satuan wajib diisi.");
            return;
        }

        var satuan = values.Satuan!.Trim();
        if (!entry.Details.TryGetValue(satuan, out var db))
        {
            db = new DetailBuilder { FirstRow = rowNumber };
            db.Detail.Satuan = satuan;
            entry.Details[satuan] = db;
            entry.DetailOrder.Add(db);
        }

        if (!db.IsiSet && values.IsiSatuan != null)
        {
            db.Detail.IsiSatuan = values.IsiSatuan;
            db.IsiSet = true;
        }
        if (!db.HargaSet && values.Harga != null)
        {
            db.Detail.Harga = values.Harga;
            db.HargaSet = true;
        }
        if (db.Detail.Harga2 == null && values.Harga2 != null)
            db.Detail.Harga2 = values.Harga2;
        if (db.Detail.Harga3 == null && values.Harga3 != null)
            db.Detail.Harga3 = values.Harga3;
        if (!db.HppSet && values.Hpp != null)
        {
            db.Detail.Hpp = values.Hpp;
            db.HppSet = true;
        }
        if (!db.PakaiSet && values.PakaiQty != null)
        {
            db.Detail.PakaiHargaQty = values.PakaiQty.Value;
            db.PakaiSet = true;
        }
        if (!db.DasarSet && values.SatuanDasar != null)
        {
            db.Detail.SatuanDasar = values.SatuanDasar.Value;
            db.DasarSet = true;
        }

        var hasQtyData =
            values.MinQty != null || values.HargaQty != null ||
            values.HargaQty2 != null || values.HargaQty3 != null ||
            !string.IsNullOrWhiteSpace(values.KeteranganQty);

        if (!hasQtyData)
            return;

        if (values.MinQty == null)
        {
            entry.Errors.Add($"Baris {rowNumber}: Min Qty wajib diisi bila Harga Qty diisi.");
            return;
        }
        if (values.HargaQty == null)
        {
            entry.Errors.Add($"Baris {rowNumber}: Harga Qty wajib diisi bila Min Qty diisi.");
            return;
        }

        db.Detail.HargaQty.Add(new BarangHargaQtyDto
        {
            MinQty = values.MinQty.Value,
            Harga = values.HargaQty,
            Harga2 = values.HargaQty2,
            Harga3 = values.HargaQty3,
            Keterangan = values.KeteranganQty ?? string.Empty
        });
        db.QtyUsed = true;
    }

    // ─── Pembacaan sel ─────────────────────────────────────────────────────

    private static string? GetText(IXLCell cell)
    {
        if (cell.IsEmpty())
            return null;

        string? value = cell.DataType switch
        {
            XLDataType.Blank => null,
            XLDataType.Text => cell.GetString().Trim(),
            XLDataType.Number => cell.GetDouble().ToString(CultureInfo.InvariantCulture),
            XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            XLDataType.Boolean => cell.GetBoolean() ? "1" : "0",
            XLDataType.TimeSpan => cell.GetTimeSpan().ToString(),
            _ => null
        };

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static double? ParseOptionalNumber(IXLCell cell, string label)
    {
        if (cell.IsEmpty() || cell.DataType == XLDataType.Blank)
            return null;

        if (cell.DataType == XLDataType.Number)
            return cell.GetDouble();

        if (cell.DataType == XLDataType.Text)
        {
            var text = cell.GetString().Trim();
            if (text.Length == 0)
                return null;

            if (TryParseNumber(text, out var parsed))
                return parsed;

            throw new FormatException($"{label} '{text}' bukan angka yang valid.");
        }

        var generic = GetText(cell);
        if (generic == null)
            return null;
        if (TryParseNumber(generic, out var fromGeneric))
            return fromGeneric;

        throw new FormatException($"{label} '{generic}' bukan angka yang valid.");
    }

    private static decimal? ParseOptionalDecimal(IXLCell cell, string label)
    {
        var number = ParseOptionalNumber(cell, label);
        if (number == null)
            return null;

        try
        {
            return Convert.ToDecimal(number.Value);
        }
        catch (OverflowException)
        {
            throw new FormatException($"{label} terlalu besar.");
        }
    }

    private static DateOnly? ParseOptionalDate(IXLCell cell, string label)
    {
        if (cell.IsEmpty() || cell.DataType == XLDataType.Blank)
            return null;

        if (cell.DataType == XLDataType.DateTime)
            return DateOnly.FromDateTime(cell.GetDateTime());

        var text = GetText(cell);
        if (text == null)
            return null;

        string[] formats = ["yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "dd-MM-yyyy", "d/M/yyyy", "d-M-yyyy"];
        if (DateOnly.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;

        throw new FormatException($"{label} '{text}' tidak valid. Gunakan format yyyy-mm-dd, mis. 2026-01-31.");
    }

    private static sbyte? ParseOptionalFlag(IXLCell cell, string label)
    {
        if (cell.IsEmpty() || cell.DataType == XLDataType.Blank)
            return null;

        if (cell.DataType == XLDataType.Boolean)
            return cell.GetBoolean() ? (sbyte)1 : (sbyte)0;

        if (cell.DataType == XLDataType.Number)
        {
            var number = cell.GetDouble();
            if (number == 0) return 0;
            if (number == 1) return 1;
            throw new FormatException($"{label} harus 1 atau 0.");
        }

        var text = GetText(cell);
        if (text == null)
            return null;

        var normalized = text.Trim().ToLowerInvariant();
        if (normalized is "1" or "ya" or "y" or "true" or "benar")
            return 1;
        if (normalized is "0" or "tidak" or "n" or "false" or "salah")
            return 0;

        throw new FormatException($"{label} '{text}' harus 1 atau 0.");
    }

    private static bool TryParseNumber(string text, out double value)
    {
        value = 0;
        var s = text.Replace("Rp", "", StringComparison.OrdinalIgnoreCase)
            .Replace(" ", "")
            .Replace("\u00A0", "");
        if (s.Length == 0)
            return false;

        var hasDot = s.Contains('.');
        var hasComma = s.Contains(',');

        if (hasDot && hasComma)
            s = s.Replace(".", "").Replace(',', '.');
        else if (hasComma)
            s = s.Replace(',', '.');
        else if (hasDot && LooksLikeThousands(s))
            s = s.Replace(".", "");

        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Deteksi pemisah ribuan gaya Indonesia, mis. "1.500" atau "12.345.678".</summary>
    private static bool LooksLikeThousands(string s)
    {
        var body = s.StartsWith('-') || s.StartsWith('+') ? s[1..] : s;
        var parts = body.Split('.');
        if (parts.Length < 2 || parts[0].Length is 0 or > 3)
            return false;

        for (var i = 1; i < parts.Length; i++)
        {
            if (parts[i].Length != 3)
                return false;
        }
        return true;
    }
}
