using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kadr
{
    public sealed class ImageItem : INotifyPropertyChanged
    {
        private string _subtitle;
        private Brush _thumbnailBrush;
        private Visibility _placeholderVisibility;
        private bool _dimensionsKnown;

        public ImageItem(string path, string formatName, long fileSizeBytes)
        {
            Path = path;
            FileName = System.IO.Path.GetFileName(path);
            DirectoryPath = System.IO.Path.GetDirectoryName(path) ?? string.Empty;
            FormatName = formatName;
            FileSizeBytes = fileSizeBytes;
            _subtitle = formatName + " · " + Utils.FormatSize(fileSizeBytes);
            _thumbnailBrush = Theme.Brush("SurfaceActive");
            _placeholderVisibility = Visibility.Visible;
            ThumbState = 0;
        }

        public string Path { get; private set; }
        public string FileName { get; private set; }
        public string DirectoryPath { get; private set; }
        public string FormatName { get; private set; }
        public long FileSizeBytes { get; private set; }
        public string SizeText { get { return Utils.FormatSize(FileSizeBytes); } }
        public int ThumbState { get; set; }

        public string Subtitle
        {
            get { return _subtitle; }
            private set
            {
                if (_subtitle != value)
                {
                    _subtitle = value;
                    Raise("Subtitle");
                }
            }
        }

        public Brush ThumbnailBrush
        {
            get { return _thumbnailBrush; }
            set
            {
                _thumbnailBrush = value;
                Raise("ThumbnailBrush");
            }
        }

        public Visibility PlaceholderVisibility
        {
            get { return _placeholderVisibility; }
            set
            {
                _placeholderVisibility = value;
                Raise("PlaceholderVisibility");
            }
        }

        public bool DimensionsKnown { get { return _dimensionsKnown; } }

        public void UpdateDimensions(int width, int height)
        {
            _dimensionsKnown = true;
            Subtitle = width + " × " + height + " · " + Utils.FormatSize(FileSizeBytes);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void Raise(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(name));
            }
        }
    }

    public sealed class ExifInfo
    {
        public string Camera { get; set; }
        public string Lens { get; set; }
        public string DateTaken { get; set; }
        public string Exposure { get; set; }
        public string Aperture { get; set; }
        public string Iso { get; set; }
        public string FocalLength { get; set; }

        public bool HasAny
        {
            get
            {
                return !string.IsNullOrEmpty(Camera) || !string.IsNullOrEmpty(Lens)
                    || !string.IsNullOrEmpty(DateTaken) || !string.IsNullOrEmpty(Exposure)
                    || !string.IsNullOrEmpty(Aperture) || !string.IsNullOrEmpty(Iso)
                    || !string.IsNullOrEmpty(FocalLength);
            }
        }
    }

    public sealed class LoadedImage
    {
        public BitmapSource Frame { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string FormatName { get; set; }
        public List<BitmapSource> Frames { get; set; }
        public List<int> Delays { get; set; }
        public bool IsAnimated { get; set; }
        public ExifInfo Exif { get; set; }
    }

    public sealed class AppSettings
    {
        public bool DarkTheme { get; set; }
        public int SlideshowSeconds { get; set; }
        public bool ConfirmDelete { get; set; }
        public bool InfoOnOpen { get; set; }
        public bool SidebarCollapsed { get; set; }
        public string SortMode { get; set; }
        public List<string> Favorites { get; private set; }
        public List<string> Recents { get; private set; }

        public AppSettings()
        {
            DarkTheme = true;
            SlideshowSeconds = 3;
            ConfirmDelete = true;
            InfoOnOpen = false;
            SidebarCollapsed = false;
            SortMode = "name";
            Favorites = new List<string>();
            Recents = new List<string>();
        }

        public static string SettingsDirectory
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kadr");
            }
        }

        public static string SettingsFile
        {
            get { return System.IO.Path.Combine(SettingsDirectory, "settings.ini"); }
        }

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                if (!File.Exists(SettingsFile))
                {
                    return settings;
                }
                foreach (string rawLine in File.ReadAllLines(SettingsFile, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#"))
                    {
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "theme":
                            settings.DarkTheme = !string.Equals(value, "light", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "slideshow":
                            int seconds;
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds)
                                && seconds >= 1 && seconds <= 60)
                            {
                                settings.SlideshowSeconds = seconds;
                            }
                            break;
                        case "confirm_delete":
                            settings.ConfirmDelete = value != "0";
                            break;
                        case "info_on_open":
                            settings.InfoOnOpen = value == "1";
                            break;
                        case "sidebar_collapsed":
                            settings.SidebarCollapsed = value == "1";
                            break;
                        case "sort":
                            if (value == "name" || value == "date" || value == "size")
                            {
                                settings.SortMode = value;
                            }
                            break;
                        case "favorite":
                        case "recent":
                            string path = DecodePath(value);
                            if (!string.IsNullOrEmpty(path))
                            {
                                List<string> target = key == "favorite" ? settings.Favorites : settings.Recents;
                                if (!ContainsPath(target, path))
                                {
                                    target.Add(path);
                                }
                            }
                            break;
                    }
                }
            }
            catch
            {
                // Повреждённый файл настроек не должен мешать запуску приложения.
            }

            if (settings.Favorites.Count > 300)
            {
                settings.Favorites.RemoveRange(300, settings.Favorites.Count - 300);
            }
            if (settings.Recents.Count > 40)
            {
                settings.Recents.RemoveRange(40, settings.Recents.Count - 40);
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                var lines = new List<string>();
                lines.Add("# Настройки приложения «Кадр»");
                lines.Add("theme=" + (DarkTheme ? "dark" : "light"));
                lines.Add("slideshow=" + SlideshowSeconds.ToString(CultureInfo.InvariantCulture));
                lines.Add("confirm_delete=" + (ConfirmDelete ? "1" : "0"));
                lines.Add("info_on_open=" + (InfoOnOpen ? "1" : "0"));
                lines.Add("sidebar_collapsed=" + (SidebarCollapsed ? "1" : "0"));
                lines.Add("sort=" + SortMode);
                foreach (string path in Favorites)
                {
                    lines.Add("favorite=" + EncodePath(path));
                }
                foreach (string path in Recents)
                {
                    lines.Add("recent=" + EncodePath(path));
                }
                File.WriteAllLines(SettingsFile, lines.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
                // Если каталог недоступен для записи, просто продолжаем работу.
            }
        }

        public void ResetPreferences()
        {
            DarkTheme = true;
            SlideshowSeconds = 3;
            ConfirmDelete = true;
            InfoOnOpen = false;
            SidebarCollapsed = false;
            SortMode = "name";
        }

        public bool IsFavorite(string path)
        {
            return ContainsPath(Favorites, path);
        }

        public bool ToggleFavorite(string path)
        {
            if (ContainsPath(Favorites, path))
            {
                RemovePath(Favorites, path);
                return false;
            }
            Favorites.Insert(0, path);
            if (Favorites.Count > 300)
            {
                Favorites.RemoveRange(300, Favorites.Count - 300);
            }
            return true;
        }

        public void AddRecent(string path)
        {
            RemovePath(Recents, path);
            Recents.Insert(0, path);
            if (Recents.Count > 40)
            {
                Recents.RemoveRange(40, Recents.Count - 40);
            }
        }

        public void RemoveFromAll(string path)
        {
            RemovePath(Favorites, path);
            RemovePath(Recents, path);
        }

        public static bool ContainsPath(List<string> list, string path)
        {
            foreach (string item in list)
            {
                if (string.Equals(item, path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static void RemovePath(List<string> list, string path)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    list.RemoveAt(i);
                }
            }
        }

        private static string EncodePath(string path)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(path));
        }

        private static string DecodePath(string value)
        {
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(value));
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Естественная сортировка имён: «2.jpg» раньше, чем «10.jpg».</summary>
    public sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

        public int Compare(string x, string y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            int i = 0;
            int j = 0;
            while (i < x.Length && j < y.Length)
            {
                char cx = x[i];
                char cy = y[j];
                if (char.IsDigit(cx) && char.IsDigit(cy))
                {
                    int si = i;
                    int sj = j;
                    while (i < x.Length && char.IsDigit(x[i])) i++;
                    while (j < y.Length && char.IsDigit(y[j])) j++;
                    string nx = x.Substring(si, i - si).TrimStart('0');
                    string ny = y.Substring(sj, j - sj).TrimStart('0');
                    if (nx.Length != ny.Length)
                    {
                        return nx.Length.CompareTo(ny.Length);
                    }
                    int cmp = string.CompareOrdinal(nx, ny);
                    if (cmp != 0)
                    {
                        return cmp;
                    }
                    continue;
                }
                int ci = char.ToUpperInvariant(cx).CompareTo(char.ToUpperInvariant(cy));
                if (ci != 0)
                {
                    return ci;
                }
                i++;
                j++;
            }
            int left = x.Length - i;
            int right = y.Length - j;
            if (left != right)
            {
                return left.CompareTo(right);
            }
            return string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase);
        }
    }
}
