using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kadr
{
    /// <summary>Загрузка изображений, миниатюр и метаданных. Все методы безопасны для вызова из фонового потока.</summary>
    public static class ImageLoader
    {
        public static List<ImageItem> ScanFolder(string folder, string sortMode)
        {
            var items = new List<ImageItem>();
            try
            {
                foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly))
                {
                    if (!Utils.IsSupportedFile(path))
                    {
                        continue;
                    }
                    try
                    {
                        var info = new FileInfo(path);
                        if (!info.Exists)
                        {
                            continue;
                        }
                        items.Add(new ImageItem(info.FullName, Utils.GetFormatName(info.FullName), info.Length));
                    }
                    catch
                    {
                        // Отдельный недоступный файл не должен ломать открытие папки.
                    }
                }
            }
            catch
            {
                // Нет доступа к папке — вернём то, что успели собрать.
            }
            SortFolderItems(items, sortMode);
            return items;
        }

        public static void SortFolderItems(List<ImageItem> items, string sortMode)
        {
            Comparison<ImageItem> comparison;
            if (sortMode == "date")
            {
                comparison = delegate(ImageItem a, ImageItem b)
                {
                    int cmp = GetModified(a.Path).CompareTo(GetModified(b.Path));
                    if (cmp != 0) return -cmp;
                    return NaturalStringComparer.Instance.Compare(a.FileName, b.FileName);
                };
            }
            else if (sortMode == "size")
            {
                comparison = delegate(ImageItem a, ImageItem b)
                {
                    int cmp = a.FileSizeBytes.CompareTo(b.FileSizeBytes);
                    if (cmp != 0) return -cmp;
                    return NaturalStringComparer.Instance.Compare(a.FileName, b.FileName);
                };
            }
            else
            {
                comparison = delegate(ImageItem a, ImageItem b)
                {
                    int cmp = NaturalStringComparer.Instance.Compare(a.FileName, b.FileName);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
                };
            }
            items.Sort(comparison);
        }

        private static DateTime GetModified(string path)
        {
            try
            {
                return File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        // ── Миниатюры ────────────────────────────────────────────────────────

        public static BitmapSource LoadThumbnail(string path, int decodeWidth)
        {
            try
            {
                string ext = Path.GetExtension(path);
                if (string.Equals(ext, ".ico", StringComparison.OrdinalIgnoreCase))
                {
                    BitmapSource iconBitmap = LoadLargestIconFrame(path);
                    if (iconBitmap != null)
                    {
                        return ScaleDown(iconBitmap, decodeWidth);
                    }
                }

                int orientation = ReadOrientation(path);
                var bitmap = new BitmapImage();
                using (FileStream stream = OpenRead(path))
                {
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    bitmap.DecodePixelWidth = decodeWidth;
                    bitmap.StreamSource = stream;
                    if (orientation == 6) bitmap.Rotation = Rotation.Rotate90;
                    else if (orientation == 8) bitmap.Rotation = Rotation.Rotate270;
                    else if (orientation == 3) bitmap.Rotation = Rotation.Rotate180;
                    bitmap.EndInit();
                }
                BitmapSource result = bitmap;
                if (orientation == 2 || orientation == 4 || orientation == 5 || orientation == 7)
                {
                    result = ApplyOrientation(result, orientation);
                }
                if (result.CanFreeze && !result.IsFrozen)
                {
                    result.Freeze();
                }
                return result;
            }
            catch
            {
                return null;
            }
        }

        private static BitmapSource LoadLargestIconFrame(string path)
        {
            try
            {
                using (FileStream stream = OpenRead(path))
                {
                    BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    BitmapSource best = null;
                    long bestArea = -1;
                    foreach (BitmapFrame frame in decoder.Frames)
                    {
                        long area = (long)frame.PixelWidth * frame.PixelHeight;
                        if (area > bestArea)
                        {
                            bestArea = area;
                            best = frame;
                        }
                    }
                    if (best != null && best.CanFreeze && !best.IsFrozen)
                    {
                        best.Freeze();
                    }
                    return best;
                }
            }
            catch
            {
                return null;
            }
        }

        private static BitmapSource ScaleDown(BitmapSource source, int decodeWidth)
        {
            if (source.PixelWidth <= decodeWidth)
            {
                return source;
            }
            double scale = (double)decodeWidth / source.PixelWidth;
            var transformed = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            transformed.Freeze();
            return transformed;
        }

        // ── Полноразмерная загрузка ──────────────────────────────────────────

        public static LoadedImage Load(string path)
        {
            string ext = Path.GetExtension(path);
            bool isGif = string.Equals(ext, ".gif", StringComparison.OrdinalIgnoreCase);

            using (FileStream stream = OpenRead(path))
            {
                BitmapDecoder decoder;
                if (isGif)
                {
                    try
                    {
                        decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    }
                    catch
                    {
                        stream.Position = 0;
                        decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    }
                }
                else
                {
                    decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                }

                if (decoder.Frames == null || decoder.Frames.Count == 0)
                {
                    throw new NotSupportedException("В файле нет изображений.");
                }

                string format = Utils.GetFormatName(path);
                ExifInfo exif = ReadExif(decoder.Frames[0].Metadata as BitmapMetadata);

                if (decoder is GifBitmapDecoder && decoder.Frames.Count > 1)
                {
                    var frames = new List<BitmapSource>();
                    var delays = new List<int>();
                    foreach (BitmapFrame frame in decoder.Frames)
                    {
                        BitmapSource frozen = FreezeBitmap(frame);
                        frames.Add(frozen);
                        delays.Add(ReadGifDelay(frame.Metadata as BitmapMetadata));
                    }
                    BitmapSource first = frames[0];
                    return new LoadedImage
                    {
                        Frame = first,
                        Width = first.PixelWidth,
                        Height = first.PixelHeight,
                        FormatName = format,
                        Frames = frames,
                        Delays = delays,
                        IsAnimated = frames.Count > 1,
                        Exif = exif
                    };
                }

                BitmapFrame chosen = decoder.Frames[0];
                if (string.Equals(format, "ICO", StringComparison.OrdinalIgnoreCase) && decoder.Frames.Count > 1)
                {
                    long bestArea = -1;
                    foreach (BitmapFrame frame in decoder.Frames)
                    {
                        long area = (long)frame.PixelWidth * frame.PixelHeight;
                        if (area > bestArea)
                        {
                            bestArea = area;
                            chosen = frame;
                        }
                    }
                }

                int orientation = 1;
                if (!string.Equals(format, "ICO", StringComparison.OrdinalIgnoreCase))
                {
                    orientation = ReadOrientationFromMetadata(chosen.Metadata as BitmapMetadata);
                }

                BitmapSource primary = FreezeBitmap(ApplyOrientation(chosen, orientation));

                return new LoadedImage
                {
                    Frame = primary,
                    Width = primary.PixelWidth,
                    Height = primary.PixelHeight,
                    FormatName = format,
                    Frames = null,
                    Delays = null,
                    IsAnimated = false,
                    Exif = exif
                };
            }
        }

        private static FileStream OpenRead(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        private static int ReadOrientation(string path)
        {
            try
            {
                using (FileStream stream = OpenRead(path))
                {
                    BitmapDecoder decoder = BitmapDecoder.Create(
                        stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                    if (decoder.Frames.Count == 0)
                    {
                        return 1;
                    }
                    return ReadOrientationFromMetadata(decoder.Frames[0].Metadata as BitmapMetadata);
                }
            }
            catch
            {
                return 1;
            }
        }

        private static int ReadOrientationFromMetadata(BitmapMetadata metadata)
        {
            if (metadata == null)
            {
                return 1;
            }
            object value = Query(metadata, "/app1/ifd/{ushort=274}");
            if (value == null)
            {
                return 1;
            }
            try
            {
                int orientation = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                return orientation >= 1 && orientation <= 8 ? orientation : 1;
            }
            catch
            {
                return 1;
            }
        }

        /// <summary>Применяет ориентацию EXIF к уже декодированному растру.</summary>
        private static BitmapSource ApplyOrientation(BitmapSource source, int orientation)
        {
            if (orientation <= 1 || orientation > 8)
            {
                return source;
            }
            try
            {
                switch (orientation)
                {
                    case 2:
                        return TransformBitmap(source, new ScaleTransform(-1, 1));
                    case 3:
                        return TransformBitmap(source, new RotateTransform(180));
                    case 4:
                        return TransformBitmap(source, new ScaleTransform(1, -1));
                    case 5:
                        return TransformBitmap(TransformBitmap(source, new RotateTransform(90)), new ScaleTransform(-1, 1));
                    case 6:
                        return TransformBitmap(source, new RotateTransform(90));
                    case 7:
                        return TransformBitmap(TransformBitmap(source, new RotateTransform(270)), new ScaleTransform(-1, 1));
                    case 8:
                        return TransformBitmap(source, new RotateTransform(270));
                }
            }
            catch
            {
                // Если преобразование не поддерживается, показываем исходный растр.
            }
            return source;
        }

        private static BitmapSource TransformBitmap(BitmapSource source, Transform transform)
        {
            var transformed = new TransformedBitmap(source, transform);
            transformed.Freeze();
            return transformed;
        }

        /// <summary>
        /// Возвращает замороженный BitmapSource, не зависящий от потока и декодера, из которого он был прочитан.
        /// Кадр, привязанный к декодеру (BitmapFrameDecode), даже будучи замороженным остаётся связан с потоком
        /// загрузки и не подходит для сериализации XPS при печати. Поэтому он копируется в автономный
        /// CachedBitmap; запасной вариант — копия пикселей в новый растр.
        /// </summary>
        private static BitmapSource FreezeBitmap(BitmapSource source)
        {
            if (source == null) return null;
            if (source is CachedBitmap && source.IsFrozen) return source;
            try
            {
                var cached = new CachedBitmap(source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                cached.Freeze();
                return cached;
            }
            catch
            {
            }
            try
            {
                int width = source.PixelWidth;
                int height = source.PixelHeight;
                PixelFormat format = source.Format;
                BitmapPalette palette = source.Palette;
                double dpiX = source.DpiX > 0 ? source.DpiX : 96.0;
                double dpiY = source.DpiY > 0 ? source.DpiY : 96.0;
                int stride = (width * format.BitsPerPixel + 7) / 8;
                byte[] pixels = new byte[stride * height];
                source.CopyPixels(pixels, stride, 0);
                BitmapSource copy = BitmapSource.Create(width, height, dpiX, dpiY, format, palette, pixels, stride);
                copy.Freeze();
                return copy;
            }
            catch
            {
            }
            try
            {
                if (!source.IsFrozen && source.CanFreeze) source.Freeze();
            }
            catch
            {
            }
            return source;
        }

        // ── Метаданные ────────────────────────────────────────────────────────

        private static object Query(BitmapMetadata metadata, string query)
        {
            if (metadata == null)
            {
                return null;
            }
            try
            {
                return metadata.GetQuery(query);
            }
            catch
            {
                return null;
            }
        }

        private static string CleanString(object value)
        {
            if (value == null) return null;
            string text = value as string;
            if (text == null)
            {
                return null;
            }
            text = text.Trim('\0', ' ', '\t', '\r', '\n');
            return text.Length == 0 ? null : text;
        }

        private static int ReadGifDelay(BitmapMetadata metadata)
        {
            object value = Query(metadata, "/grctlext/Delay");
            if (value == null)
            {
                return 100;
            }
            try
            {
                int delay = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                if (delay <= 1)
                {
                    return 100;
                }
                return Math.Max(20, delay * 10);
            }
            catch
            {
                return 100;
            }
        }

        private static bool TryToDouble(object value, out double result)
        {
            result = 0;
            if (value == null) return false;
            Array array = value as Array;
            if (array != null)
            {
                if (array.Length == 0) return false;
                value = array.GetValue(0);
            }
            if (value is double)
            {
                result = (double)value;
                return true;
            }
            if (value is float)
            {
                result = (float)value;
                return true;
            }
            string text = value as string;
            if (text != null)
            {
                text = text.Trim().Replace(',', '.');
                int slash = text.IndexOf('/');
                if (slash > 0)
                {
                    double numerator, denominator;
                    if (double.TryParse(text.Substring(0, slash), NumberStyles.Float, CultureInfo.InvariantCulture, out numerator)
                        && double.TryParse(text.Substring(slash + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out denominator)
                        && denominator != 0)
                    {
                        result = numerator / denominator;
                        return true;
                    }
                }
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
            }
            try
            {
                if (value is IConvertible)
                {
                    result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    return true;
                }
            }
            catch
            {
                // ignore
            }
            return false;
        }

        private static string ToIsoString(object value)
        {
            if (value == null) return null;
            Array array = value as Array;
            if (array != null && array.Length > 0)
            {
                value = array.GetValue(0);
            }
            string text = value as string;
            if (text != null)
            {
                return text.Trim('\0', ' ');
            }
            try
            {
                return Convert.ToInt32(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            }
            catch
            {
                double d;
                if (TryToDouble(value, out d))
                {
                    return Math.Round(d).ToString(CultureInfo.InvariantCulture);
                }
                return null;
            }
        }

        private static ExifInfo ReadExif(BitmapMetadata metadata)
        {
            var info = new ExifInfo();
            if (metadata == null)
            {
                return info;
            }

            string make = CleanString(Query(metadata, "/app1/ifd/{ushort=271}"));
            string model = CleanString(Query(metadata, "/app1/ifd/{ushort=272}"));
            if (!string.IsNullOrEmpty(model))
            {
                string firstMakeWord = null;
                if (!string.IsNullOrEmpty(make))
                {
                    string[] parts = make.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length > 0) firstMakeWord = parts[0];
                }
                if (!string.IsNullOrEmpty(firstMakeWord)
                    && model.IndexOf(firstMakeWord, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    info.Camera = make + " " + model;
                }
                else
                {
                    info.Camera = model;
                }
            }
            else if (!string.IsNullOrEmpty(make))
            {
                info.Camera = make;
            }

            info.Lens = CleanString(Query(metadata, "/app1/ifd/exif/{ushort=42036}"));

            object dateValue = Query(metadata, "/app1/ifd/exif/{ushort=36867}");
            if (dateValue == null)
            {
                dateValue = Query(metadata, "/app1/ifd/{ushort=306}");
            }
            if (dateValue is DateTime)
            {
                info.DateTaken = Utils.FormatDate((DateTime)dateValue);
            }
            else
            {
                string dateText = CleanString(dateValue);
                DateTime parsed;
                if (!string.IsNullOrEmpty(dateText)
                    && DateTime.TryParseExact(dateText, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out parsed))
                {
                    info.DateTaken = Utils.FormatDate(parsed);
                }
            }

            double number;
            if (TryToDouble(Query(metadata, "/app1/ifd/exif/{ushort=33434}"), out number) && number > 0)
            {
                if (number >= 1)
                {
                    info.Exposure = number.ToString("0.#", Utils.Ru) + " с";
                }
                else
                {
                    double denominator = Math.Round(1.0 / number);
                    if (denominator < 1) denominator = 1;
                    info.Exposure = "1/" + denominator.ToString("0", Utils.Ru) + " с";
                }
            }

            if (TryToDouble(Query(metadata, "/app1/ifd/exif/{ushort=33437}"), out number) && number > 0)
            {
                info.Aperture = "f/" + number.ToString("0.#", Utils.Ru);
            }

            string iso = ToIsoString(Query(metadata, "/app1/ifd/exif/{ushort=34855}"));
            if (!string.IsNullOrEmpty(iso))
            {
                info.Iso = "ISO " + iso;
            }

            if (TryToDouble(Query(metadata, "/app1/ifd/exif/{ushort=37386}"), out number) && number > 0)
            {
                info.FocalLength = number.ToString("0.#", Utils.Ru) + " мм";
            }

            return info;
        }
    }
}
