using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kadr
{
    public sealed partial class MainWindow
    {
        // Сведения
        private StackPanel _detailsContent;
        private ScrollViewer _detailsScroll;

        // Настройки
        private Border _settingsCard;
        private Border _darkCard;
        private Border _lightCard;
        private IconGlyph _darkCheck;
        private IconGlyph _lightCheck;
        private Button[] _intervalButtons;
        private CheckBox _switchConfirm;
        private CheckBox _switchInfo;
        private Button _btnSettingsClose;
        private Button _btnSettingsDone;
        private Button _btnSettingsReset;
        private bool _settingsUiLoading;

        // Подтверждение удаления
        private TextBlock _confirmFileName;
        private Button _btnConfirmCancel;
        private Button _btnConfirmDelete;
        private ImageItem _pendingDelete;

        // Уведомление
        private Border _toast;
        private IconGlyph _toastIcon;
        private TextBlock _toastText;

        private static readonly int[] SlideshowPresets = { 2, 3, 5, 10 };
        private static readonly SolidColorBrush ToastSuccessBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x63, 0xE6, 0xA8)));
        private static readonly SolidColorBrush ToastErrorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x6B)));

        private static SolidColorBrush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        // ── Панель «Сведения» ────────────────────────────────────────────────

        private Border BuildDetailsPanel()
        {
            var panel = new Border
            {
                Width = 304,
                Background = Theme.Brush("SidebarBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1, 0, 0, 0)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            panel.Child = grid;

            var header = new Grid { Height = 52, Margin = new Thickness(18, 0, 8, 0) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock title = Ui.Text("Сведения", 16, FontWeights.SemiBold, "TextPrimary");
            title.FontFamily = Ui.FontDisplay;
            title.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(title);

            _btnCloseDetails = Ui.IconButton("close", "Закрыть сведения (I)", 14, 30, 1.8);
            _btnCloseDetails.Click += delegate { SetInfoVisible(false, true); };
            Grid.SetColumn(_btnCloseDetails, 1);
            header.Children.Add(_btnCloseDetails);

            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            _detailsContent = new StackPanel { Margin = new Thickness(18, 2, 18, 20) };
            _detailsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = _detailsContent
            };
            Grid.SetRow(_detailsScroll, 1);
            grid.Children.Add(_detailsScroll);

            return panel;
        }

        private void UpdateDetailsPanel()
        {
            if (_detailsContent == null) return;
            if (!_infoVisible || _selected == null) return;

            _detailsContent.Children.Clear();
            ImageItem item = _selected;

            // Карточка файла
            var hero = new Border
            {
                Background = Theme.Brush("Surface"),
                BorderBrush = Theme.Brush("BorderSubtle"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14)
            };
            var heroGrid = new Grid();
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var badge = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush("AccentSoft"),
                VerticalAlignment = VerticalAlignment.Top
            };
            TextBlock badgeText = Ui.Text(item.FormatName, 9.5, FontWeights.SemiBold, "Accent");
            badgeText.HorizontalAlignment = HorizontalAlignment.Center;
            badgeText.VerticalAlignment = VerticalAlignment.Center;
            badgeText.TextAlignment = TextAlignment.Center;
            badge.Child = badgeText;
            heroGrid.Children.Add(badge);

            var heroTexts = new StackPanel
            {
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock fileName = Ui.Text(item.FileName, 13.5, FontWeights.SemiBold, "TextPrimary");
            fileName.TextWrapping = TextWrapping.Wrap;
            heroTexts.Children.Add(fileName);

            string heroSubtitle = item.SizeText;
            if (_loaded != null)
            {
                heroSubtitle += " · " + _loaded.Width.ToString(CultureInfo.InvariantCulture) + " × "
                    + _loaded.Height.ToString(CultureInfo.InvariantCulture) + " px";
            }
            TextBlock subtitle = Ui.Text(heroSubtitle, 12, FontWeights.Normal, "TextSecondary");
            subtitle.Margin = new Thickness(0, 3, 0, 0);
            subtitle.TextWrapping = TextWrapping.Wrap;
            heroTexts.Children.Add(subtitle);

            Grid.SetColumn(heroTexts, 1);
            heroGrid.Children.Add(heroTexts);
            hero.Child = heroGrid;
            _detailsContent.Children.Add(hero);

            if (_loadFailed)
            {
                var errorNote = new Border
                {
                    Background = Theme.Brush("DangerSoft"),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 12, 0, 0),
                    Child = Ui.Text("Не удалось декодировать изображение. Файл может быть повреждён или использовать неподдерживаемый системой кодек.", 12, FontWeights.Normal, "Danger")
                };
                ((TextBlock)errorNote.Child).TextWrapping = TextWrapping.Wrap;
                ((TextBlock)errorNote.Child).LineHeight = 18;
                _detailsContent.Children.Add(errorNote);
            }

            AddDetailsSection("Файл");
            AddInfoRow("Формат", item.FormatName);
            AddInfoRow("Размер", item.SizeText);
            if (_loaded != null)
            {
                AddInfoRow("Разрешение", _loaded.Width.ToString(CultureInfo.InvariantCulture) + " × "
                    + _loaded.Height.ToString(CultureInfo.InvariantCulture) + " пикс.");
            }
            else if (_loadingInProgress)
            {
                AddInfoRow("Разрешение", "Загрузка…");
            }
            try
            {
                var fileInfo = new FileInfo(item.Path);
                AddInfoRow("Изменён", Utils.FormatDate(fileInfo.LastWriteTime));
                AddInfoRow("Создан", Utils.FormatDate(fileInfo.CreationTime));
            }
            catch
            {
                // Некоторые файловые системы не отдают даты — пропускаем.
            }
            AddWideInfo("Расположение", item.DirectoryPath);

            if (_loaded != null && _loaded.Exif != null && _loaded.Exif.HasAny)
            {
                ExifInfo exif = _loaded.Exif;
                AddDetailsSection("Камера");
                if (!string.IsNullOrEmpty(exif.Camera)) AddInfoRow("Камера", exif.Camera);
                if (!string.IsNullOrEmpty(exif.Lens)) AddInfoRow("Объектив", exif.Lens);
                if (!string.IsNullOrEmpty(exif.Exposure)) AddInfoRow("Выдержка", exif.Exposure);
                if (!string.IsNullOrEmpty(exif.Aperture)) AddInfoRow("Диафрагма", exif.Aperture);
                if (!string.IsNullOrEmpty(exif.Iso)) AddInfoRow("ISO", exif.Iso);
                if (!string.IsNullOrEmpty(exif.FocalLength)) AddInfoRow("Фокусное расст.", exif.FocalLength);
                if (!string.IsNullOrEmpty(exif.DateTaken)) AddInfoRow("Дата съёмки", exif.DateTaken);
            }

            AddDetailsSection("Действия");
            var actions = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
            Button printButton = Ui.SecondaryButton("Отправить на печать", "printer", 38, 12.5);
            printButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            printButton.Margin = new Thickness(0, 0, 0, 8);
            printButton.IsEnabled = _loaded != null;
            printButton.Click += delegate { PrintCurrentImage(); };
            actions.Children.Add(printButton);

            Button explorerButton = Ui.SecondaryButton("Показать в проводнике", "external", 38, 12.5);
            explorerButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            explorerButton.Margin = new Thickness(0, 0, 0, 8);
            explorerButton.Click += delegate { OpenInExplorer(); };
            actions.Children.Add(explorerButton);

            Button copyPathButton = Ui.SecondaryButton("Копировать путь", "copy", 38, 12.5);
            copyPathButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            copyPathButton.Click += delegate { CopyCurrentPath(); };
            actions.Children.Add(copyPathButton);

            if (Utils.IsWallpaperFormat(item.Path))
            {
                Button wallpaperButton = Ui.GhostButton("Сделать фоном рабочего стола", "monitor", 36, 12.5);
                wallpaperButton.HorizontalAlignment = HorizontalAlignment.Stretch;
                wallpaperButton.Margin = new Thickness(0, 6, 0, 0);
                wallpaperButton.Click += delegate { SetAsWallpaper(); };
                actions.Children.Add(wallpaperButton);
            }
            _detailsContent.Children.Add(actions);
        }

        private void AddDetailsSection(string title)
        {
            TextBlock header = Ui.Text(title.ToUpperInvariant(), 11.5, FontWeights.SemiBold, "TextTertiary");
            header.Margin = new Thickness(2, 18, 0, 10);
            _detailsContent.Children.Add(header);
        }

        private void AddInfoRow(string label, string value)
        {
            var row = new Grid { Margin = new Thickness(2, 0, 0, 9) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock labelBlock = Ui.Text(label, 12.5, FontWeights.Normal, "TextSecondary");
            labelBlock.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(labelBlock);

            TextBlock valueBlock = Ui.Text(value, 12.5, FontWeights.Medium, "TextPrimary");
            valueBlock.TextWrapping = TextWrapping.Wrap;
            valueBlock.LineHeight = 18;
            Grid.SetColumn(valueBlock, 1);
            row.Children.Add(valueBlock);

            _detailsContent.Children.Add(row);
        }

        private void AddWideInfo(string label, string value)
        {
            TextBlock labelBlock = Ui.Text(label, 12.5, FontWeights.Normal, "TextSecondary");
            labelBlock.Margin = new Thickness(2, 0, 0, 3);
            _detailsContent.Children.Add(labelBlock);

            TextBlock valueBlock = Ui.Text(value, 12, FontWeights.Normal, "TextPrimary");
            valueBlock.TextWrapping = TextWrapping.Wrap;
            valueBlock.LineHeight = 18;
            valueBlock.Margin = new Thickness(2, 0, 0, 4);
            _detailsContent.Children.Add(valueBlock);
        }

        // ── Уведомления ──────────────────────────────────────────────────────

        private Border BuildToast()
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _toastIcon = Ui.Icon("check", 16, 1.9, false, null);
            _toastIcon.Foreground = ToastSuccessBrush;
            _toastIcon.Margin = new Thickness(0, 0, 8, 0);
            panel.Children.Add(_toastIcon);

            _toastText = Ui.Text(string.Empty, 12.5, FontWeights.Medium, "ToastText");
            _toastText.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(_toastText);

            return new Border
            {
                Background = Theme.Brush("ToastBg"),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 9, 16, 9),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 74, 0, 0),
                Effect = Ui.Shadow(20, 7, 0.3),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Opacity = 0,
                RenderTransform = new TranslateTransform(0, -8),
                Child = panel
            };
        }

        private void ShowToast(string text, bool error = false)
        {
            if (_toast == null) return;
            _toastVersion++;
            _toastText.Text = text;
            _toastIcon.Data = Icons.Get(error ? "warning" : "check");
            _toastIcon.Foreground = error ? ToastErrorBrush : ToastSuccessBrush;
            _toast.Visibility = Visibility.Visible;

            var fadeIn = new DoubleAnimation
            {
                To = 1,
                Duration = TimeSpan.FromMilliseconds(160),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            _toast.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            var translate = _toast.RenderTransform as TranslateTransform;
            if (translate != null)
            {
                translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation
                {
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(180),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
            }

            _toastTimer.Stop();
            _toastTimer.Interval = TimeSpan.FromMilliseconds(error ? 3300 : 2300);
            _toastTimer.Start();
        }

        private void HideToastAnimated()
        {
            _toastTimer.Stop();
            if (_toast == null) return;
            int version = _toastVersion;
            var fadeOut = new DoubleAnimation
            {
                To = 0,
                Duration = TimeSpan.FromMilliseconds(180),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += delegate
            {
                if (version != _toastVersion) return;
                _toast.Visibility = Visibility.Collapsed;
                _toast.BeginAnimation(UIElement.OpacityProperty, null);
                _toast.Opacity = 0;
                var translate = _toast.RenderTransform as TranslateTransform;
                if (translate != null)
                {
                    translate.BeginAnimation(TranslateTransform.YProperty, null);
                    translate.Y = -8;
                }
            };
            _toast.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }

        // ── Настройки ────────────────────────────────────────────────────────

        private Grid BuildSettingsOverlay()
        {
            var overlay = new Grid
            {
                Background = Theme.Brush("OverlayBackdrop"),
                Visibility = Visibility.Collapsed
            };
            overlay.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (ReferenceEquals(e.OriginalSource, overlay))
                {
                    HideSettings();
                }
            };

            _settingsCard = new Border
            {
                Width = 548,
                MaxHeight = 720,
                Background = Theme.Brush("Surface"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24),
                Effect = Ui.Shadow(40, 14, 0.35)
            };
            var cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _settingsCard.Child = cardGrid;

            // Заголовок
            var header = new Grid { Margin = new Thickness(24, 20, 14, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock title = Ui.Text("Настройки", 20, FontWeights.SemiBold, "TextPrimary");
            title.FontFamily = Ui.FontDisplay;
            title.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(title);

            _btnSettingsClose = Ui.IconButton("close", "Закрыть (Esc)", 15, 34, 1.8);
            _btnSettingsClose.Focusable = true;
            _btnSettingsClose.Click += delegate { HideSettings(); };
            Grid.SetColumn(_btnSettingsClose, 1);
            header.Children.Add(_btnSettingsClose);
            Grid.SetRow(header, 0);
            cardGrid.Children.Add(header);

            // Содержимое
            var content = new StackPanel { Margin = new Thickness(24, 4, 24, 20) };

            AddSettingsHeading(content, "Оформление");
            var themeGrid = new UniformGrid { Rows = 1, Margin = new Thickness(0, 10, 0, 0) };
            _darkCard = BuildThemeCard(true);
            _lightCard = BuildThemeCard(false);
            _darkCard.Margin = new Thickness(0, 0, 6, 0);
            _lightCard.Margin = new Thickness(6, 0, 0, 0);
            themeGrid.Children.Add(_darkCard);
            themeGrid.Children.Add(_lightCard);
            content.Children.Add(themeGrid);

            AddSettingsHeading(content, "Слайд-шоу");
            TextBlock intervalLabel = Ui.Text("Интервал смены кадров", 13, FontWeights.Normal, "TextSecondary");
            intervalLabel.Margin = new Thickness(0, 4, 0, 8);
            content.Children.Add(intervalLabel);

            var intervalBorder = new Border
            {
                Background = Theme.Brush("SegBg"),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(3),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var intervalGrid = new UniformGrid { Rows = 1 };
            _intervalButtons = new Button[SlideshowPresets.Length];
            for (int i = 0; i < SlideshowPresets.Length; i++)
            {
                int index = i;
                Button button = Ui.SegmentButton(SlideshowPresets[i].ToString(CultureInfo.InvariantCulture) + " с", 12.5);
                button.Height = 32;
                button.Focusable = true;
                button.Click += delegate { SelectSlideshowInterval(index); };
                _intervalButtons[i] = button;
                intervalGrid.Children.Add(button);
            }
            intervalBorder.Child = intervalGrid;
            content.Children.Add(intervalBorder);

            AddSettingsHeading(content, "Поведение");
            content.Children.Add(BuildSwitchRow(
                "Подтверждать удаление",
                "Спрашивать перед перемещением файла в корзину",
                out _switchConfirm));
            content.Children.Add(BuildSwitchRow(
                "Открывать сведения при первом файле",
                "Показывать панель со свойствами при запуске просмотра",
                out _switchInfo));
            _switchConfirm.Checked += delegate { OnConfirmDeleteSettingChanged(); };
            _switchConfirm.Unchecked += delegate { OnConfirmDeleteSettingChanged(); };
            _switchInfo.Checked += delegate { OnInfoOnOpenSettingChanged(); };
            _switchInfo.Unchecked += delegate { OnInfoOnOpenSettingChanged(); };

            AddSettingsHeading(content, "О программе");
            content.Children.Add(BuildAboutCard());

            AddSettingsHeading(content, "Горячие клавиши");
            AddHotkey(content, "← / →", "Предыдущий и следующий файл");
            AddHotkey(content, "Home / End", "Первый и последний файл");
            AddHotkey(content, "Пробел", "Следующий файл; в слайд-шоу — пауза");
            AddHotkey(content, "Колесо мыши", "Масштаб в точке курсора");
            AddHotkey(content, "Перетаскивание", "Перемещение увеличенного изображения");
            AddHotkey(content, "0 / 1", "Вписать в окно / реальный размер");
            AddHotkey(content, "+ / −", "Увеличить / уменьшить");
            AddHotkey(content, "R / Shift+R", "Повернуть вправо / влево");
            AddHotkey(content, "F5", "Слайд-шоу: запуск, пауза");
            AddHotkey(content, "F11", "Полноэкранный режим");
            AddHotkey(content, "Esc", "Закрыть панель или выйти из полного экрана");
            AddHotkey(content, "Ctrl+D", "Добавить или убрать из избранного");
            AddHotkey(content, "I", "Панель «Сведения»");
            AddHotkey(content, "Ctrl+C / Ctrl+Shift+C", "Копировать изображение / путь");
            AddHotkey(content, "Ctrl+O / Ctrl+Shift+O", "Открыть файл / папку");
            AddHotkey(content, "Delete", "Переместить файл в корзину");

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = content
            };
            Grid.SetRow(scroll, 1);
            cardGrid.Children.Add(scroll);

            // Нижняя панель
            var footer = new Border
            {
                BorderBrush = Theme.Brush("BorderSubtle"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 14, 20, 16)
            };
            var footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _btnSettingsReset = Ui.GhostButton("Сбросить настройки", null, 38, 12.5);
            _btnSettingsReset.Focusable = true;
            _btnSettingsReset.HorizontalAlignment = HorizontalAlignment.Left;
            _btnSettingsReset.Click += delegate { ResetSettings(); };
            footerGrid.Children.Add(_btnSettingsReset);

            _btnSettingsDone = Ui.PrimaryButton("Готово", null, 38, 13);
            _btnSettingsDone.Focusable = true;
            _btnSettingsDone.MinWidth = 108;
            _btnSettingsDone.Click += delegate { HideSettings(); };
            Grid.SetColumn(_btnSettingsDone, 1);
            footerGrid.Children.Add(_btnSettingsDone);

            footer.Child = footerGrid;
            Grid.SetRow(footer, 2);
            cardGrid.Children.Add(footer);

            overlay.Children.Add(_settingsCard);
            return overlay;
        }

        private void AddSettingsHeading(Panel parent, string text)
        {
            TextBlock heading = Ui.Text(text.ToUpperInvariant(), 11.5, FontWeights.SemiBold, "TextTertiary");
            heading.Margin = new Thickness(0, 20, 0, 0);
            parent.Children.Add(heading);
        }

        private Border BuildThemeCard(bool dark)
        {
            Color previewBg = dark ? Color.FromRgb(0x0E, 0x10, 0x15) : Color.FromRgb(0xF2, 0xF4, 0xF9);
            Color previewSide = dark ? Color.FromRgb(0x17, 0x1B, 0x24) : Color.FromRgb(0xFF, 0xFF, 0xFF);
            Color previewBorder = dark ? Color.FromRgb(0x2B, 0x33, 0x44) : Color.FromRgb(0xDF, 0xE5, 0xEF);
            Color previewViewerFrom = dark ? Color.FromRgb(0x0A, 0x0C, 0x11) : Color.FromRgb(0xEE, 0xF1, 0xF7);
            Color previewViewerTo = dark ? Color.FromRgb(0x14, 0x18, 0x25) : Color.FromRgb(0xDF, 0xE5, 0xF0);

            var card = new Border
            {
                Background = Theme.Brush("Surface"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12),
                Cursor = Cursors.Hand
            };
            var stack = new StackPanel();

            var preview = new Border
            {
                Height = 74,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(previewBg),
                BorderBrush = new SolidColorBrush(previewBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(1)
            };
            var previewGrid = new Grid { Margin = new Thickness(0) };
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            previewGrid.Children.Add(new Border
            {
                Background = new SolidColorBrush(previewSide),
                CornerRadius = new CornerRadius(8, 0, 0, 8)
            });

            var viewerArea = new Border
            {
                CornerRadius = new CornerRadius(0, 8, 8, 0),
                Background = new LinearGradientBrush(previewViewerFrom, previewViewerTo, new Point(0, 0), new Point(1, 1))
            };
            var tile = new Border
            {
                Width = 48,
                Height = 32,
                CornerRadius = new CornerRadius(7),
                Background = BrandGradient(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Ui.Shadow(10, 3, 0.3),
                Child = Ui.Icon("image", 17, 1.8, false, null)
            };
            ((IconGlyph)tile.Child).Foreground = Brushes.White;
            viewerArea.Child = tile;
            Grid.SetColumn(viewerArea, 1);
            previewGrid.Children.Add(viewerArea);
            preview.Child = previewGrid;
            stack.Children.Add(preview);

            var caption = new Grid { Margin = new Thickness(2, 10, 2, 0) };
            caption.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            caption.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            caption.Children.Add(Ui.Text(dark ? "Тёмная" : "Светлая", 12.5, FontWeights.SemiBold, "TextPrimary"));

            IconGlyph check = Ui.Icon("check", 15, 2.0, false, "Accent");
            check.Visibility = Visibility.Collapsed;
            Grid.SetColumn(check, 1);
            caption.Children.Add(check);
            stack.Children.Add(caption);

            card.Child = stack;
            card.MouseLeftButtonUp += delegate { SelectTheme(dark); };
            if (dark) _darkCheck = check; else _lightCheck = check;
            return card;
        }

        private static LinearGradientBrush BrandGradient()
        {
            var gradient = new LinearGradientBrush(
                Color.FromRgb(0x6C, 0x8B, 0xFF), Color.FromRgb(0xA6, 0x6B, 0xFF),
                new Point(0, 0), new Point(1, 1));
            gradient.Freeze();
            return gradient;
        }

        private void SelectTheme(bool dark)
        {
            if (_settings.DarkTheme == dark) return;
            _settings.DarkTheme = dark;
            _settings.Save();
            Theme.Apply(dark, true);
            UpdateThemeCards();
        }

        private void UpdateThemeCards()
        {
            if (_darkCard == null || _lightCard == null) return;
            _darkCard.BorderBrush = Theme.Brush(_settings.DarkTheme ? "Accent" : "Border");
            _lightCard.BorderBrush = Theme.Brush(_settings.DarkTheme ? "Border" : "Accent");
            _darkCheck.Visibility = _settings.DarkTheme ? Visibility.Visible : Visibility.Collapsed;
            _lightCheck.Visibility = _settings.DarkTheme ? Visibility.Collapsed : Visibility.Visible;
        }

        private Grid BuildSwitchRow(string title, string description, out CheckBox toggle)
        {
            var row = new Grid { Margin = new Thickness(0, 10, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var texts = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            texts.Children.Add(Ui.Text(title, 13, FontWeights.SemiBold, "TextPrimary"));
            TextBlock desc = Ui.Text(description, 12, FontWeights.Normal, "TextSecondary");
            desc.Margin = new Thickness(0, 2, 0, 0);
            desc.TextWrapping = TextWrapping.Wrap;
            texts.Children.Add(desc);
            row.Children.Add(texts);

            toggle = Ui.Switch();
            toggle.VerticalAlignment = VerticalAlignment.Center;
            toggle.Focusable = true;
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);
            return row;
        }

        private Border BuildAboutCard()
        {
            var card = new Border
            {
                Background = Theme.Brush("SurfaceHover"),
                BorderBrush = Theme.Brush("BorderSubtle"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 10, 0, 0)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var logo = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(12),
                Background = BrandGradient(),
                VerticalAlignment = VerticalAlignment.Top,
                Child = Ui.Icon("image", 23, 1.9, false, null)
            };
            ((IconGlyph)logo.Child).Foreground = Brushes.White;
            grid.Children.Add(logo);

            var texts = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            texts.Children.Add(Ui.Text("Кадр 1.0", 13.5, FontWeights.SemiBold, "TextPrimary"));
            TextBlock description = Ui.Text(
                "Бесплатный просмотрщик изображений для Windows. Без рекламы, телеметрии и сетевых запросов. Лицензия MIT.",
                12, FontWeights.Normal, "TextSecondary");
            description.TextWrapping = TextWrapping.Wrap;
            description.LineHeight = 18;
            description.Margin = new Thickness(0, 3, 0, 0);
            texts.Children.Add(description);
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            card.Child = grid;
            return card;
        }

        private void AddHotkey(Panel parent, string keys, string description)
        {
            var row = new Grid { Margin = new Thickness(0, 7, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(172) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var keysBorder = new Border
            {
                Background = Theme.Brush("BadgeBg"),
                BorderBrush = Theme.Brush("BorderSubtle"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 3, 8, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            keysBorder.Child = Ui.Text(keys, 11.5, FontWeights.SemiBold, "TextPrimary");
            row.Children.Add(keysBorder);

            TextBlock desc = Ui.Text(description, 12.5, FontWeights.Normal, "TextSecondary");
            desc.TextWrapping = TextWrapping.Wrap;
            desc.VerticalAlignment = VerticalAlignment.Center;
            desc.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(desc, 1);
            row.Children.Add(desc);

            parent.Children.Add(row);
        }

        private void ShowSettings()
        {
            if (_overlayLayer == null) return;
            _pendingDelete = null;
            _confirmOverlay.Visibility = Visibility.Collapsed;
            UpdateSettingsUiFromModel();
            _settingsOverlay.Visibility = Visibility.Visible;
            _overlayLayer.Visibility = Visibility.Visible;
            if (_settingsCard != null)
            {
                _settingsCard.MaxHeight = Math.Max(420, Math.Min(740, ActualHeight - 70));
            }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_btnSettingsDone != null) _btnSettingsDone.Focus();
            }), DispatcherPriority.Input);
        }

        private void HideSettings()
        {
            if (_settingsOverlay == null || _settingsOverlay.Visibility != Visibility.Visible) return;
            _settings.Save();
            _settingsOverlay.Visibility = Visibility.Collapsed;
            if (_confirmOverlay == null || _confirmOverlay.Visibility != Visibility.Visible)
            {
                _overlayLayer.Visibility = Visibility.Collapsed;
            }
            FocusViewer();
        }

        private void UpdateSettingsUiFromModel()
        {
            _settingsUiLoading = true;
            if (_switchConfirm != null) _switchConfirm.IsChecked = _settings.ConfirmDelete;
            if (_switchInfo != null) _switchInfo.IsChecked = _settings.InfoOnOpen;
            UpdateIntervalButtons();
            UpdateThemeCards();
            _settingsUiLoading = false;
        }

        private void UpdateIntervalButtons()
        {
            if (_intervalButtons == null) return;
            int selected = 0;
            for (int i = 0; i < SlideshowPresets.Length; i++)
            {
                if (SlideshowPresets[i] == _settings.SlideshowSeconds)
                {
                    selected = i;
                    break;
                }
            }
            Ui.SetSegmentSelection(_intervalButtons, selected);
        }

        private void SelectSlideshowInterval(int index)
        {
            if (index < 0 || index >= SlideshowPresets.Length) return;
            _settings.SlideshowSeconds = SlideshowPresets[index];
            _settings.Save();
            UpdateIntervalButtons();
            ApplySlideshowInterval();
        }

        private void OnConfirmDeleteSettingChanged()
        {
            if (_settingsUiLoading || _switchConfirm == null) return;
            _settings.ConfirmDelete = _switchConfirm.IsChecked == true;
            _settings.Save();
        }

        private void OnInfoOnOpenSettingChanged()
        {
            if (_settingsUiLoading || _switchInfo == null) return;
            _settings.InfoOnOpen = _switchInfo.IsChecked == true;
            _settings.Save();
            if (_settings.InfoOnOpen && !_infoVisible && _selected != null && !_isFullscreen)
            {
                _autoInfoApplied = true;
                SetInfoVisible(true, true);
            }
        }

        private void ResetSettings()
        {
            _settings.ResetPreferences();
            _settings.Save();
            Theme.Apply(_settings.DarkTheme, true);
            UpdateSettingsUiFromModel();
            if (_tab == SourceTab.Folder && _folderAll.Count > 0)
            {
                string currentPath = _selected != null ? _selected.Path : null;
                ImageLoader.SortFolderItems(_folderAll, _settings.SortMode);
                _sourceItems = new List<ImageItem>(_folderAll);
                string query = (_searchText ?? string.Empty).Trim();
                _selected = null;
                ApplyFilter(currentPath, false);
                UpdateTabUi();
            }
            ShowToast("Настройки сброшены");
        }

        // ── Подтверждение удаления ───────────────────────────────────────────

        private Grid BuildConfirmOverlay()
        {
            var overlay = new Grid
            {
                Background = Theme.Brush("OverlayBackdrop"),
                Visibility = Visibility.Collapsed
            };
            overlay.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (ReferenceEquals(e.OriginalSource, overlay))
                {
                    HideConfirm();
                }
            };

            var card = new Border
            {
                Width = 440,
                Background = Theme.Brush("Surface"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(28, 26, 28, 24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Ui.Shadow(40, 14, 0.35)
            };
            var panel = new StackPanel();

            var iconCircle = new Border
            {
                Width = 52,
                Height = 52,
                CornerRadius = new CornerRadius(26),
                Background = Theme.Brush("DangerSoft"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = Ui.Icon("trash", 24, 1.8, false, "Danger")
            };
            panel.Children.Add(iconCircle);

            TextBlock title = Ui.Text("Удалить файл?", 20, FontWeights.SemiBold, "TextPrimary");
            title.FontFamily = Ui.FontDisplay;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 16, 0, 0);
            panel.Children.Add(title);

            _confirmFileName = Ui.Text(string.Empty, 13.5, FontWeights.SemiBold, "TextPrimary");
            _confirmFileName.HorizontalAlignment = HorizontalAlignment.Center;
            _confirmFileName.TextAlignment = TextAlignment.Center;
            _confirmFileName.TextWrapping = TextWrapping.Wrap;
            _confirmFileName.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(_confirmFileName);

            TextBlock description = Ui.Text(
                "Файл будет перемещён в корзину. При необходимости его можно восстановить.",
                13, FontWeights.Normal, "TextSecondary");
            description.HorizontalAlignment = HorizontalAlignment.Center;
            description.TextAlignment = TextAlignment.Center;
            description.TextWrapping = TextWrapping.Wrap;
            description.LineHeight = 19;
            description.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(description);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 22, 0, 0)
            };
            _btnConfirmCancel = Ui.SecondaryButton("Отмена", null, 40, 13);
            _btnConfirmCancel.Focusable = true;
            _btnConfirmCancel.MinWidth = 108;
            _btnConfirmCancel.Click += delegate { HideConfirm(); };
            buttons.Children.Add(_btnConfirmCancel);

            _btnConfirmDelete = Ui.DangerButton("В корзину", "trash", 40, 13);
            _btnConfirmDelete.Focusable = true;
            _btnConfirmDelete.Margin = new Thickness(10, 0, 0, 0);
            _btnConfirmDelete.Click += delegate { ConfirmDelete(); };
            buttons.Children.Add(_btnConfirmDelete);
            panel.Children.Add(buttons);

            card.Child = panel;
            overlay.Children.Add(card);
            return overlay;
        }

        private void ShowConfirmDelete(ImageItem item)
        {
            if (item == null) return;
            _pendingDelete = item;
            _confirmFileName.Text = "«" + item.FileName + "»";
            _settingsOverlay.Visibility = Visibility.Collapsed;
            _confirmOverlay.Visibility = Visibility.Visible;
            _overlayLayer.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_btnConfirmCancel != null) _btnConfirmCancel.Focus();
            }), DispatcherPriority.Input);
        }

        private void HideConfirm()
        {
            if (_confirmOverlay == null || _confirmOverlay.Visibility != Visibility.Visible) return;
            _confirmOverlay.Visibility = Visibility.Collapsed;
            _pendingDelete = null;
            if (_settingsOverlay == null || _settingsOverlay.Visibility != Visibility.Visible)
            {
                _overlayLayer.Visibility = Visibility.Collapsed;
            }
            FocusViewer();
        }

        private void ConfirmDelete()
        {
            ImageItem item = _pendingDelete;
            _confirmOverlay.Visibility = Visibility.Collapsed;
            _pendingDelete = null;
            _overlayLayer.Visibility = Visibility.Collapsed;
            FocusViewer();
            if (item != null)
            {
                DeleteItem(item);
            }
        }

        // ── Перетаскивание файлов ────────────────────────────────────────────

        private Grid BuildDropOverlay()
        {
            var overlay = new Grid
            {
                Background = Theme.Brush("DropOverlayBg"),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };

            var frame = new Border
            {
                BorderBrush = Theme.Brush("Accent"),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(26),
                Padding = new Thickness(52, 38, 52, 38),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent
            };
            var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            var iconCircle = new Border
            {
                Width = 76,
                Height = 76,
                CornerRadius = new CornerRadius(38),
                Background = Theme.Brush("AccentSoft"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = Ui.Icon("download", 34, 1.8, false, "Accent")
            };
            panel.Children.Add(iconCircle);

            TextBlock title = Ui.Text("Отпустите, чтобы открыть", 22, FontWeights.SemiBold, "TextPrimary");
            title.FontFamily = Ui.FontDisplay;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 18, 0, 0);
            panel.Children.Add(title);

            TextBlock subtitle = Ui.Text("Изображения или папка с изображениями", 13, FontWeights.Normal, "TextSecondary");
            subtitle.HorizontalAlignment = HorizontalAlignment.Center;
            subtitle.Margin = new Thickness(0, 6, 0, 0);
            panel.Children.Add(subtitle);

            frame.Child = panel;
            overlay.Children.Add(frame);
            return overlay;
        }

        private static bool HasFileDrop(DragEventArgs e)
        {
            return e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
        }

        private void OnWindowDragEnter(object sender, DragEventArgs e)
        {
            if (!HasFileDrop(e)) return;
            _dropOverlay.Visibility = Visibility.Visible;
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }

        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            if (!HasFileDrop(e)) return;
            if (_dropOverlay.Visibility != Visibility.Visible)
            {
                _dropOverlay.Visibility = Visibility.Visible;
            }
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }

        private void OnWindowDragLeave(object sender, DragEventArgs e)
        {
            if (_dropOverlay == null) return;
            Point position = e.GetPosition(this);
            if (position.X <= 0 || position.Y <= 0 || position.X >= ActualWidth || position.Y >= ActualHeight)
            {
                _dropOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            _dropOverlay.Visibility = Visibility.Collapsed;
            if (!HasFileDrop(e)) return;
            e.Handled = true;

            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            string folder = null;
            string imageFile = null;
            foreach (string candidate in files)
            {
                try
                {
                    if (Directory.Exists(candidate))
                    {
                        folder = candidate;
                        break;
                    }
                }
                catch
                {
                }
            }
            if (folder == null)
            {
                foreach (string candidate in files)
                {
                    try
                    {
                        if (File.Exists(candidate) && Utils.IsSupportedFile(candidate))
                        {
                            imageFile = candidate;
                            break;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            if (folder != null)
            {
                OpenFolder(folder);
            }
            else if (imageFile != null)
            {
                OpenPath(imageFile, true);
            }
            else
            {
                ShowToast("Среди перетащенных файлов нет поддерживаемых изображений", true);
            }
        }

        // ── Контекстное меню ─────────────────────────────────────────────────

        private void RefreshContextMenuFavoriteState()
        {
            if (_viewerContextMenu == null || _selected == null) return;
            bool favorite = _settings.IsFavorite(_selected.Path);
            foreach (object item in _viewerContextMenu.Items)
            {
                var menuItem = item as MenuItem;
                if (menuItem != null && (menuItem.Tag as string) == "favorite")
                {
                    menuItem.Header = favorite ? "Убрать из избранного" : "Добавить в избранное";
                }
            }
        }
    }
}
