using System.IO.Compression;
using System.Runtime.InteropServices;

namespace CovenantMedia.Infrastructure;

/// <summary>
/// The shared host aborts large raw DLL uploads, so the SkiaSharp Windows native library ships next to the
/// application as skia-native.zip and is unpacked into App_Data on start-up. Without this, image optimisation
/// quietly keeps every original file; a failure here must never stop the site, so nothing is thrown.
/// </summary>
public static class NativeSkiaLibrary
{
    private static bool _registered;

    public static void Install(string contentRoot)
    {
        try
        {
            if (!OperatingSystem.IsWindows() || _registered) return;
            var zip = Path.Combine(contentRoot, "skia-native.zip");
            if (!File.Exists(zip)) return;

            var folder = Path.Combine(contentRoot, "App_Data", "native");
            var library = Path.Combine(folder, "libSkiaSharp.dll");
            if (!File.Exists(library) || new FileInfo(library).Length == 0)
            {
                Directory.CreateDirectory(folder);
                using var archive = ZipFile.OpenRead(zip);
                var entry = archive.GetEntry("libSkiaSharp.dll");
                if (entry is null) return;
                entry.ExtractToFile(library, overwrite: true);
            }
            if (!File.Exists(library) || new FileInfo(library).Length == 0) return;

            NativeLibrary.SetDllImportResolver(typeof(SkiaSharp.SKBitmap).Assembly, (name, _, _) =>
                name is "libSkiaSharp" or "libSkiaSharp.dll" ? NativeLibrary.Load(library) : IntPtr.Zero);
            _registered = true;
        }
        catch
        {
            // The gallery and posters fall back to their uploaded bytes; the site itself keeps working.
        }
    }
}
