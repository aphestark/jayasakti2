using System.Text;

namespace MobileApps.Services;

public sealed record BluetoothPrinter(string Name, string Address);

public interface IBluetoothPrinterService
{
    Task<IReadOnlyList<BluetoothPrinter>> GetPairedPrintersAsync();

    Task PrintTextAsync(string address, string text);
}

public sealed class BluetoothPrinterService : IBluetoothPrinterService
{
#if ANDROID
    private static readonly Java.Util.UUID SppUuid =
        Java.Util.UUID.FromString("00001101-0000-1000-8000-00805F9B34FB");

    static BluetoothPrinterService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
#endif

    public async Task<IReadOnlyList<BluetoothPrinter>> GetPairedPrintersAsync()
    {
#if ANDROID
        if (!await EnsureBluetoothPermissionAsync())
            return [];

        var adapter = Android.Bluetooth.BluetoothAdapter.DefaultAdapter;
        if (adapter is null)
            return [];

        return adapter.BondedDevices?
                   .Where(d => !string.IsNullOrWhiteSpace(d.Address))
                   .Select(d => new BluetoothPrinter(
                       string.IsNullOrWhiteSpace(d.Name) ? d.Address : d.Name,
                       d.Address))
                   .ToList()
               ?? [];
#else
        return [];
#endif
    }

    public async Task PrintTextAsync(string address, string text)
    {
#if ANDROID
        if (string.IsNullOrWhiteSpace(address))
            throw new InvalidOperationException("Printer belum dipilih. Atur printer terlebih dahulu.");

        if (string.IsNullOrEmpty(text))
            return;

        if (!await EnsureBluetoothPermissionAsync())
            throw new InvalidOperationException("Izin Bluetooth tidak diberikan.");

        await Task.Run(() => PrintToDevice(address, text));
#else
        throw new PlatformNotSupportedException("Pencetakan Bluetooth hanya tersedia di Android.");
#endif
    }

#if ANDROID
    private static async Task<bool> EnsureBluetoothPermissionAsync()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            var status = await Permissions.CheckStatusAsync<Permissions.Bluetooth>();
            if (status != PermissionStatus.Granted)
                status = await Permissions.RequestAsync<Permissions.Bluetooth>();
            return status == PermissionStatus.Granted;
        }

        return true;
    }

    private static void PrintToDevice(string address, string text)
    {
        var adapter = Android.Bluetooth.BluetoothAdapter.DefaultAdapter;
        if (adapter is null || !adapter.IsEnabled)
            throw new InvalidOperationException("Bluetooth tidak aktif. Nyalakan Bluetooth di perangkat.");

        var device = adapter.BondedDevices?.FirstOrDefault(d => d.Address == address)
            ?? throw new InvalidOperationException("Printer tidak ditemukan. Pasangkan ulang printer di pengaturan Bluetooth.");

        var bytes = BuildEscPosBytes(text);
        Exception? lastError = null;

        foreach (var createSocket in new Func<Android.Bluetooth.BluetoothDevice, Android.Bluetooth.BluetoothSocket>[]
                 {
                     d => d.CreateRfcommSocketToServiceRecord(SppUuid),
                     d => d.CreateInsecureRfcommSocketToServiceRecord(SppUuid)
                 })
        {
            Android.Bluetooth.BluetoothSocket? socket = null;
            try
            {
                adapter.CancelDiscovery();
                socket = createSocket(device);
                socket.Connect();
                socket.OutputStream.Write(bytes, 0, bytes.Length);
                socket.OutputStream.Flush();

                // Beri waktu printer menyelesaikan pemrosesan sebelum soket ditutup
                // agar tidak terjadi crash (broken pipe) setelah pencetakan.
                Thread.Sleep(800);
                return;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
            finally
            {
                try
                {
                    socket?.InputStream?.Close();
                }
                catch { /* abaikan */ }

                try
                {
                    socket?.Close();
                }
                catch { /* abaikan */ }
            }
        }

        throw new InvalidOperationException($"Gagal terhubung ke printer: {lastError?.Message}");
    }

    private static byte[] BuildEscPosBytes(string text)
    {
        using var ms = new MemoryStream();
        // ESC @ — init printer
        ms.WriteByte(0x1B); ms.WriteByte(0x40);

        var encoding = GetEncoding();

        foreach (var rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.TrimEnd();
            if (line.Length == 0)
            {
                ms.WriteByte(0x0A);
                continue;
            }

            var center = false;
            var bold = false;
            if (line.StartsWith("[C]", StringComparison.Ordinal)) { center = true; line = line[3..]; }
            if (line.StartsWith("[B]", StringComparison.Ordinal)) { bold = true; line = line[3..]; }

            // ESC a n — alignment (0 = left, 1 = center)
            ms.WriteByte(0x1B); ms.WriteByte(0x61); ms.WriteByte(center ? (byte)0x01 : (byte)0x00);
            // ESC E n — bold on/off
            if (bold) { ms.WriteByte(0x1B); ms.WriteByte(0x45); ms.WriteByte(0x01); }

            var data = encoding.GetBytes(line);
            ms.Write(data, 0, data.Length);
            ms.WriteByte(0x0A);

            if (bold) { ms.WriteByte(0x1B); ms.WriteByte(0x45); ms.WriteByte(0x00); }
        }

        // beri jarak sebelum gunting kertas
        ms.Write(new byte[] { 0x0A, 0x0A, 0x0A, 0x0A }, 0, 4);
        // GS V 0 — potong kertas
        ms.WriteByte(0x1D); ms.WriteByte(0x56); ms.WriteByte(0x00);

        return ms.ToArray();
    }

    private static Encoding GetEncoding()
    {
        try { return Encoding.GetEncoding(1252); }
        catch { return Encoding.ASCII; }
    }
#endif
}
