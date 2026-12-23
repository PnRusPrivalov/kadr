using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Kadr
{
    public static class Utils
    {
        public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        private static readonly Dictionary<string, string> ExtensionFormats = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".jpg", "JPEG" }, { ".jpeg", "JPEG" }, { ".jpe", "JPEG" }, { ".jfif", "JPEG" },
            { ".png", "PNG" }, { ".apng", "PNG" },
            { ".gif", "GIF" },
            { ".bmp", "BMP" }, { ".dib", "BMP" },
            { ".tif", "TIFF" }, { ".tiff", "TIFF" },
            { ".ico", "ICO" },
            { ".webp", "WebP" },
            { ".avif", "AVIF" },
            { ".heic", "HEIC" }, { ".heif", "HEIC" },
            { ".jxr", "JPEG XR" }, { ".wdp", "JPEG XR" }, { ".hdp", "JPEG XR" }
        };

        public const string ImagesDialogFilter =
            "Изображения|*.jpg;*.jpeg;*.jpe;*.jfif;*.png;*.bmp;*.dib;*.gif;*.tif;*.tiff;*.ico;*.webp;*.avif;*.heic;*.heif;*.jxr;*.wdp;*.hdp|" +
            "JPEG|*.jpg;*.jpeg;*.jpe;*.jfif|PNG|*.png|GIF|*.gif|BMP|*.bmp;*.dib|TIFF|*.tif;*.tiff|WebP|*.webp|Все файлы|*.*";

        public const string ImagesDialogExtensions =
            "*.jpg;*.jpeg;*.jpe;*.jfif;*.png;*.bmp;*.dib;*.gif;*.tif;*.tiff;*.ico;*.webp;*.avif;*.heic;*.heif;*.jxr;*.wdp;*.hdp";

        public static bool TryGetFormatName(string path, out string format)
        {
            string ext = Path.GetExtension(path);
            if (!string.IsNullOrEmpty(ext) && ExtensionFormats.TryGetValue(ext, out format))
            {
                return true;
            }
            format = null;
            return false;
        }

        public static string GetFormatName(string path)
        {
            string format;
            if (TryGetFormatName(path, out format))
            {
                return format;
            }
            string ext = Path.GetExtension(path);
            return string.IsNullOrEmpty(ext) ? "ФАЙЛ" : ext.TrimStart('.').ToUpperInvariant();
        }

        public static bool IsSupportedFile(string path)
        {
            string ignored;
            return TryGetFormatName(path, out ignored);
        }

        public static bool IsWallpaperFormat(string path)
        {
            string ext = Path.GetExtension(path);
            return string.Equals(ext, ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".jpeg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".bmp", StringComparison.OrdinalIgnoreCase);
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024)
            {
                return bytes.ToString(Ru) + " Б";
            }
            double kb = bytes / 1024.0;
            if (kb < 1024)
            {
                return kb.ToString(kb >= 100 ? "0" : "0.#", Ru) + " КБ";
            }
            double mb = kb / 1024.0;
            if (mb < 1024)
            {
                return mb.ToString(mb >= 100 ? "0" : "0.##", Ru) + " МБ";
            }
            double gb = mb / 1024.0;
            return gb.ToString("0.##", Ru) + " ГБ";
        }

        public static string FormatDate(DateTime value)
        {
            return value.ToString("dd.MM.yyyy HH:mm", Ru);
        }

        public static string Plural(int count, string one, string few, string many)
        {
            int n = Math.Abs(count) % 100;
            int n1 = n % 10;
            if (n > 10 && n < 20) return many;
            if (n1 > 1 && n1 < 5) return few;
            if (n1 == 1) return one;
            return many;
        }

        public static string FilesCount(int count)
        {
            return count + " " + Plural(count, "файл", "файла", "файлов");
        }

        public static string TrimForDisplay(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength) return value;
            return value.Substring(0, Math.Max(1, maxLength - 1)) + "…";
        }
    }
}
