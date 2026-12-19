using System;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.IO;

internal static class BrandFont {
    // Keep the private GDI+ collection and its backing bytes alive until process exit.
    static readonly PrivateFontCollection fonts = new PrivateFontCollection();
    static IntPtr data;
    [DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr bytes, uint size, IntPtr reserved, ref uint count);

    internal static Font Load(Stream stream, float size) {
        if (stream != null) {
            using (var buffer = new MemoryStream()) {
                stream.CopyTo(buffer);
                var bytes = buffer.ToArray();
                data = Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes, 0, data, bytes.Length);
                uint count = 0;
                if (AddFontMemResourceEx(data, (uint)bytes.Length, IntPtr.Zero, ref count) != IntPtr.Zero) {
                    fonts.AddMemoryFont(data,bytes.Length);
                    if(fonts.Families.Length > 0) return new Font(fonts.Families[0],size);
                }
            }
        }
        return new Font("Segoe UI",size);
    }
}
