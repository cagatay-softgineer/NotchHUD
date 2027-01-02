using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NotchHUD;

/// <summary>What an NVMe drive says about itself: its health log, asked for through Windows' own storage driver.</summary>
/// <param name="Used">Percent of the life its maker planned; a drive can go past 100.</param>
/// <param name="Least">Percent of spare blocks below which the drive calls itself failing.</param>
sealed record DriveHealth(float Temp, float Spare, float Least, float Used)
{
    public float Left => Math.Max(0, 100 - Used);

    /// <summary>
    /// Whether an answer can be true. Behind Intel's RAID driver (RST, VMD) the sensor library gets 0 degrees, 255% used and a minimum
    /// of 255%: bytes that nobody filled in. A worn drive still has a temperature and a minimum that makes sense.
    /// </summary>
    internal static bool Believable(float? temp, float? spare, float? least) =>
        temp is > 0 and < 150 && spare is null or >= 0 and <= 100 && least is null or >= 0 and <= 100 && (spare is not 0 || least is > 0);

    /// <summary>The answer in the log's 512 bytes, or null when they hold nothing a drive would say.</summary>
    internal static DriveHealth? Parse(ReadOnlySpan<byte> log)
    {
        if (log.Length < 6) return null;
        var d = new DriveHealth(BitConverter.ToUInt16(log[1..3]) - 273, log[3], log[4], log[5]);
        return Believable(d.Temp, d.Spare, d.Least) ? d : null;
    }

    /// <param name="drive">The number Windows gives the disk. Needs no administrator rights and does not wake or change the drive.</param>
    public static DriveHealth? Ask(int drive)
    {
        const int Head = 8, Protocol = 40, Log = 512;
        var b = new byte[Head + Protocol + Log];
        void Put(int at, int value) => BitConverter.TryWriteBytes(b.AsSpan(at), value);
        Put(0, 50);           // StorageDeviceProtocolSpecificProperty
        Put(Head, 3);         // ProtocolTypeNvme
        Put(Head + 4, 2);     // NVMeDataTypeLogPage
        Put(Head + 8, 2);     // the health log
        Put(Head + 16, Protocol);
        Put(Head + 20, Log);
        return Query(drive, b, b) >= b.Length ? Parse(b.AsSpan(Head + Protocol)) : null;
    }

    /// <summary>The name of a drive, for when the sensor library gives only spaces. "" when Windows does not know it either.</summary>
    public static string Name(int drive)
    {
        var answer = new byte[1024];
        int n = Query(drive, new byte[12], answer); // StorageDeviceProperty
        if (n < 20) return "";
        string Text(int at)
        {
            int from = BitConverter.ToInt32(answer, at);
            if (from <= 0 || from >= n) return "";
            int to = Array.IndexOf(answer, (byte)0, from, n - from);
            return Encoding.ASCII.GetString(answer, from, (to < 0 ? n : to) - from).Trim();
        }
        string vendor = Text(12), product = Text(16);
        return vendor.Length == 0 || vendor.Equals("NVMe", StringComparison.OrdinalIgnoreCase) || product.StartsWith(vendor, StringComparison.OrdinalIgnoreCase) ? product : $"{vendor} {product}".Trim();
    }

    /// <summary>Bytes of the answer, 0 when there is none.</summary>
    static int Query(int drive, byte[] ask, byte[] answer)
    {
        try
        {
            using var h = CreateFile($@"\\.\PhysicalDrive{drive}", 0, 3 /* others may read and write */, 0, 3 /* an existing one */, 0, 0);
            return !h.IsInvalid && DeviceIoControl(h, 0x2D1400 /* IOCTL_STORAGE_QUERY_PROPERTY */, ask, ask.Length, answer, answer.Length, out int n, 0) ? n : 0;
        }
        catch { return 0; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint how, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] ask, int askSize, byte[] answer, int answerSize, out int returned, nint overlapped);
}
