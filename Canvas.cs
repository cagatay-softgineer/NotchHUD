using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// The picture behind the overlay window. GDI+ draws straight into memory that
/// UpdateLayeredWindow can read, and the same memory is used for every frame, so
/// a redraw allocates no bitmaps and copies nothing. It grows when the notch
/// does; the part beyond the current size is never shown.
/// </summary>
sealed class Canvas : IDisposable
{
    IntPtr _dib, _old;
    int _w, _h;

    public IntPtr Dc { get; private set; }
    public Bitmap? Bitmap { get; private set; }

    /// <summary>Makes room for a frame of this size. The old contents are not kept.</summary>
    public Bitmap Ensure(int w, int h)
    {
        // Reallocate to grow, or to give memory back after a much larger view (the details panel).
        if (Bitmap != null && w <= _w && h <= _h && (long)_w * _h <= 6L * w * h + 65536) return Bitmap;
        Free();
        _w = (w + 127) / 128 * 128;
        _h = (h + 31) / 32 * 32;
        var info = new BITMAPINFOHEADER { biSize = 40, biWidth = _w, biHeight = -_h, biPlanes = 1, biBitCount = 32 };
        Dc = CreateCompatibleDC(IntPtr.Zero);
        _dib = CreateDIBSection(Dc, ref info, 0, out IntPtr bits, IntPtr.Zero, 0);
        if (_dib == IntPtr.Zero || bits == IntPtr.Zero) { Free(); throw new OutOfMemoryException($"no {w}x{h} drawing surface"); }
        _old = SelectObject(Dc, _dib);
        return Bitmap = new Bitmap(_w, _h, _w * 4, PixelFormat.Format32bppPArgb, bits);
    }

    void Free()
    {
        Bitmap?.Dispose();
        Bitmap = null;
        if (_old != IntPtr.Zero) SelectObject(Dc, _old);
        if (_dib != IntPtr.Zero) DeleteObject(_dib);
        if (Dc != IntPtr.Zero) DeleteDC(Dc);
        Dc = _dib = _old = IntPtr.Zero;
        _w = _h = 0;
    }

    public void Dispose() => Free();

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
}
