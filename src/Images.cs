using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MediaConverter
{
    // Image conversion. Decoding uses Windows Imaging Component (WIC) so HEIC and camera RAW work
    // when the matching Microsoft Store extensions are installed. WebP, AVIF and other formats WIC
    // cannot read are decoded with ffmpeg first. WebP output is written by ffmpeg.
    static class ImageEngine
    {
        public static readonly string[] RawExt = {
            ".cr2", ".cr3", ".crw", ".nef", ".nrw", ".arw", ".srf", ".sr2", ".dng", ".raf", ".orf",
            ".rw2", ".pef", ".raw", ".3fr", ".erf", ".mef", ".mrw", ".dcr", ".kdc", ".x3f" };
        public static readonly string[] StdExt = {
            ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".tif", ".tiff", ".gif", ".webp", ".heic", ".heif", ".avif", ".jxl", ".ico" };
        static readonly string[] WicFirst = {
            ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".tif", ".tiff", ".gif", ".ico", ".heic", ".heif" };

        public static readonly string[] Formats = { "jpg", "png", "webp", "tiff", "bmp" };

        public static string[] AllExt { get { return StdExt.Concat(RawExt).ToArray(); } }

        public static bool IsImageExt(string ext)
        {
            ext = (ext ?? "").ToLowerInvariant();
            return Array.IndexOf(StdExt, ext) >= 0 || Array.IndexOf(RawExt, ext) >= 0;
        }

        // ---- orientation (EXIF) -------------------------------------------------
        static int ReadOrientation(BitmapFrame f)
        {
            try
            {
                var md = f.Metadata as BitmapMetadata;
                if (md == null) return 1;
                foreach (var q in new[] { "System.Photo.Orientation", "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
                {
                    try
                    {
                        object o = md.GetQuery(q);
                        if (o is ushort) { int v = (ushort)o; if (v >= 1 && v <= 8) return v; }
                    }
                    catch { }
                }
            }
            catch { }
            return 1;
        }

        static BitmapSource Orient(BitmapSource src, int o)
        {
            if (o <= 1 || o > 8) return src;
            var g = new TransformGroup();
            switch (o)
            {
                case 2: g.Children.Add(new ScaleTransform(-1, 1)); break;
                case 3: g.Children.Add(new RotateTransform(180)); break;
                case 4: g.Children.Add(new ScaleTransform(1, -1)); break;
                case 5: g.Children.Add(new ScaleTransform(-1, 1)); g.Children.Add(new RotateTransform(270)); break;
                case 6: g.Children.Add(new RotateTransform(90)); break;
                case 7: g.Children.Add(new ScaleTransform(-1, 1)); g.Children.Add(new RotateTransform(90)); break;
                case 8: g.Children.Add(new RotateTransform(270)); break;
            }
            var t = new TransformedBitmap(src, g);
            t.Freeze();
            return t;
        }

        // ---- decoding -----------------------------------------------------------
        static BitmapSource TryWic(string path, bool applyOrientation, out string err)
        {
            err = null;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    if (dec.Frames.Count == 0) { err = "No image data"; return null; }
                    var frame = dec.Frames[0];
                    BitmapSource bs = frame;
                    if (applyOrientation) bs = Orient(bs, ReadOrientation(frame));
                    if (!bs.IsFrozen) bs.Freeze();
                    return bs;
                }
            }
            catch (Exception ex) { err = ex.Message; return null; }
        }

        static string FfmpegToPng(string ffmpeg, string input, string tmpDir, out string err)
        {
            err = null;
            Directory.CreateDirectory(tmpDir);
            string png = Path.Combine(tmpDir, "decoded.png");
            string o = RunFfmpeg(ffmpeg, "-y -hide_banner -nostdin -loglevel error -i \"" + input + "\" -frames:v 1 \"" + png + "\"", out err);
            if (File.Exists(png) && new FileInfo(png).Length > 0) return png;
            return null;
        }

        static string RunFfmpeg(string ffmpeg, string args, out string err)
        {
            var psi = new ProcessStartInfo();
            psi.FileName = ffmpeg;
            psi.Arguments = args;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardError = true;
            using (var p = Process.Start(psi))
            {
                var errTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(180000)) { try { p.Kill(); } catch { } err = "ffmpeg timed out"; return null; }
                string text = errTask.Result.Trim();
                if (p.ExitCode != 0)
                {
                    var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    err = lines.Length > 0 ? lines[lines.Length - 1] : "ffmpeg exit code " + p.ExitCode;
                    return null;
                }
                err = null;
                return text;
            }
        }

        // ---- pixel helpers ------------------------------------------------------
        // Composites onto a white background and returns an opaque Bgr32 image (for JPG and BMP).
        static BitmapSource FlattenOnWhite(BitmapSource src)
        {
            var c = new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0);
            int w = c.PixelWidth, h = c.PixelHeight, stride = w * 4;
            var px = new byte[stride * h];
            c.CopyPixels(px, stride, 0);
            for (int i = 0; i < px.Length; i += 4)
            {
                int a = px[i + 3];
                if (a < 255)
                {
                    px[i] = (byte)Math.Min(255, px[i] + (255 - a));
                    px[i + 1] = (byte)Math.Min(255, px[i + 1] + (255 - a));
                    px[i + 2] = (byte)Math.Min(255, px[i + 2] + (255 - a));
                    px[i + 3] = 255;
                }
            }
            var r = BitmapSource.Create(w, h, src.DpiX > 0 ? src.DpiX : 96, src.DpiY > 0 ? src.DpiY : 96, PixelFormats.Bgr32, null, px, stride);
            r.Freeze();
            return r;
        }

        static BitmapSource ForLossless(BitmapSource src)
        {
            var f = src.Format;
            if (f == PixelFormats.Gray8 || f == PixelFormats.Gray16 || f == PixelFormats.Bgr24 || f == PixelFormats.Bgr32 ||
                f == PixelFormats.Bgra32 || f == PixelFormats.Rgb48 || f == PixelFormats.Rgba64)
                return src;
            var target = f.BitsPerPixel > 32 ? PixelFormats.Rgba64 : PixelFormats.Bgra32;
            var c = new FormatConvertedBitmap(src, target, null, 0);
            c.Freeze();
            return c;
        }

        static string Unique(string path) { return Engine.Unique(path); }

        // ---- main entry ---------------------------------------------------------
        // fmt: jpg | png | webp | tiff | bmp.  maxSide: 0 = keep size.  quality: 1..100 (jpg, webp).
        // Returns null on success, "Canceled", or an error message.
        public static string Convert(string ffmpeg, Job job, string fmt, string outFolder, bool deleteOriginal,
                                     int maxSide, int quality, Func<bool> cancelled)
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "MediaConverter_" + Guid.NewGuid().ToString("N"));
            string output = null;
            try
            {
                string ext = Path.GetExtension(job.Path).ToLowerInvariant();
                bool isRaw = Array.IndexOf(RawExt, ext) >= 0;
                bool isHeif = ext == ".heic" || ext == ".heif";
                string wicErr = null, ffErr = null;

                BitmapSource src = null;
                if (Array.IndexOf(WicFirst, ext) >= 0 || isRaw)
                    src = TryWic(job.Path, !isHeif && ext != ".png" && ext != ".bmp" && ext != ".gif", out wicErr);
                if (src == null)
                {
                    string png = null;
                    if (ffmpeg != null) png = FfmpegToPng(ffmpeg, job.Path, tmpDir, out ffErr);
                    if (png != null)
                    {
                        string e2;
                        src = TryWic(png, false, out e2);
                        if (src == null) wicErr = e2;
                    }
                }
                if (src == null)
                {
                    if (isHeif) return "Cannot read this HEIC file. Windows needs the HEVC Video Extensions from the Microsoft Store to open it.";
                    if (isRaw) return "Cannot read this RAW file. Install the Raw Image Extension from the Microsoft Store, or the camera model may be unsupported.";
                    return Short(wicErr ?? ffErr ?? "Cannot read this image");
                }
                if (cancelled()) return "Canceled";

                int w0 = src.PixelWidth, h0 = src.PixelHeight;
                if (maxSide > 0 && Math.Max(w0, h0) > maxSide)
                {
                    double s = (double)maxSide / Math.Max(w0, h0);
                    var t = new TransformedBitmap(src, new ScaleTransform(s, s));
                    t.Freeze();
                    src = t;
                }
                int w1 = src.PixelWidth, h1 = src.PixelHeight;

                string dir = string.IsNullOrEmpty(outFolder) ? job.Folder : outFolder;
                Directory.CreateDirectory(dir);
                output = Unique(Path.Combine(dir, Path.GetFileNameWithoutExtension(job.Path) + "." + fmt));

                if (fmt == "webp")
                {
                    Directory.CreateDirectory(tmpDir);
                    string tmpPng = Path.Combine(tmpDir, "to_webp.png");
                    SaveWith(new PngBitmapEncoder(), ForLossless(src), tmpPng);
                    if (ffmpeg == null) return "ffmpeg is needed to write WebP files";
                    string e3;
                    RunFfmpeg(ffmpeg, "-y -hide_banner -nostdin -loglevel error -i \"" + tmpPng + "\" -c:v libwebp -quality " + quality +
                                      " -compression_level 6 \"" + output + "\"", out e3);
                    if (e3 != null) return Short(e3);
                }
                else
                {
                    BitmapEncoder enc;
                    BitmapSource frame;
                    switch (fmt)
                    {
                        case "jpg":
                            var j = new JpegBitmapEncoder(); j.QualityLevel = Math.Max(1, Math.Min(100, quality));
                            enc = j; frame = FlattenOnWhite(src); break;
                        case "png": enc = new PngBitmapEncoder(); frame = ForLossless(src); break;
                        case "tiff":
                            var tf = new TiffBitmapEncoder(); tf.Compression = TiffCompressOption.Zip;
                            enc = tf; frame = ForLossless(src); break;
                        case "bmp": enc = new BmpBitmapEncoder(); frame = FlattenOnWhite(src); break;
                        default: return "Unsupported image format " + fmt;
                    }
                    SaveWith(enc, frame, output);
                }

                if (cancelled()) { TryDelete(output); return "Canceled"; }
                if (!File.Exists(output) || new FileInfo(output).Length == 0) { TryDelete(output); return "The output file was not created"; }

                job.Output = output;
                string note = "Saved as " + Path.GetFileName(output) + "  -  " +
                    (w1 != w0 || h1 != h0 ? w0 + "x" + h0 + " to " + w1 + "x" + h1 : w1 + "x" + h1) +
                    "  -  " + UI.Size(new FileInfo(output).Length);
                if (deleteOriginal)
                {
                    try { File.Delete(job.Path); note += "  -  original deleted"; }
                    catch (Exception ex) { note += "  -  could not delete original (" + ex.Message + ")"; }
                }
                job.Message = note;
                return null;
            }
            catch (Exception ex)
            {
                if (output != null) TryDelete(output);
                return Short(ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        static void SaveWith(BitmapEncoder enc, BitmapSource frame, string path)
        {
            enc.Frames.Add(BitmapFrame.Create(frame));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                enc.Save(fs);
        }

        static void TryDelete(string p) { try { if (p != null && File.Exists(p)) File.Delete(p); } catch { } }
        static string Short(string s) { s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); return s.Length > 140 ? s.Substring(0, 140) : s; }
    }
}
