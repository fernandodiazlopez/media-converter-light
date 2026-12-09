using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaConverter
{
    enum JobState { Waiting, Running, Done, Failed, Canceled }

    class Job
    {
        public string Path;
        public string Output;
        public string Name { get { return System.IO.Path.GetFileName(Path); } }
        public string Folder { get { return System.IO.Path.GetDirectoryName(Path); } }
        public string Ext { get { return System.IO.Path.GetExtension(Path).TrimStart('.').ToUpperInvariant(); } }
        public JobState State = JobState.Waiting;
        public double Progress = -1;   // real progress, -1 = unknown
        public double Shown = 0;       // eased value used for drawing
        public string Message = "";
        public bool IsImage { get { return ImageEngine.IsImageExt("." + Ext); } }
        public bool IsAudio
        {
            get { return Array.IndexOf(new[] { "MP3", "WAV", "AAC", "M4A", "FLAC", "OGG", "WMA", "OPUS" }, Ext) >= 0; }
        }
    }

    static class Engine
    {
        public static readonly string[] VideoFormats = { "mp4", "mkv", "mov", "avi", "webm", "gif" };
        public static readonly string[] AudioFormats = { "mp3", "wav", "aac", "m4a", "flac", "ogg" };
        public static readonly string[] AvExt = { ".mov", ".mp4", ".avi", ".mkv", ".webm", ".wmv", ".flv", ".m4v", ".3gp", ".mpg", ".mpeg", ".ts", ".mts", ".mp3", ".wav", ".aac", ".m4a", ".flac", ".ogg", ".wma", ".opus" };
        // Everything the app accepts (video, audio and images, including camera RAW).
        public static readonly string[] MediaExt = AvExt.Concat(ImageEngine.AllExt).ToArray();

        public static string FindFfmpeg()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string local = Path.Combine(exeDir, "ffmpeg.exe");
                if (File.Exists(local)) return local;
                string path = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (var d in path.Split(';'))
                {
                    if (string.IsNullOrWhiteSpace(d)) continue;
                    try { string c = Path.Combine(d.Trim().Trim('"'), "ffmpeg.exe"); if (File.Exists(c)) return c; } catch { }
                }
                string pk = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", @"Microsoft\WinGet\Packages");
                if (Directory.Exists(pk))
                {
                    var hit = Directory.GetFiles(pk, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                    if (hit != null) return hit;
                }
                if (File.Exists(@"C:\ffmpeg\bin\ffmpeg.exe")) return @"C:\ffmpeg\bin\ffmpeg.exe";
            }
            catch { }
            return null;
        }

        public static string CodecArgs(string fmt)
        {
            switch (fmt)
            {
                case "mp4": return "-c:v libx264 -crf 20 -preset medium -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart";
                case "mov": return "-c:v libx264 -crf 20 -preset medium -pix_fmt yuv420p -c:a aac -b:a 192k";
                case "mkv": return "-c:v libx264 -crf 20 -preset medium -c:a aac -b:a 192k";
                case "avi": return "-c:v mpeg4 -q:v 3 -c:a libmp3lame -b:a 192k";
                case "webm": return "-c:v libvpx-vp9 -crf 32 -b:v 0 -c:a libopus -b:a 128k";
                case "gif": return "-vf \"fps=12,scale=480:-1:flags=lanczos\" -an";
                case "mp3": return "-vn -c:a libmp3lame -b:a 192k";
                case "wav": return "-vn -c:a pcm_s16le";
                case "aac": return "-vn -c:a aac -b:a 192k";
                case "m4a": return "-vn -c:a aac -b:a 192k";
                case "flac": return "-vn -c:a flac";
                case "ogg": return "-vn -c:a libvorbis -q:a 5";
            }
            throw new ArgumentException("Unsupported format " + fmt);
        }

        public static string Unique(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path), b = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
            for (int i = 1; ; i++)
            {
                string p = Path.Combine(dir, b + " (" + i + ")" + ext);
                if (!File.Exists(p)) return p;
            }
        }

        static double ParseTime(Match m)
        {
            return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 +
                   double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        }

        static readonly Regex RxDur = new Regex(@"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)");
        static readonly Regex RxTime = new Regex(@"time=\s*(\d+):(\d+):(\d+(?:\.\d+)?)");

        // Returns null on success, "Canceled" if cancelled, otherwise an error message.
        // height = 0 keeps the original size. The scale never enlarges a smaller video.
        public static string CompressArgs(int height, int crf, int audioKbps)
        {
            string vf = height > 0 ? "-vf \"scale=-2:'min(" + height + ",ih)'\" " : "";
            return vf + "-c:v libx264 -crf " + crf + " -preset medium -pix_fmt yuv420p -c:a aac -b:a " + audioKbps + "k -movflags +faststart";
        }

        // Returns null on success, "Canceled" if cancelled, otherwise an error message.
        // For compression pass argsOverride, suffix " (compressed)" and requireSmaller = true.
        public static string Convert(string ffmpeg, Job job, string fmt, string outFolder, bool deleteOriginal,
                                     Action<Process> onStart, Func<bool> cancelled, Action onProgress,
                                     string argsOverride = null, string suffix = "", bool requireSmaller = false)
        {
            string dir = string.IsNullOrEmpty(outFolder) ? job.Folder : outFolder;
            Directory.CreateDirectory(dir);
            string output = Unique(Path.Combine(dir, Path.GetFileNameWithoutExtension(job.Path) + suffix + "." + fmt));
            long inLen = new FileInfo(job.Path).Length;

            var psi = new ProcessStartInfo();
            psi.FileName = ffmpeg;
            psi.Arguments = "-y -hide_banner -nostdin -i \"" + job.Path + "\" " + (argsOverride ?? CodecArgs(fmt)) + " \"" + output + "\"";
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardError = true;
            psi.StandardErrorEncoding = Encoding.UTF8;

            double duration = 0;
            string lastLine = "";
            var p = Process.Start(psi);
            onStart(p);
            var sb = new StringBuilder();
            int ch;
            while ((ch = p.StandardError.Read()) != -1)
            {
                if (ch == '\r' || ch == '\n')
                {
                    if (sb.Length == 0) continue;
                    string line = sb.ToString(); sb.Length = 0;
                    var m = RxTime.Match(line);
                    if (m.Success)
                    {
                        if (duration > 0) { job.Progress = Math.Min(0.99, ParseTime(m) / duration); onProgress(); }
                    }
                    else
                    {
                        var d = RxDur.Match(line);
                        if (d.Success && duration <= 0) { duration = ParseTime(d); if (duration > 0) { job.Progress = 0; onProgress(); } }
                        lastLine = line.Trim();
                    }
                }
                else sb.Append((char)ch);
            }
            p.WaitForExit();
            int code = p.ExitCode;
            p.Dispose();

            if (cancelled())
            {
                try { if (File.Exists(output)) File.Delete(output); } catch { }
                return "Canceled";
            }
            bool good = code == 0 && File.Exists(output) && new FileInfo(output).Length > 0;
            if (!good)
            {
                try { if (File.Exists(output)) File.Delete(output); } catch { }
                if (lastLine.Length > 140) lastLine = lastLine.Substring(0, 140);
                return lastLine.Length > 0 ? lastLine : "ffmpeg exit code " + code;
            }
            long outLen = new FileInfo(output).Length;
            if (requireSmaller && outLen >= inLen)
            {
                try { File.Delete(output); } catch { }
                return "No savings: this video is already well compressed";
            }
            job.Output = output;
            string note = "Saved as " + Path.GetFileName(output) + "  -  ";
            if (requireSmaller)
                note += UI.Size(inLen) + " to " + UI.Size(outLen) + " (" + (int)Math.Round(100.0 * (inLen - outLen) / inLen) + "% smaller)";
            else
                note += UI.Size(outLen);
            if (deleteOriginal)
            {
                try { File.Delete(job.Path); note += "  -  original deleted"; }
                catch (Exception ex) { note += "  -  could not delete original (" + ex.Message + ")"; }
            }
            job.Message = note;
            return null;
        }
    }
}
