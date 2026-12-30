using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace NotchHUD;

/// <summary>
/// Who put a name on a program NotchHUD does not know: a store ("steam" with its number, or "epic") or, for anything
/// else, the publisher whose signature Windows trusts ("signed", with By). A program somebody made himself has none,
/// so its name never leaves the PC.
/// </summary>
public sealed record Origin(string Store, int Steam, string Name, string By);

static class Origins
{
    /// <summary>Where the program at this path came from, or null. Looks at the disk: call from a worker thread.</summary>
    public static Origin? Of(string path) => FromStore(path) ?? Signed(path);

    static Origin? FromStore(string path)
    {
        foreach (var g in GameLibrary.All())
            if (g.Store.Length > 0 && g.Folder.Length > 0 && g.StoreName.Length > 0 && path.StartsWith(g.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                return new Origin(g.Store, g.SteamId, g.StoreName, "");
        return null;
    }

    static readonly Dictionary<string, Origin?> Found = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// For sessions from before 3.13, which do not say: the store game whose folder holds an exe of this name. Only stores,
    /// because where an exe lies outside them is not known any more. Kept for as long as NotchHUD runs.
    /// </summary>
    public static Origin? InLibraries(string exe)
    {
        lock (Found)
        {
            if (Found.TryGetValue(exe, out var known)) return known;
            Origin? o = null;
            var deep = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true };
            try
            {
                foreach (var g in GameLibrary.All().Where(g => g.Store.Length > 0 && g.StoreName.Length > 0 && Directory.Exists(g.Folder)))
                    if (Directory.EnumerateFiles(g.Folder, exe + ".exe", deep).Any()) { o = new Origin(g.Store, g.SteamId, g.StoreName, ""); break; }
            }
            catch { }
            return Found[exe] = o;
        }
    }

    /// <summary>The product and its publisher, when the exe carries a signature Windows trusts. Nothing is asked of the internet.</summary>
    public static Origin? Signed(string path)
    {
        if (!Trusted(path)) return null;
        try
        {
#pragma warning disable SYSLIB0057
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            string by = Community.Name(cert.GetNameInfo(X509NameType.SimpleName, false));
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            string product = Community.Name((info.ProductName ?? "").Trim() is { Length: >= 2 } p ? p : (info.FileDescription ?? "").Trim());
            return by.Length > 0 && product.Length >= 2 ? new Origin("signed", 0, product, by) : null;
        }
        catch { return null; }
    }

    static bool Trusted(string path)
    {
        var file = new WINTRUST_FILE_INFO { cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(), pcwszFilePath = path };
        IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(file, pFile, false);
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(), dwUIChoice = 2 /* none */, fdwRevocationChecks = 0, dwUnionChoice = 1 /* file */, pFile = pFile,
                dwProvFlags = 0x10 /* no revocation check */ | 0x1000 /* cache only: nothing from the internet */,
            };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            return WinVerifyTrust(new IntPtr(-1), ref action, ref data) == 0;
        }
        catch { return false; }
        finally { Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile); Marshal.FreeHGlobal(pFile); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile, pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData, pSIPClientData;
        public uint dwUIChoice, fdwRevocationChecks, dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData, pwszURLReference;
        public uint dwProvFlags, dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WINTRUST_DATA data);
}
