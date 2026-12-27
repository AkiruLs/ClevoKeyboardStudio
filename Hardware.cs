using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ClevoKeyboardStudio
{
    internal static class AppInfo
    {
        public const string CurrentVersion = "2.0.0";
        public const string RepoOwner = "AkiruLs";
        public const string RepoName = "ClevoKeyboardStudio";
        public const string AssetName = "ClevoKeyboardStudio.exe";
        public const string LatestApiUrl = "https://api.github.com/repos/" + RepoOwner + "/" + RepoName + "/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/" + RepoOwner + "/" + RepoName + "/releases/latest";
    }

    internal sealed class UpdateCheckResult
    {
        public bool Success;
        public bool UpdateAvailable;
        public string LatestTag;
        public string LatestVersion;
        public string ReleaseName;
        public string ReleaseNotes;
        public string DownloadUrl;
        public string HtmlUrl;
        public long AssetSize;
        public string ErrorMessage;
    }

    // Pure .NET 4.x zero-dependency GitHub Releases checker & safe atomic .exe self-updater
    internal static class GitHubUpdater
    {
        private static void EnsureTls()
        {
            try
            {
                // Enable TLS 1.2 (3072) and TLS 1.3 (12288) on .NET Framework 4.x
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls12;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            }
        }

        public static Version ParseVersionSafe(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return new Version(0, 0, 0);
            string s = tag.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            string[] parts = s.Split('.');
            int maj = 0, min = 0, pat = 0;
            if (parts.Length > 0) int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out maj);
            if (parts.Length > 1) int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out min);
            if (parts.Length > 2) int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pat);
            return new Version(Math.Max(0, maj), Math.Max(0, min), Math.Max(0, pat));
        }

        public static bool IsAllowedDownloadUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            return url.StartsWith("https://github.com/" + AppInfo.RepoOwner + "/" + AppInfo.RepoName + "/", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://objects.githubusercontent.com/", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://release-assets.githubusercontent.com/", StringComparison.OrdinalIgnoreCase);
        }

        public static UpdateCheckResult ParseReleaseJson(string json, string currentVersionStr)
        {
            var res = new UpdateCheckResult { HtmlUrl = AppInfo.ReleasesPageUrl };
            if (string.IsNullOrWhiteSpace(json))
            {
                res.ErrorMessage = "Empty response";
                return res;
            }

            string tag = ExtractJsonString(json, "tag_name");
            if (string.IsNullOrEmpty(tag))
            {
                res.ErrorMessage = "No release tag found";
                return res;
            }

            res.Success = true;
            res.LatestTag = tag;
            Version remoteVer = ParseVersionSafe(tag);
            Version curVer = ParseVersionSafe(currentVersionStr);
            res.LatestVersion = remoteVer.Major + "." + remoteVer.Minor + "." + remoteVer.Build;
            res.ReleaseName = ExtractJsonString(json, "name") ?? ("Clevo Keyboard Studio " + tag);
            res.ReleaseNotes = ExtractJsonString(json, "body") ?? "";
            string html = ExtractJsonString(json, "html_url");
            if (!string.IsNullOrEmpty(html)) res.HtmlUrl = html;

            // Find matching .exe asset URL and size inside "assets":[...]
            string assetUrl;
            long assetSize;
            ExtractExeAsset(json, out assetUrl, out assetSize);
            res.DownloadUrl = assetUrl;
            res.AssetSize = assetSize;
            res.UpdateAvailable = (remoteVer > curVer);
            return res;
        }

        public static UpdateCheckResult CheckLatest()
        {
            EnsureTls();
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(AppInfo.LatestApiUrl);
                req.Method = "GET";
                req.UserAgent = AppInfo.RepoName + "/" + AppInfo.CurrentVersion;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 9000;
                req.ReadWriteTimeout = 9000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string json = reader.ReadToEnd();
                    return ParseReleaseJson(json, AppInfo.CurrentVersion);
                }
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult { Success = false, ErrorMessage = ex.Message, HtmlUrl = AppInfo.ReleasesPageUrl };
            }
        }

        public static bool DownloadToFile(string url, string destPath, long expectedSize, Action<int, long, long> onProgress, Func<bool> isCancelled, out string error)
        {
            error = null;
            if (!IsAllowedDownloadUrl(url))
            {
                error = "Blocked untrusted download URL";
                return false;
            }

            EnsureTls();
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = AppInfo.RepoName + "/" + AppInfo.CurrentVersion;
                req.AllowAutoRedirect = true;
                req.Timeout = 15000;
                req.ReadWriteTimeout = 20000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    if (!IsAllowedDownloadUrl(resp.ResponseUri.AbsoluteUri))
                    {
                        error = "Redirected to untrusted host";
                        return false;
                    }
                    long total = resp.ContentLength > 0 ? resp.ContentLength : expectedSize;
                    long received = 0;
                    byte[] buf = new byte[16384];
                    using (var src = resp.GetResponseStream())
                    using (var dst = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        int read;
                        while ((read = src.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (isCancelled != null && isCancelled())
                            {
                                error = "Cancelled";
                                return false;
                            }
                            dst.Write(buf, 0, read);
                            received += read;
                            int pct = total > 0 ? (int)Math.Min(100, (received * 100L) / total) : -1;
                            if (onProgress != null) onProgress(pct, received, total);
                        }
                    }
                }

                // Sanity check: must be >= 40 KB and start with valid Windows PE header ("MZ")
                var fi = new FileInfo(destPath);
                if (!fi.Exists || fi.Length < 40960)
                {
                    error = "Downloaded file is incomplete";
                    try { File.Delete(destPath); } catch { }
                    return false;
                }
                using (var fs = File.OpenRead(destPath))
                {
                    int b0 = fs.ReadByte(), b1 = fs.ReadByte();
                    if (b0 != 0x4D || b1 != 0x5A)
                    {
                        error = "Downloaded file is not a valid Windows executable";
                        try { File.Delete(destPath); } catch { }
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { if (File.Exists(destPath)) File.Delete(destPath); } catch { }
                return false;
            }
        }

        // Launches a hidden self-deleting helper batch script that waits for current PID to exit, replaces the exe, and restarts it
        public static bool LaunchReplaceAndRestart(string stagedExePath, string targetExePath, out string error)
        {
            error = null;
            try
            {
                int pid = Process.GetCurrentProcess().Id;
                string batPath = Path.Combine(Path.GetTempPath(), "cks_update_" + pid + ".cmd");
                var sb = new StringBuilder();
                sb.AppendLine("@echo off");
                sb.AppendLine("chcp 65001 >nul");
                sb.AppendLine("set \"SRC=" + stagedExePath.Replace("%", "%%") + "\"");
                sb.AppendLine("set \"DST=" + targetExePath.Replace("%", "%%") + "\"");
                sb.AppendLine("set /a tries=0");
                sb.AppendLine(":waitproc");
                sb.AppendLine("tasklist /FI \"PID eq " + pid + "\" 2>nul | find /I \"" + pid + "\" >nul");
                sb.AppendLine("if not errorlevel 1 (");
                sb.AppendLine("  set /a tries+=1");
                sb.AppendLine("  if %tries% LSS 20 (");
                sb.AppendLine("    ping -n 2 127.0.0.1 >nul");
                sb.AppendLine("    goto waitproc");
                sb.AppendLine("  )");
                sb.AppendLine(")");
                sb.AppendLine("set /a r=0");
                sb.AppendLine(":copytry");
                sb.AppendLine("move /Y \"%SRC%\" \"%DST%\" >nul 2>&1");
                sb.AppendLine("if errorlevel 1 (");
                sb.AppendLine("  set /a r+=1");
                sb.AppendLine("  if %r% LSS 6 (");
                sb.AppendLine("    ping -n 2 127.0.0.1 >nul");
                sb.AppendLine("    goto copytry");
                sb.AppendLine("  )");
                sb.AppendLine(")");
                sb.AppendLine("start \"\" \"%DST%\"");
                sb.AppendLine("del \"%~f0\" >nul 2>&1");

                // Write UTF-8 without BOM so cmd.exe parses @echo off cleanly on line 1
                File.WriteAllText(batPath, sb.ToString(), new UTF8Encoding(false));

                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + batPath + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void CleanupLeftoverStagedFiles(string exePath)
        {
            try
            {
                string dir = Path.GetDirectoryName(exePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    string staged = Path.Combine(dir, "ClevoKeyboardStudio.update.exe");
                    if (File.Exists(staged)) File.Delete(staged);
                }
            }
            catch { }
        }

        private static string ExtractJsonString(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return null;
            return UnescapeJson(m.Groups[1].Value);
        }

        private static void ExtractExeAsset(string json, out string url, out long size)
        {
            url = null;
            size = 0;
            int assetsIdx = json.IndexOf("\"assets\"", StringComparison.Ordinal);
            if (assetsIdx < 0) return;
            string tail = json.Substring(assetsIdx);

            // Find every browser_download_url ending in .exe (prefer exact AppInfo.AssetName)
            var matches = Regex.Matches(tail, "\"browser_download_url\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*\\.exe)\"", RegexOptions.IgnoreCase);
            string fallbackUrl = null;
            int chosenPos = -1;
            foreach (Match m in matches)
            {
                string u = UnescapeJson(m.Groups[1].Value);
                if (fallbackUrl == null) { fallbackUrl = u; chosenPos = m.Index; }
                if (u.EndsWith("/" + AppInfo.AssetName, StringComparison.OrdinalIgnoreCase))
                {
                    url = u;
                    chosenPos = m.Index;
                    break;
                }
            }
            if (url == null) url = fallbackUrl;
            if (url != null && chosenPos > 0)
            {
                int lookBack = Math.Max(0, chosenPos - 600);
                string window = tail.Substring(lookBack, chosenPos - lookBack);
                var sm = Regex.Matches(window, "\"size\"\\s*:\\s*(\\d+)");
                if (sm.Count > 0) long.TryParse(sm[sm.Count - 1].Groups[1].Value, out size);
            }
        }

        private static string UnescapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    switch (n)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 < s.Length)
                            {
                                int code;
                                if (int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                {
                                    sb.Append((char)code);
                                    i += 4;
                                }
                            }
                            break;
                        default: sb.Append(n); break;
                    }
                }
                else sb.Append(ch);
            }
            return sb.ToString();
        }
    }

    internal static class DchuNative
    {
        public const string DefaultDllDir = @"C:\Program Files (x86)\ControlCenter";
        public const string DllName = "InsydeDCHU.dll";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetDllDirectory(string lpPathName);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int GetDCHU_Data_Buffer(int command, [Out] byte[] buffer);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int SetDCHU_Data(int command, byte[] buffer, int length);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int ReadAppSettings(int page, int offset, int length, [Out] byte[] buffer);
    }

    internal static class DwmNative
    {
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWA_BORDER_COLOR = 34;
        public const int DWMWA_CAPTION_COLOR = 35;
        public const int DWMWA_TEXT_COLOR = 36;
        public const int DWMWCP_ROUND = 2;

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS { public int Left, Right, Top, Bottom; }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static void ApplyDarkScrollbars(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try { SetWindowTheme(hwnd, "DarkMode_Explorer", null); } catch { }
        }

        private static int ToColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        public static void ApplyStudioFrame(IntPtr hwnd, bool borderlessShadow, Color borderColor, Color captionColor, Color textColor)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
                int bCol = ToColorRef(borderColor);
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref bCol, sizeof(int));
                if (!borderlessShadow)
                {
                    int cCol = ToColorRef(captionColor);
                    DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref cCol, sizeof(int));
                    int tCol = ToColorRef(textColor);
                    DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref tCol, sizeof(int));
                }
                else
                {
                    var m = new MARGINS { Left = 0, Right = 0, Top = 0, Bottom = 1 };
                    DwmExtendFrameIntoClientArea(hwnd, ref m);
                }
            }
            catch { }
        }
    }

    internal static class ScreenNative
    {
        public const int SRCCOPY = 0x00CC0020;
        public const int COLORONCOLOR = 3;
        public const int BI_RGB = 0;
        public const uint DIB_RGB_COLORS = 0;

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.U1)] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.U1)] public static extern bool DeleteObject(IntPtr ho);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
        [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.U1)] public static extern bool StretchBlt(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest, IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, int rop);
    }

    // Zero-allocation persistent DIB section screen sampler (32x18 RGB24)
    internal sealed class FastScreenSampler : IDisposable
    {
        private const int Sw = 32;
        private const int Sh = 18;
        private const int Stride = ((Sw * 3 + 3) / 4) * 4;

        private IntPtr _memDc = IntPtr.Zero;
        private IntPtr _dibBmp = IntPtr.Zero;
        private IntPtr _oldObj = IntPtr.Zero;
        private IntPtr _bitsPtr = IntPtr.Zero;

        private readonly byte[] _pixelBuf = new byte[Stride * Sh];
        private readonly int[] _histCount = new int[4096];
        private readonly int[] _histSumR = new int[4096];
        private readonly int[] _histSumG = new int[4096];
        private readonly int[] _histSumB = new int[4096];
        private bool _ready = false;

        private void EnsureReady()
        {
            if (_ready) return;
            IntPtr scrDc = ScreenNative.GetDC(IntPtr.Zero);
            if (scrDc == IntPtr.Zero) return;
            try
            {
                _memDc = ScreenNative.CreateCompatibleDC(scrDc);
                if (_memDc == IntPtr.Zero) return;
                var bmi = new ScreenNative.BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(ScreenNative.BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = Sw;
                bmi.bmiHeader.biHeight = -Sh;
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 24;
                bmi.bmiHeader.biCompression = ScreenNative.BI_RGB;

                _dibBmp = ScreenNative.CreateDIBSection(_memDc, ref bmi, ScreenNative.DIB_RGB_COLORS, out _bitsPtr, IntPtr.Zero, 0);
                if (_dibBmp == IntPtr.Zero || _bitsPtr == IntPtr.Zero) { Dispose(); return; }
                _oldObj = ScreenNative.SelectObject(_memDc, _dibBmp);
                ScreenNative.SetStretchBltMode(_memDc, ScreenNative.COLORONCOLOR);
                _ready = true;
            }
            finally { ScreenNative.ReleaseDC(IntPtr.Zero, scrDc); }
        }

        public Color Sample(Rectangle src, bool averageMode, Color fallback)
        {
            if (src.Width < 2 || src.Height < 2) return fallback;
            EnsureReady();
            if (!_ready) return fallback;

            IntPtr scrDc = ScreenNative.GetDC(IntPtr.Zero);
            if (scrDc == IntPtr.Zero) return fallback;
            try
            {
                if (!ScreenNative.StretchBlt(_memDc, 0, 0, Sw, Sh, scrDc, src.Left, src.Top, src.Width, src.Height, ScreenNative.SRCCOPY))
                    return fallback;
            }
            finally { ScreenNative.ReleaseDC(IntPtr.Zero, scrDc); }

            Marshal.Copy(_bitsPtr, _pixelBuf, 0, _pixelBuf.Length);

            if (averageMode)
            {
                long sumR = 0, sumG = 0, sumB = 0;
                const int total = Sw * Sh;
                for (int y = 0; y < Sh; y++)
                {
                    int row = y * Stride;
                    for (int x = 0; x < Sw; x++)
                    {
                        int idx = row + x * 3;
                        sumB += _pixelBuf[idx]; sumG += _pixelBuf[idx + 1]; sumR += _pixelBuf[idx + 2];
                    }
                }
                return Color.FromArgb((int)(sumR / total), (int)(sumG / total), (int)(sumB / total));
            }

            Array.Clear(_histCount, 0, 4096); Array.Clear(_histSumR, 0, 4096); Array.Clear(_histSumG, 0, 4096); Array.Clear(_histSumB, 0, 4096);
            int bestIdx = 0, bestCount = 0;
            for (int y = 0; y < Sh; y++)
            {
                int row = y * Stride;
                for (int x = 0; x < Sw; x++)
                {
                    int idx = row + x * 3;
                    int b = _pixelBuf[idx], g = _pixelBuf[idx + 1], r = _pixelBuf[idx + 2];
                    int bin = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
                    int c = ++_histCount[bin];
                    _histSumR[bin] += r; _histSumG[bin] += g; _histSumB[bin] += b;
                    if (c > bestCount) { bestCount = c; bestIdx = bin; }
                }
            }
            if (bestCount <= 0) return fallback;
            return Color.FromArgb(_histSumR[bestIdx] / bestCount, _histSumG[bestIdx] / bestCount, _histSumB[bestIdx] / bestCount);
        }

        public void Dispose()
        {
            _ready = false;
            if (_memDc != IntPtr.Zero && _oldObj != IntPtr.Zero) { ScreenNative.SelectObject(_memDc, _oldObj); _oldObj = IntPtr.Zero; }
            if (_dibBmp != IntPtr.Zero) { ScreenNative.DeleteObject(_dibBmp); _dibBmp = IntPtr.Zero; }
            if (_memDc != IntPtr.Zero) { ScreenNative.DeleteDC(_memDc); _memDc = IntPtr.Zero; }
            _bitsPtr = IntPtr.Zero;
        }
    }

    internal static class InputWatcher
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static readonly bool[] _prevDown = new bool[256];
        private static bool _initialized = false;

        private static int NormalizeModifierVk(int vk)
        {
            if (vk == 0xA0 || vk == 0xA1) return 0x10;
            if (vk == 0xA2 || vk == 0xA3) return 0x11;
            if (vk == 0xA4 || vk == 0xA5) return 0x12;
            return vk;
        }

        public static void PollPressState(
            out bool mousePressed, out bool kbPressed,
            out bool mouseHeld, out bool kbHeld,
            out int pressedKbVk, out int heldKbVk,
            IDictionary<int, Color> preferredVks)
        {
            mousePressed = false; kbPressed = false; mouseHeld = false; kbHeld = false;
            pressedKbVk = 0; heldKbVk = 0;
            bool pressedIsPref = false, heldIsPref = false;

            for (int vk = 1; vk <= 254; vk++)
            {
                if (vk == 3 || vk == 7) continue;
                bool isDown = (GetAsyncKeyState(vk) & 0x8000) != 0;
                bool isEdge = _initialized && isDown && !_prevDown[vk];
                _prevDown[vk] = isDown;

                if (vk <= 6)
                {
                    if (isDown) mouseHeld = true;
                    if (isEdge) mousePressed = true;
                    continue;
                }
                if (vk == 0x10 || vk == 0x11 || vk == 0x12) continue;

                int normVk = NormalizeModifierVk(vk);
                bool isPref = (preferredVks != null && preferredVks.ContainsKey(normVk));

                if (isDown)
                {
                    kbHeld = true;
                    if (heldKbVk == 0 || (isPref && !heldIsPref)) { heldKbVk = normVk; heldIsPref = isPref; }
                }
                if (isEdge)
                {
                    kbPressed = true;
                    if (pressedKbVk == 0 || (isPref && !pressedIsPref)) { pressedKbVk = normVk; pressedIsPref = isPref; }
                }
            }
            _initialized = true;
        }
    }

    internal sealed class AudioSpectrumMonitor : IDisposable
    {
        public const int BandCount = 8;
        public static readonly string[] BandLabels = { "60", "150", "350", "750", "1.5k", "3k", "6k", "12k" };
        private static readonly float[] BandEdgesHz = { 20f, 100f, 230f, 520f, 1100f, 2200f, 4400f, 8800f, 18000f };
        private const int FftSize = 1024;

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePtr);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation { int GetPeakValue(out float peak); }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            int Initialize(int shareMode, int streamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr audioSessionGuid);
            int GetBufferSize(out uint pNumBufferFrames);
            int GetStreamLatency(out long phnsLatency);
            int GetCurrentPadding(out uint pNumPaddingFrames);
            int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
            int GetMixFormat(out IntPtr ppDeviceFormat);
            int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
            int Start(); int Stop(); int Reset();
            int SetEventHandle(IntPtr eventHandle);
            int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
            int ReleaseBuffer(uint numFramesRead);
            int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }

        private readonly object _lock = new object();
        private readonly float[] _ring = new float[FftSize];
        private readonly float[] _hann = new float[FftSize];
        private readonly double[] _fftRe = new double[FftSize];
        private readonly double[] _fftIm = new double[FftSize];
        private readonly float[] _bandsRaw = new float[BandCount];
        private readonly float[] _bandsSmooth = new float[BandCount];
        private int _ringPos = 0;
        private int _sampleRate = 48000;

        private Thread _worker;
        private volatile bool _running = false;
        private volatile bool _loopbackOk = false;
        private volatile float _fallbackPeak = 0f;
        private DateTime _lastAudioDataUtc = DateTime.MinValue;

        public AudioSpectrumMonitor()
        {
            for (int i = 0; i < FftSize; i++)
                _hann[i] = (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (FftSize - 1)));
        }

        public bool IsRunning { get { return _running; } }
        public bool IsLoopbackActive { get { return _loopbackOk; } }

        public void Start()
        {
            if (_running) return;
            _running = true;
            _worker = new Thread(CaptureLoop) { IsBackground = true, Name = "WasapiLoopbackFft" };
            _worker.SetApartmentState(ApartmentState.MTA);
            _worker.Start();
        }

        public void Stop()
        {
            _running = false;
            var w = _worker;
            _worker = null;
            if (w != null && w.IsAlive) { try { w.Join(250); } catch { } }
            lock (_lock)
            {
                Array.Clear(_bandsRaw, 0, BandCount);
                Array.Clear(_bandsSmooth, 0, BandCount);
                Array.Clear(_ring, 0, FftSize);
                _fallbackPeak = 0f;
            }
        }

        public float ReadWeightedLevel(float[] weights, float[] outBands)
        {
            float weighted = 0f;
            lock (_lock)
            {
                bool stale = (DateTime.UtcNow - _lastAudioDataUtc).TotalMilliseconds > 220;
                float weightSum = 0f, weightedMax = 0f, weightedAvg = 0f;
                for (int i = 0; i < BandCount; i++)
                {
                    float target = stale ? 0f : _bandsRaw[i];
                    if (target > _bandsSmooth[i]) _bandsSmooth[i] += (target - _bandsSmooth[i]) * 0.62f;
                    else _bandsSmooth[i] = Math.Max(0f, _bandsSmooth[i] - 0.055f);

                    float b = _bandsSmooth[i];
                    if (outBands != null && i < outBands.Length) outBands[i] = b;

                    float w = (weights != null && i < weights.Length) ? Math.Max(0f, weights[i]) : 1f;
                    if (_loopbackOk)
                    {
                        float contrib = b * w;
                        if (contrib > weightedMax) weightedMax = contrib;
                        weightedAvg += contrib;
                        weightSum += w;
                    }
                }
                if (_loopbackOk)
                {
                    float avg = weightSum > 0.01f ? (weightedAvg / weightSum) : 0f;
                    weighted = Math.Min(1.5f, weightedMax * 0.68f + avg * 0.48f);
                }
                else weighted = _fallbackPeak;
            }
            return weighted;
        }

        private void CaptureLoop()
        {
            while (_running)
            {
                IAudioClient client = null; IAudioCaptureClient capture = null; IAudioMeterInformation meter = null;
                IMMDevice device = null; IMMDeviceEnumerator enumerator = null; IntPtr fmtPtr = IntPtr.Zero;
                try
                {
                    enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                    int hr = enumerator.GetDefaultAudioEndpoint(0, 1, out device);
                    if (hr != 0 || device == null) { Thread.Sleep(500); continue; }

                    try
                    {
                        Guid iidMeter = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
                        object meterObj;
                        if (device.Activate(ref iidMeter, 23, IntPtr.Zero, out meterObj) == 0) meter = (IAudioMeterInformation)meterObj;
                    }
                    catch { }

                    Guid iidClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                    object clientObj;
                    hr = device.Activate(ref iidClient, 23, IntPtr.Zero, out clientObj);
                    if (hr != 0 || clientObj == null) { RunMeterFallback(meter); continue; }
                    client = (IAudioClient)clientObj;

                    hr = client.GetMixFormat(out fmtPtr);
                    if (hr != 0 || fmtPtr == IntPtr.Zero) { RunMeterFallback(meter); continue; }

                    ushort tag = (ushort)Marshal.ReadInt16(fmtPtr, 0);
                    ushort channels = (ushort)Marshal.ReadInt16(fmtPtr, 2);
                    int sampleRate = Marshal.ReadInt32(fmtPtr, 4);
                    ushort blockAlign = (ushort)Marshal.ReadInt16(fmtPtr, 12);
                    ushort bitsPerSample = (ushort)Marshal.ReadInt16(fmtPtr, 14);
                    ushort cbSize = (ushort)Marshal.ReadInt16(fmtPtr, 16);

                    bool isFloat = (tag == 3);
                    if (tag == 0xFFFE && cbSize >= 22) isFloat = ((uint)Marshal.ReadInt32(fmtPtr, 24) == 3);
                    bool isPcm16 = (!isFloat && bitsPerSample == 16);
                    if ((!isFloat || bitsPerSample != 32) && !isPcm16) { RunMeterFallback(meter); continue; }

                    if (sampleRate < 8000 || sampleRate > 192000) sampleRate = 48000;
                    _sampleRate = sampleRate;

                    hr = client.Initialize(0, 0x00020000, 1000000, 0, fmtPtr, IntPtr.Zero);
                    if (hr != 0) { RunMeterFallback(meter); continue; }

                    Guid iidCapture = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                    object capObj;
                    hr = client.GetService(ref iidCapture, out capObj);
                    if (hr != 0 || capObj == null) { RunMeterFallback(meter); continue; }
                    capture = (IAudioCaptureClient)capObj;

                    if (client.Start() != 0) { RunMeterFallback(meter); continue; }

                    _loopbackOk = true;
                    byte[] copyBuf = new byte[16384];
                    while (_running)
                    {
                        uint packetLen;
                        if (capture.GetNextPacketSize(out packetLen) != 0) break;
                        bool gotFrames = false;
                        while (packetLen > 0 && _running)
                        {
                            IntPtr dataPtr; uint frames, flags; ulong devPos, qpcPos;
                            if (capture.GetBuffer(out dataPtr, out frames, out flags, out devPos, out qpcPos) != 0) break;
                            gotFrames = true;
                            int totalBytes = (int)(frames * blockAlign);
                            bool silent = (flags & 0x2) != 0;
                            if (silent || dataPtr == IntPtr.Zero || frames == 0)
                            {
                                lock (_lock)
                                {
                                    int fill = Math.Min((int)frames, FftSize);
                                    for (int i = 0; i < fill; i++) { _ring[_ringPos] = 0f; _ringPos = (_ringPos + 1) & (FftSize - 1); }
                                }
                            }
                            else if (totalBytes > 0)
                            {
                                if (copyBuf.Length < totalBytes) copyBuf = new byte[totalBytes];
                                Marshal.Copy(dataPtr, copyBuf, 0, totalBytes);
                                PushSamplesToRing(copyBuf, (int)frames, channels, blockAlign, isFloat);
                            }
                            capture.ReleaseBuffer(frames);
                            if (capture.GetNextPacketSize(out packetLen) != 0) break;
                        }
                        if (gotFrames) ComputeFftBands();
                        if (meter != null) { float pk; if (meter.GetPeakValue(out pk) == 0) _fallbackPeak = pk; }
                        Thread.Sleep(12);
                    }
                }
                catch { _loopbackOk = false; Thread.Sleep(400); }
                finally
                {
                    _loopbackOk = false;
                    if (client != null) { try { client.Stop(); } catch { } }
                    if (fmtPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(fmtPtr);
                    ReleaseCom(capture); ReleaseCom(client); ReleaseCom(meter); ReleaseCom(device); ReleaseCom(enumerator);
                }
            }
        }

        private void RunMeterFallback(IAudioMeterInformation meter)
        {
            _loopbackOk = false;
            int ticks = 0;
            while (_running && ticks < 80 && meter != null)
            {
                float pk = 0f;
                if (meter.GetPeakValue(out pk) != 0) break;
                _fallbackPeak = Math.Max(0f, Math.Min(1f, pk));
                Thread.Sleep(25);
                ticks++;
            }
            if (_running) Thread.Sleep(400);
        }

        private void PushSamplesToRing(byte[] buf, int frames, int channels, int blockAlign, bool isFloat)
        {
            lock (_lock)
            {
                int chCount = Math.Max(1, channels);
                for (int f = 0; f < frames; f++)
                {
                    int frameOff = f * blockAlign;
                    float sum = 0f;
                    if (isFloat) { for (int c = 0; c < chCount; c++) sum += BitConverter.ToSingle(buf, frameOff + c * 4); }
                    else { for (int c = 0; c < chCount; c++) sum += BitConverter.ToInt16(buf, frameOff + c * 2) / 32768f; }
                    _ring[_ringPos] = sum / chCount;
                    _ringPos = (_ringPos + 1) & (FftSize - 1);
                }
            }
        }

        private void ComputeFftBands()
        {
            lock (_lock)
            {
                int pos = _ringPos;
                for (int i = 0; i < FftSize; i++) { _fftRe[i] = _ring[(pos + i) & (FftSize - 1)] * _hann[i]; _fftIm[i] = 0.0; }
            }
            int j = 0;
            for (int i = 1; i < FftSize; i++)
            {
                int bit = FftSize >> 1;
                while ((j & bit) != 0) { j ^= bit; bit >>= 1; }
                j |= bit;
                if (i < j) { double tr = _fftRe[i]; _fftRe[i] = _fftRe[j]; _fftRe[j] = tr; double ti = _fftIm[i]; _fftIm[i] = _fftIm[j]; _fftIm[j] = ti; }
            }
            for (int len = 2; len <= FftSize; len <<= 1)
            {
                double ang = -2.0 * Math.PI / len;
                double wlenR = Math.Cos(ang), wlenI = Math.Sin(ang);
                int half = len >> 1;
                for (int i = 0; i < FftSize; i += len)
                {
                    double wr = 1.0, wi = 0.0;
                    for (int k = 0; k < half; k++)
                    {
                        int u = i + k, v = u + half;
                        double vr = _fftRe[v] * wr - _fftIm[v] * wi;
                        double vi = _fftRe[v] * wi + _fftIm[v] * wr;
                        _fftRe[v] = _fftRe[u] - vr; _fftIm[v] = _fftIm[u] - vi;
                        _fftRe[u] += vr; _fftIm[u] += vi;
                        double nextWr = wr * wlenR - wi * wlenI;
                        wi = wr * wlenI + wi * wlenR; wr = nextWr;
                    }
                }
            }

            float binHz = _sampleRate / (float)FftSize;
            int maxBin = FftSize / 2 - 1;
            float[] tilt = { 0.85f, 1.05f, 1.25f, 1.55f, 1.95f, 2.35f, 2.95f, 3.65f };

            lock (_lock)
            {
                for (int b = 0; b < BandCount; b++)
                {
                    int binLo = Math.Max(1, (int)Math.Floor(BandEdgesHz[b] / binHz));
                    int binHi = Math.Min(maxBin, (int)Math.Ceiling(BandEdgesHz[b + 1] / binHz));
                    if (binHi < binLo) binHi = binLo;
                    double sumSq = 0.0, peak = 0.0; int cnt = 0;
                    for (int k = binLo; k <= binHi; k++)
                    {
                        double mag = Math.Sqrt(_fftRe[k] * _fftRe[k] + _fftIm[k] * _fftIm[k]) * (4.0 / FftSize);
                        sumSq += mag * mag; if (mag > peak) peak = mag; cnt++;
                    }
                    double rms = cnt > 0 ? Math.Sqrt(sumSq / cnt) : 0.0;
                    double combined = (peak * 0.55 + rms * 0.65) * tilt[b] * 2.35;
                    _bandsRaw[b] = (float)Math.Min(1.0, Math.Pow(Math.Max(0.0, combined), 0.78));
                }
                _lastAudioDataUtc = DateTime.UtcNow;
            }
        }

        private static void ReleaseCom(object o) { if (o != null) { try { Marshal.ReleaseComObject(o); } catch { } } }
        public void Dispose() { Stop(); }
    }

    internal sealed class KeyboardController : IDisposable
    {
        private readonly object _lock = new object();
        private readonly object _asyncLock = new object();
        private readonly AutoResetEvent _asyncSignal = new AutoResetEvent(false);
        private Thread _asyncThread;
        private volatile bool _asyncRunning = false;
        private bool _hasPending = false;
        private Color _pendingColor;
        private bool _pendingForce = false;

        private Color _lastSentColor = Color.Empty;
        private bool _hasSentColor = false;

        public int KbType { get; private set; }
        public Color InitialColor { get; private set; }
        public int InitialBrightnessLevel { get; private set; }
        public bool IsAvailable { get; private set; }
        public string ResolvedDllDir { get; private set; }

        public int CalR { get; set; }
        public int CalG { get; set; }
        public int CalB { get; set; }

        private static readonly int[] OfficialBrightnessValues = { 0, 47, 95, 143, 191 };

        public KeyboardController()
        {
            CalR = 100; CalG = 100; CalB = 100;
        }

        public Color ApplyCalibration(Color input)
        {
            int r = (int)Math.Round(input.R * (CalR / 100.0));
            int g = (int)Math.Round(input.G * (CalG / 100.0));
            int b = (int)Math.Round(input.B * (CalB / 100.0));
            return Color.FromArgb(Math.Max(0, Math.Min(255, r)), Math.Max(0, Math.Min(255, g)), Math.Max(0, Math.Min(255, b)));
        }

        public static string FindDchuDllDir()
        {
            var candidates = new List<string>
            {
                AppDomain.CurrentDomain.BaseDirectory,
                DchuNative.DefaultDllDir,
                @"C:\Program Files\ControlCenter",
                @"C:\Program Files (x86)\ControlCenter3.0",
                @"C:\Program Files\ControlCenter3.0",
                @"C:\Program Files (x86)\Clevo\ControlCenter",
                @"C:\Program Files\Clevo\ControlCenter",
                Environment.SystemDirectory
            };
            string wow64 = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
            if (!string.IsNullOrEmpty(wow64)) candidates.Add(wow64);

            string[] oemRoots = { @"C:\Program Files (x86)\OEM", @"C:\Program Files\OEM", @"C:\Program Files (x86)", @"C:\Program Files" };
            foreach (string root in oemRoots)
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string sub in Directory.GetDirectories(root))
                    {
                        string name = Path.GetFileName(sub) ?? "";
                        if (name.IndexOf("ControlCenter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Clevo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("DCHU", StringComparison.OrdinalIgnoreCase) >= 0)
                            candidates.Add(sub);
                    }
                }
                catch { }
            }

            foreach (string dir in candidates)
            {
                try
                {
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && File.Exists(Path.Combine(dir, DchuNative.DllName)))
                        return dir;
                }
                catch { }
            }
            return null;
        }

        public void Initialize()
        {
            try
            {
                string dllDir = FindDchuDllDir();
                if (string.IsNullOrEmpty(dllDir)) { IsAvailable = false; return; }

                ResolvedDllDir = dllDir;
                DchuNative.SetDllDirectory(dllDir);

                byte[] buf13 = new byte[256];
                int ret13 = DchuNative.GetDCHU_Data_Buffer(13, buf13);
                KbType = buf13[15] & 0x0F;

                byte[] rgbBuf = new byte[3];
                DchuNative.ReadAppSettings(2, 0x51, 3, rgbBuf);
                InitialColor = Color.FromArgb(rgbBuf[0], rgbBuf[1], rgbBuf[2]);

                byte[] brBuf = new byte[1];
                DchuNative.ReadAppSettings(2, 0x23, 1, brBuf);
                InitialBrightnessLevel = Math.Max(0, Math.Min(4, (int)brBuf[0]));

                IsAvailable = (ret13 >= 0);

                if (IsAvailable && _asyncThread == null)
                {
                    _asyncRunning = true;
                    _asyncThread = new Thread(AsyncSendLoop) { IsBackground = true, Name = "KbAsyncSender" };
                    _asyncThread.Start();
                }
            }
            catch { IsAvailable = false; }
        }

        public void BeginSetAllColor(Color color, bool force = false)
        {
            if (!IsAvailable) return;
            lock (_asyncLock)
            {
                _pendingColor = color;
                _pendingForce = _pendingForce || force;
                _hasPending = true;
            }
            _asyncSignal.Set();
        }

        private void AsyncSendLoop()
        {
            while (_asyncRunning)
            {
                _asyncSignal.WaitOne(100);
                if (!_asyncRunning) break;
                Color c; bool force;
                lock (_asyncLock)
                {
                    if (!_hasPending) continue;
                    c = _pendingColor; force = _pendingForce;
                    _hasPending = false; _pendingForce = false;
                }
                SetAllColor(c, force);
            }
        }

        public void SetAllColor(Color color, bool force = false, bool applyCalibration = true)
        {
            if (!IsAvailable) return;
            Color effective = applyCalibration ? ApplyCalibration(color) : color;

            lock (_lock)
            {
                if (!force && _hasSentColor && _lastSentColor.R == effective.R && _lastSentColor.G == effective.G && _lastSentColor.B == effective.B)
                    return;

                int r = effective.R, g = effective.G, b = effective.B;
                // Official CC40 KBLED.dll scaling for KbType 6 / 22 (RGB15Color)
                if (KbType == 6 || KbType == 22)
                {
                    if (r == 0 && g == 254 && b == 129) b = 70;
                    r /= 2; g /= 2; b /= 2;
                }

                uint rgbPayload = (uint)((b << 16) | (r << 8) | g);
                SendUInt32(103, 0xF0000000u | rgbPayload);
                SendUInt32(103, 0xF1000000u | rgbPayload);
                SendUInt32(103, 0xF2000000u | rgbPayload);

                _lastSentColor = effective;
                _hasSentColor = true;
            }
        }

        public void SetBrightnessLevel(int level)
        {
            if (!IsAvailable) return;
            int clamped = Math.Max(0, Math.Min(4, level));
            lock (_lock) { SendUInt32(103, 0xF4000000u | (uint)OfficialBrightnessValues[clamped]); }
        }

        public void RestoreInitial()
        {
            if (!IsAvailable) return;
            lock (_asyncLock) { _hasPending = false; _pendingForce = false; }
            SetBrightnessLevel(InitialBrightnessLevel);
            SetAllColor(InitialColor, true, false);
        }

        private static void SendUInt32(int command, uint value)
        {
            DchuNative.SetDCHU_Data(command, BitConverter.GetBytes(value), 4);
        }

        public void Dispose()
        {
            _asyncRunning = false;
            _asyncSignal.Set();
            var t = _asyncThread;
            _asyncThread = null;
            if (t != null && t.IsAlive) { try { t.Join(200); } catch { } }
            _asyncSignal.Dispose();
        }
    }

    internal static class ColorUtils
    {
        public static Color HsvToColor(double h, double s, double v)
        {
            h = ((h % 360.0) + 360.0) % 360.0;
            double c = v * s;
            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            double m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromArgb(ClampByte((r + m) * 255.0), ClampByte((g + m) * 255.0), ClampByte((b + m) * 255.0));
        }

        public static void ColorToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max; s = (max == 0) ? 0 : d / max;
            if (d == 0) { h = 0; return; }
            if (max == r) h = 60.0 * (((g - b) / d) % 6.0);
            else if (max == g) h = 60.0 * (((b - r) / d) + 2.0);
            else h = 60.0 * (((r - g) / d) + 4.0);
            if (h < 0) h += 360.0;
        }

        public static Color SampleGradientList(IList<Color> colors, double t)
        {
            if (colors == null || colors.Count == 0) return Color.White;
            if (colors.Count == 1) return colors[0];
            double scaled = (t % 1.0) * colors.Count;
            if (scaled < 0) scaled += colors.Count;
            int idxA = (int)Math.Floor(scaled) % colors.Count;
            int idxB = (idxA + 1) % colors.Count;
            return LerpColor(colors[idxA], colors[idxB], scaled - Math.Floor(scaled));
        }

        public static Color LerpColor(Color a, Color b, double t)
        {
            return Color.FromArgb(ClampByte(a.R + (b.R - a.R) * t), ClampByte(a.G + (b.G - a.G) * t), ClampByte(a.B + (b.B - a.B) * t));
        }

        public static int ClampByte(double val)
        {
            int i = (int)Math.Round(val);
            return i < 0 ? 0 : (i > 255 ? 255 : i);
        }

        public static string ToHex(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

        public static Color IdealTextColor(Color bg)
        {
            return (0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B) > 140 ? Color.Black : Color.White;
        }

        public static Color ApplyMaxBrightness(Color c, int maxPct)
        {
            if (maxPct >= 100) return c;
            double scale = Math.Max(0.0, Math.Min(1.0, maxPct / 100.0));
            return Color.FromArgb(ClampByte(c.R * scale), ClampByte(c.G * scale), ClampByte(c.B * scale));
        }

        public static Color ApplyMinBrightness(Color c, int minPct)
        {
            if (minPct <= 0) return c;
            double floor = Math.Max(0.0, Math.Min(1.0, minPct / 100.0));
            double maxCh = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
            if (maxCh >= floor) return c;

            double nr = 255.0 * floor;
            if (maxCh <= 0.001) { int v = ClampByte(nr); return Color.FromArgb(v, v, v); }

            double scale = floor / maxCh;
            double mix = Math.Min(1.0, maxCh / 0.06);
            return Color.FromArgb(
                ClampByte(nr + (c.R * scale - nr) * mix),
                ClampByte(nr + (c.G * scale - nr) * mix),
                ClampByte(nr + (c.B * scale - nr) * mix));
        }
    }
}
