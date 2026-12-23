using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Kadr
{
    /// <summary>
    /// Хранилище цветов и кистей. Кисти создаются один раз и остаются «живыми»:
    /// каждая кисть привязана к своему источнику цвета, поэтому при смене темы
    /// оформление обновляется мгновенно во всех элементах, включая стили и шаблоны.
    /// (Обычную кисть WPF заморозил бы при запечатывании стиля.)
    /// </summary>
    public static class Theme
    {
        private sealed class ColorSource : INotifyPropertyChanged
        {
            private Color _value;

            public ColorSource(Color value)
            {
                _value = value;
            }

            public Color Value
            {
                get { return _value; }
                set
                {
                    if (_value == value) return;
                    _value = value;
                    PropertyChangedEventHandler handler = PropertyChanged;
                    if (handler != null)
                    {
                        handler(this, new PropertyChangedEventArgs("Value"));
                    }
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        private sealed class Entry
        {
            public Color Dark;
            public Color Light;
            public SolidColorBrush Brush;
            public ColorSource Source;
        }

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();

        private static readonly Color DarkViewerFrom = Color.FromRgb(0x0A, 0x0C, 0x11);
        private static readonly Color DarkViewerTo = Color.FromRgb(0x12, 0x16, 0x22);
        private static readonly Color LightViewerFrom = Color.FromRgb(0xEE, 0xF1, 0xF7);
        private static readonly Color LightViewerTo = Color.FromRgb(0xDF, 0xE5, 0xF0);

        public static LinearGradientBrush ViewerBackground { get; private set; }
        public static bool IsDark { get; private set; }
        public static event Action Changed;

        static Theme()
        {
            // ── Тёмная тема / светлая тема ───────────────────────────────
            Add("WindowBg", "#0E1015", "#F2F4F9");
            Add("SidebarBg", "#12151C", "#FFFFFF");
            Add("Surface", "#181C25", "#FFFFFF");
            Add("SurfaceHover", "#202632", "#F1F4FA");
            Add("SurfaceActive", "#273040", "#E7ECF6");
            Add("SurfaceStrong", "#323C4F", "#D8E0EE");
            Add("Border", "#252C3A", "#E1E6F0");
            Add("BorderSubtle", "#1C222E", "#EDF0F6");

            Add("TextPrimary", "#F3F5FA", "#131826");
            Add("TextSecondary", "#A6B0C3", "#5B667A");
            Add("TextTertiary", "#748096", "#8D97AA");
            Add("TextOnAccent", "#FFFFFF", "#FFFFFF");

            Add("Accent", "#7188FF", "#506BFF");
            Add("AccentHover", "#879BFF", "#4059EE");
            Add("AccentPressed", "#6178F2", "#354DDA");
            Add("AccentSoft", "#202A4D", "#E8EDFF");

            Add("Danger", "#FF6B72", "#E5484D");
            Add("DangerHover", "#FF8187", "#D23B40");
            Add("DangerSoft", "#3A1D25", "#FDECEC");
            Add("Success", "#48D59C", "#1FA774");
            Add("Warning", "#F5B955", "#C8871A");

            Add("SelectionBg", "#212B48", "#E8EDFF");
            Add("SelectionHover", "#29355A", "#DDE5FF");
            Add("SegBg", "#0B0D12", "#EEF1F7");
            Add("SegSelected", "#262E3E", "#FFFFFF");
            Add("InputBg", "#0F1218", "#F5F7FB");
            Add("BadgeBg", "#1E2533", "#EEF1F7");

            Add("ToolbarBg", "#E8171B24", "#F2FFFFFF");
            Add("StatusBg", "#E0151922", "#EEFFFFFF");
            Add("OverlayBackdrop", "#B80A0C11", "#8C1B2230");
            Add("ToastBg", "#293143", "#1F2634");
            Add("ToastText", "#F7F8FB", "#FFFFFF");
            Add("TooltipBg", "#293143", "#1F2634");
            Add("TooltipText", "#FFFFFF", "#FFFFFF");

            Add("ScrollThumb", "#3A4559", "#C9D1DF");
            Add("ScrollThumbHover", "#50607A", "#AAB5C9");
            Add("DropOverlayBg", "#DE0E1015", "#DEF2F4F9");
            Add("CheckMark", "#FFFFFF", "#FFFFFF");

            var gradient = new LinearGradientBrush();
            gradient.StartPoint = new Point(0, 0);
            gradient.EndPoint = new Point(1, 1);
            gradient.GradientStops.Add(new GradientStop(DarkViewerFrom, 0));
            gradient.GradientStops.Add(new GradientStop(DarkViewerTo, 1));
            ViewerBackground = gradient;

            IsDark = true;
        }

        private static void Add(string key, string darkHex, string lightHex)
        {
            var entry = new Entry();
            entry.Dark = ParseColor(darkHex);
            entry.Light = ParseColor(lightHex);
            entry.Source = new ColorSource(entry.Dark);
            entry.Brush = new SolidColorBrush(entry.Dark);
            // Привязка не даёт WPF заморозить кисть при запечатывании стилей,
            // а смена Source.Value мгновенно обновляет цвет во всём интерфейсе.
            BindingOperations.SetBinding(entry.Brush, SolidColorBrush.ColorProperty, new Binding("Value")
            {
                Source = entry.Source,
                Mode = BindingMode.OneWay
            });
            Entries[key] = entry;
        }

        private static Color ParseColor(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        /// <summary>Живая кисть по ключу темы. Не замораживайте её вручную.</summary>
        public static SolidColorBrush Brush(string key)
        {
            Entry entry;
            if (Entries.TryGetValue(key, out entry))
            {
                return entry.Brush;
            }
            return Entries["TextPrimary"].Brush;
        }

        public static void Apply(bool dark, bool raiseEvent)
        {
            IsDark = dark;
            foreach (KeyValuePair<string, Entry> pair in Entries)
            {
                Entry entry = pair.Value;
                entry.Source.Value = dark ? entry.Dark : entry.Light;
            }

            ViewerBackground.GradientStops[0].Color = dark ? DarkViewerFrom : LightViewerFrom;
            ViewerBackground.GradientStops[1].Color = dark ? DarkViewerTo : LightViewerTo;

            if (raiseEvent)
            {
                Action handler = Changed;
                if (handler != null)
                {
                    handler();
                }
            }
        }
    }
}
