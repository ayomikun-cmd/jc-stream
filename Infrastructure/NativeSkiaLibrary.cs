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

    /// <summary>
    /// A short canned reason that /health reports while the native library is unavailable, or null once it
    /// loads. Without it a failed unpack looks exactly like a healthy deploy, and every upload silently keeps
    /// its original bytes.
    /// </summary>
    public static string? UnavailableReason { get; private set; }

    public static void Install(string contentRoot)
    {
        try
        {
            if (!OperatingSystem.IsWindows() || _registered) return;
            var zip = Path.Combine(contentRoot, "skia-native.zip");
            if (!File.Exists(zip)) { Unavailable("skia-native.zip is missing"); return; }

            var folder = Path.Combine(contentRoot, "App_Data", "native");
            var library = Path.Combine(folder, "libSkiaSharp.dll");
            if (!File.Exists(library) || new FileInfo(library).Length == 0)
            {
                Directory.CreateDirectory(folder);
                using var archive = ZipFile.OpenRead(zip);
                var entry = archive.GetEntry("libSkiaSharp.dll");
                if (entry is null) { Unavailable("skia-native.zip has no libSkiaSharp.dll entry"); return; }
                entry.ExtractToFile(library, overwrite: true);
            }
            if (!File.Exists(library) || new FileInfo(library).Length == 0) { Unavailable("libSkiaSharp.dll did not unpack"); return; }

            NativeLibrary.SetDllImportResolver(typeof(SkiaSharp.SKBitmap).Assembly, (name, _, _) =>
                name is "libSkiaSharp" or "libSkiaSharp.dll" ? NativeLibrary.Load(library) : IntPtr.Zero);
            _registered = true;
            UnavailableReason = null;
        }
        catch (Exception error)
        {
            // The gallery and posters fall back to their uploaded bytes; the site itself keeps working.
            Unavailable($"unpacking skia-native.zip failed ({error.GetType().Name})");
        }
    }

    /// <summary>
    /// Records and logs one line. Install runs before the host's logger exists, so this goes to stderr, which
    /// the host captures in its start-up log; /health repeats the same reason over HTTP.
    /// </summary>
    private static void Unavailable(string reason)
    {
        UnavailableReason = reason;
        Console.Error.WriteLine($"[NativeSkiaLibrary] Native image library not loaded: {reason}. Uploaded photos will be kept in their original format.");
    }
}
