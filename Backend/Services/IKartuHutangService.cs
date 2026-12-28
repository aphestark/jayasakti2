using JayaSakti.Contracts;

namespace Backend.Services;

public enum KartuHutangSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class KartuHutangSaveResult
{
    public KartuHutangSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;
    public KartuHutangDto? Data { get; init; }

    public static KartuHutangSaveResult Ok(KartuHutangDto? data = null) =>
        new() { Status = KartuHutangSaveStatus.Ok, Data = data };
    public static KartuHutangSaveResult NotFound(string error) =>
        new() { Status = KartuHutangSaveStatus.NotFound, Error = error };
    public static KartuHutangSaveResult Conflict(string error) =>
        new() { Status = KartuHutangSaveStatus.Conflict, Error = error };
    public static KartuHutangSaveResult Validation(string error) =>
        new() { Status = KartuHutangSaveStatus.ValidationFailed, Error = error };
    public static KartuHutangSaveResult Failed(string error) =>
        new() { Status = KartuHutangSaveStatus.Failed, Error = error };
}

/// <summary>
/// Pelunasan hutang pembelian ke supplier (tb_kartuhutang + tb_kartuhutang_detail).
/// Saat simpan: tb_beli.sudah_bayar bertambah dan tb_beli.sisa_hutang berkurang.
/// </summary>
public interface IKartuHutangService
{
    /// <summary>Daftar bukti pelunasan (header saja) untuk halaman history.</summary>
    Task<PagedResult<KartuHutangDto>> BrowseAsync(string? search, int page, int pageSize);

    /// <summary>Detail satu bukti pelunasan beserta nota yang dilunasi.</summary>
    Task<KartuHutangDto?> GetByNoBuktiAsync(string noBukti);

    /// <summary>Nota pembelian milik supplier yang belum lunas (sisa_hutang &gt; 0).</summary>
    Task<List<NotaHutangDto>> GetNotaBelumLunasAsync(string kodeSupplier);

    /// <summary>
    /// Simpan pembayaran (pelunasan penuh atau cicilan per nota). Header masuk
    /// tb_kartuhutang, nota yang dibayar masuk tb_kartuhutang_detail, dan
    /// sisa hutang di tb_beli ikut diperbarui.
    /// </summary>
    Task<KartuHutangSaveResult> CreateAsync(CreateKartuHutangRequest request);
}
