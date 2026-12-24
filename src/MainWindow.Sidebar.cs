using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Kadr
{
    public sealed partial class MainWindow
    {
        private ListBox _list;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private Button _btnClearSearch;
        private Border _searchBorder;
        private Button _btnOpenFile;
        private Button _btnOpenFolder;
        private Button _btnSort;
        private Button _btnCloseDetails;
        private Button[] _tabButtons;
        private TextBlock _countLabel;
        private TextBlock _listEmptyText;
        private DispatcherTimer _searchTimer;

        // ── Построение боковой панели ────────────────────────────────────────

        private Border BuildSidebar()
        {
            var sidebar = new Border
            {
                Background = Theme.Brush("SidebarBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(0, 0, 1, 0)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sidebar.Child = grid;

            // Верхняя часть: заголовок, кнопки, вкладки, поиск
            var top = new StackPanel { Margin = new Thickness(16, 16, 16, 10) };

            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock title = Ui.Text("Библиотека", 19, FontWeights.SemiBold, "TextPrimary");
            title.FontFamily = Ui.FontDisplay;
            title.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(title);
            var countPill = new Border
            {
                Background = Theme.Brush("SurfaceActive"),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 3, 9, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            _countLabel = Ui.Text("0 файлов", 11.5, FontWeights.SemiBold, "TextSecondary");
            countPill.Child = _countLabel;
            Grid.SetColumn(countPill, 1);
            header.Children.Add(countPill);

            Button collapseButton = Ui.IconButton("panel-left", "Свернуть панель (Ctrl+B)", 17, 30, 1.8);
            collapseButton.Margin = new Thickness(6, 0, 0, 0);
            collapseButton.VerticalAlignment = VerticalAlignment.Center;
            collapseButton.Click += delegate { ToggleSidebar(); };
            Grid.SetColumn(collapseButton, 2);
            header.Children.Add(collapseButton);
            top.Children.Add(header);

            // Кнопки открытия
            var actions = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _btnOpenFile = Ui.PrimaryButton("Открыть файл", "image", 38, 13);
            _btnOpenFile.Margin = new Thickness(0, 0, 8, 0);
            _btnOpenFile.Click += delegate { OpenFileDialog(); };
            Ui.Tip(_btnOpenFile, "Открыть изображение (Ctrl+O)");
            actions.Children.Add(_btnOpenFile);

            _btnOpenFolder = Ui.SecondaryButton("Папка", "folder", 38, 13);
            _btnOpenFolder.Padding = new Thickness(12, 0, 12, 0);
            _btnOpenFolder.Click += delegate { OpenFolderFromDialog(); };
            Grid.SetColumn(_btnOpenFolder, 1);
            Ui.Tip(_btnOpenFolder, "Открыть папку с изображениями (Ctrl+Shift+O)");
            actions.Children.Add(_btnOpenFolder);
            top.Children.Add(actions);

            // Вкладки-источники
            var tabsBorder = new Border
            {
                Background = Theme.Brush("SegBg"),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 14, 0, 0)
            };
            var tabsGrid = new UniformGrid { Rows = 1 };
            _tabButtons = new Button[3];
            string[] tabTitles = { "Папка", "Избранное", "Недавние" };
            string[] tabTips = { "Файлы текущей папки", "Избранные изображения", "Недавно открытые файлы" };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                SourceTab tab = (SourceTab)i;
                Button button = Ui.SegmentButton(tabTitles[i], 12.5);
                button.Height = 32;
                button.Click += delegate { SwitchTab(tab); };
                Ui.Tip(button, tabTips[i]);
                _tabButtons[i] = button;
                tabsGrid.Children.Add(button);
            }
            tabsBorder.Child = tabsGrid;
            top.Children.Add(tabsBorder);

            // Поиск и сортировка
            var searchRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _searchBorder = new Border
            {
                Height = 36,
                CornerRadius = new CornerRadius(10),
                Background = Theme.Brush("InputBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1)
            };
            _searchBorder.PreviewMouseLeftButtonDown += delegate
            {
                if (_searchBox != null) _searchBox.Focus();
            };
            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            IconGlyph searchIcon = Ui.Icon("search", 15, 1.8, false, "TextTertiary");
            searchIcon.Margin = new Thickness(10, 0, 6, 0);
            searchGrid.Children.Add(searchIcon);

            _searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Theme.Brush("TextPrimary"),
                CaretBrush = Theme.Brush("Accent"),
                SelectionBrush = Theme.Brush("Accent"),
                FontSize = 13,
                FontFamily = Ui.FontText,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0),
                Margin = new Thickness(0),
                MaxLength = 120,
                FocusVisualStyle = null
            };
            _searchBox.TextChanged += OnSearchTextChanged;
            _searchBox.GotKeyboardFocus += delegate { _searchBorder.BorderBrush = Theme.Brush("Accent"); };
            _searchBox.LostKeyboardFocus += delegate { _searchBorder.BorderBrush = Theme.Brush("Border"); };
            Grid.SetColumn(_searchBox, 1);
            searchGrid.Children.Add(_searchBox);

            _searchPlaceholder = Ui.Text("Поиск по имени…", 13, FontWeights.Normal, "TextTertiary");
            _searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            _searchPlaceholder.Margin = new Thickness(2, 0, 0, 0);
            _searchPlaceholder.IsHitTestVisible = false;
            Grid.SetColumn(_searchPlaceholder, 1);
            searchGrid.Children.Add(_searchPlaceholder);

            _btnClearSearch = Ui.IconButton("close", "Очистить поиск", 12, 26, 1.8);
            _btnClearSearch.Visibility = Visibility.Collapsed;
            _btnClearSearch.Margin = new Thickness(0, 0, 4, 0);
            _btnClearSearch.Click += delegate
            {
                _searchBox.Text = string.Empty;
                _searchBox.Focus();
            };
            Grid.SetColumn(_btnClearSearch, 2);
            searchGrid.Children.Add(_btnClearSearch);

            _searchBorder.Child = searchGrid;
            searchRow.Children.Add(_searchBorder);

            _btnSort = Ui.IconButton("sort", "Сортировка", 17, 36, 1.8);
            _btnSort.Margin = new Thickness(8, 0, 0, 0);
            _btnSort.Click += delegate { ShowSortMenu(); };
            Grid.SetColumn(_btnSort, 1);
            searchRow.Children.Add(_btnSort);
            top.Children.Add(searchRow);

            Grid.SetRow(top, 0);
            grid.Children.Add(top);

            // Список файлов
            var listHost = new Grid();
            _list = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 2),
                SelectionMode = SelectionMode.Single,
                FocusVisualStyle = null,
                ItemContainerStyle = BuildImageItemContainerStyle(),
                ItemTemplate = BuildImageItemTemplate()
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_list, ScrollBarVisibility.Auto);
            VirtualizingPanel.SetIsVirtualizing(_list, true);
            VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(_list, true);
            _list.SelectionChanged += OnListSelectionChanged;
            _list.PreviewMouseLeftButtonDown += OnListPreviewMouseLeftButtonDown;
            listHost.Children.Add(_list);

            _listEmptyText = Ui.Text(string.Empty, 12.5, FontWeights.Normal, "TextTertiary");
            _listEmptyText.TextWrapping = TextWrapping.Wrap;
            _listEmptyText.TextAlignment = TextAlignment.Center;
            _listEmptyText.HorizontalAlignment = HorizontalAlignment.Center;
            _listEmptyText.VerticalAlignment = VerticalAlignment.Center;
            _listEmptyText.Margin = new Thickness(26, 20, 26, 40);
            _listEmptyText.IsHitTestVisible = false;
            _listEmptyText.Visibility = Visibility.Collapsed;
            listHost.Children.Add(_listEmptyText);

            Grid.SetRow(listHost, 1);
            grid.Children.Add(listHost);

            // Нижняя подсказка
            var footer = new Border
            {
                BorderBrush = Theme.Brush("BorderSubtle"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(12, 9, 12, 10)
            };
            var footerPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            IconGlyph dropIcon = Ui.Icon("folder-open", 14, 1.7, false, "TextTertiary");
            dropIcon.Margin = new Thickness(0, 0, 6, 0);
            footerPanel.Children.Add(dropIcon);
            footerPanel.Children.Add(Ui.Text("Перетащите файлы или папку в окно", 11.5, FontWeights.Normal, "TextTertiary"));
            footer.Child = footerPanel;
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);

            return sidebar;
        }

        // ── Сворачивание боковой панели ──────────────────────────────────────

        private void ToggleSidebar()
        {
            if (_isFullscreen) return;
            _sidebarCollapsed = !_sidebarCollapsed;
            _settings.SidebarCollapsed = _sidebarCollapsed;
            _settings.Save();
            ApplySidebarState();
            if (_sidebarCollapsed)
            {
                Keyboard.ClearFocus();
                FocusViewer();
                ShowToast("Боковая панель свёрнута · Ctrl+B — показать");
            }
        }

        private void ApplySidebarState()
        {
            bool showSidebar = !_sidebarCollapsed && !_isFullscreen;
            if (_sidebar != null) _sidebar.Visibility = showSidebar ? Visibility.Visible : Visibility.Collapsed;
            if (_sidebarCol != null) _sidebarCol.Width = new GridLength(showSidebar ? 284 : 0);
            if (_sidebarExpandHost != null) _sidebarExpandHost.Visibility = (_sidebarCollapsed && !_isFullscreen) ? Visibility.Visible : Visibility.Collapsed;
        }

        private Style BuildImageItemContainerStyle()
        {
            var border = new FrameworkElementFactory(typeof(Border), "Bd");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            border.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 1, 2, 1));
            border.SetValue(Border.SnapsToDevicePixelsProperty, true);

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.ContentTemplateProperty, new Binding("ContentTemplate") { RelativeSource = RelativeSource.TemplatedParent });
            border.AppendChild(presenter);

            var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border };
            template.Seal();

            var style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(UIElement.FocusableProperty, false));

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("SurfaceHover")));
            style.Triggers.Add(hover);

            var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("SelectionBg")));
            style.Triggers.Add(selected);

            var selectedHover = new MultiTrigger();
            selectedHover.Conditions.Add(new Condition(ListBoxItem.IsSelectedProperty, true));
            selectedHover.Conditions.Add(new Condition(UIElement.IsMouseOverProperty, true));
            selectedHover.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("SelectionHover")));
            style.Triggers.Add(selectedHover);

            style.Seal();
            return style;
        }

        private DataTemplate BuildImageItemTemplate()
        {
            var root = new FrameworkElementFactory(typeof(Border));
            root.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 5, 8, 5));
            root.SetValue(FrameworkElement.MinHeightProperty, 44.0);
            root.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            root.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler(OnImageRowLoaded));

            var dock = new FrameworkElementFactory(typeof(DockPanel));
            dock.SetValue(DockPanel.LastChildFillProperty, true);

            var thumb = new FrameworkElementFactory(typeof(Border));
            thumb.SetValue(DockPanel.DockProperty, Dock.Left);
            thumb.SetValue(FrameworkElement.WidthProperty, 46.0);
            thumb.SetValue(FrameworkElement.HeightProperty, 46.0);
            thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            thumb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            thumb.SetBinding(Border.BackgroundProperty, new Binding("ThumbnailBrush"));
            thumb.SetValue(Border.SnapsToDevicePixelsProperty, true);

            var placeholder = new FrameworkElementFactory(typeof(TextBlock));
            placeholder.SetBinding(TextBlock.TextProperty, new Binding("FormatName"));
            placeholder.SetBinding(UIElement.VisibilityProperty, new Binding("PlaceholderVisibility"));
            placeholder.SetValue(TextBlock.FontSizeProperty, 10.0);
            placeholder.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            placeholder.SetValue(TextBlock.ForegroundProperty, Theme.Brush("TextTertiary"));
            placeholder.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            placeholder.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.AppendChild(placeholder);
            dock.AppendChild(thumb);

            var texts = new FrameworkElementFactory(typeof(StackPanel));
            texts.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new Binding("FileName"));
            name.SetValue(TextBlock.FontSizeProperty, 13.0);
            name.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            name.SetValue(TextBlock.ForegroundProperty, Theme.Brush("TextPrimary"));
            name.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            name.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            texts.AppendChild(name);

            var subtitle = new FrameworkElementFactory(typeof(TextBlock));
            subtitle.SetBinding(TextBlock.TextProperty, new Binding("Subtitle"));
            subtitle.SetValue(TextBlock.FontSizeProperty, 11.5);
            subtitle.SetValue(TextBlock.ForegroundProperty, Theme.Brush("TextSecondary"));
            subtitle.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            subtitle.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
            subtitle.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            texts.AppendChild(subtitle);

            dock.AppendChild(texts);
            root.AppendChild(dock);

            var template = new DataTemplate(typeof(ImageItem)) { VisualTree = root };
            template.Seal();
            return template;
        }

        private void OnImageRowLoaded(object sender, RoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            if (element == null) return;
            EnsureThumbnail(element.DataContext as ImageItem);
        }

        private void EnsureThumbnail(ImageItem item)
        {
            if (item == null || item.ThumbState != 0) return;
            item.ThumbState = 1;
            string path = item.Path;
            Task.Run(delegate
            {
                return ImageLoader.LoadThumbnail(path, 160);
            }).ContinueWith(delegate(Task<BitmapSource> task)
            {
                if (task.IsFaulted || task.IsCanceled || task.Result == null) return;
                BitmapSource bitmap = task.Result;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        var brush = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
                        brush.Freeze();
                        item.ThumbnailBrush = brush;
                        item.PlaceholderVisibility = Visibility.Collapsed;
                        item.ThumbState = 2;
                    }
                    catch
                    {
                        item.ThumbState = 1;
                    }
                }), DispatcherPriority.Background);
            });
        }

        // ── Вкладки и источники ──────────────────────────────────────────────

        private void SwitchTab(SourceTab tab)
        {
            if (_tab == tab) return;
            _tab = tab;
            ClearSearchInternal();
            CancelSearchTimer();
            RebuildSourceItems();
            UpdateTabUi();
            ApplyFilter(null, _tab == SourceTab.Folder);
            if (_selected == null)
            {
                UpdateEmptyStateForTab();
            }
            FocusViewer();
        }

        private void RebuildSourceItems()
        {
            if (_tab == SourceTab.Folder)
            {
                _sourceItems = new List<ImageItem>(_folderAll);
            }
            else if (_tab == SourceTab.Favorites)
            {
                _favoritesAll = BuildItemsFromPaths(_settings.Favorites);
                _sourceItems = new List<ImageItem>(_favoritesAll);
            }
            else
            {
                _recentsAll = BuildItemsFromPaths(_settings.Recents);
                _sourceItems = new List<ImageItem>(_recentsAll);
            }
        }

        private static List<ImageItem> BuildItemsFromPaths(List<string> paths)
        {
            var result = new List<ImageItem>();
            foreach (string path in paths)
            {
                try
                {
                    if (string.IsNullOrEmpty(path) || !File.Exists(path) || !Utils.IsSupportedFile(path))
                    {
                        continue;
                    }
                    var info = new FileInfo(path);
                    result.Add(new ImageItem(info.FullName, Utils.GetFormatName(info.FullName), info.Length));
                }
                catch
                {
                    // Пропускаем недоступные файлы.
                }
            }
            return result;
        }

        private void UpdateTabUi()
        {
            if (_tabButtons == null) return;
            Ui.SetSegmentSelection(_tabButtons, (int)_tab);
            if (_btnSort != null)
            {
                _btnSort.IsEnabled = _tab == SourceTab.Folder;
            }
            UpdateCounts();
            UpdateListEmptyText();
        }

        private void UpdateCounts()
        {
            if (_countLabel == null) return;
            _countLabel.Text = Utils.FilesCount(_viewItems != null ? _viewItems.Count : 0);
        }

        private void UpdateListEmptyText()
        {
            if (_listEmptyText == null) return;
            string text = string.Empty;
            if (_viewItems.Count == 0)
            {
                if (!string.IsNullOrEmpty(_searchText.Trim()))
                {
                    text = "Ничего не найдено. Попробуйте изменить запрос.";
                }
                else if (_tab == SourceTab.Folder)
                {
                    text = string.IsNullOrEmpty(_folderPath)
                        ? "Откройте папку или файл,\nчтобы начать просмотр."
                        : "В этой папке нет изображений\nв поддерживаемых форматах.";
                }
                else if (_tab == SourceTab.Favorites)
                {
                    text = "В избранном пока пусто.\nНажмите Ctrl+D на изображении,\nчтобы добавить его сюда.";
                }
                else
                {
                    text = "Здесь появятся недавно\nоткрытые изображения.";
                }
            }
            _listEmptyText.Text = text;
            _listEmptyText.Visibility = _viewItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ── Поиск ────────────────────────────────────────────────────────────

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            bool hasText = _searchBox != null && _searchBox.Text.Length > 0;
            if (_searchPlaceholder != null)
            {
                _searchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            }
            if (_btnClearSearch != null)
            {
                _btnClearSearch.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_suppressFilter) return;

            if (_searchTimer == null)
            {
                _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
                _searchTimer.Tick += delegate
                {
                    _searchTimer.Stop();
                    if (_suppressFilter) return;
                    _searchText = _searchBox.Text ?? string.Empty;
                    ApplyFilter(null, false);
                    UpdateCounts();
                    UpdateListEmptyText();
                    if (_selected == null)
                    {
                        UpdateEmptyStateForTab();
                    }
                };
            }
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void CancelSearchTimer()
        {
            if (_searchTimer != null)
            {
                _searchTimer.Stop();
            }
        }

        private void ClearSearchInternal()
        {
            _suppressFilter = true;
            _searchText = string.Empty;
            if (_searchBox != null)
            {
                _searchBox.Text = string.Empty;
            }
            if (_searchPlaceholder != null) _searchPlaceholder.Visibility = Visibility.Visible;
            if (_btnClearSearch != null) _btnClearSearch.Visibility = Visibility.Collapsed;
            _suppressFilter = false;
        }

        // ── Фильтрация и выбор ───────────────────────────────────────────────

        private void ApplyFilter(string preferredPath, bool addRecentOnChange)
        {
            string query = (_searchText ?? string.Empty).Trim();
            var filtered = new List<ImageItem>();
            for (int i = 0; i < _sourceItems.Count; i++)
            {
                ImageItem item = _sourceItems[i];
                if (query.Length == 0 || item.FileName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                {
                    filtered.Add(item);
                }
            }
            _viewItems = filtered;

            ImageItem target = null;
            if (!string.IsNullOrEmpty(preferredPath))
            {
                target = FindByPath(_viewItems, preferredPath);
            }
            if (target == null && _selected != null)
            {
                target = FindByPath(_viewItems, _selected.Path);
            }
            if (target == null && _viewItems.Count > 0)
            {
                target = _viewItems[0];
            }

            ResetListItemsSource();
            UpdateCounts();
            UpdateListEmptyText();

            if (target == null)
            {
                _selected = null;
                SelectItem(null, false, false);
                return;
            }

            bool addRecent = addRecentOnChange && (_selected == null || !PathEquals(_selected.Path, target.Path));
            SelectItem(target, addRecent, false);
        }

        private void ResetListItemsSource()
        {
            _suppressSelectionChanged = true;
            _list.ItemsSource = null;
            _list.ItemsSource = _viewItems;
            _suppressSelectionChanged = false;
        }

        private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressSelectionChanged) return;
            var item = _list.SelectedItem as ImageItem;
            if (item == null) return;
            if (_selected != null && PathEquals(_selected.Path, item.Path) && !_loadFailed && _loaded != null)
            {
                return;
            }
            SelectItem(item, _tab == SourceTab.Folder, false);
        }

        private void OnListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            var source = e.OriginalSource as DependencyObject;
            if (source == null) return;
            ListBoxItem container = ItemsControl.ContainerFromElement(_list, source) as ListBoxItem;
            if (container == null) return;
            var item = container.DataContext as ImageItem;
            if (item == null) return;

            // ListBoxItem в этой панели не фокусируется (Focusable=false), поэтому
            // штатный механизм ListBox не выбирает строку по клику — делаем это сами.
            if (_selected != null && PathEquals(_selected.Path, item.Path) && !_loadFailed && _loaded != null)
            {
                e.Handled = true;
                return;
            }
            SelectItem(item, _tab == SourceTab.Folder, false);
            e.Handled = true;
        }

        private void SelectItem(ImageItem item, bool addRecent, bool forceReload)
        {
            bool same = item != null && _selected != null && PathEquals(item.Path, _selected.Path);
            _selected = item;

            _suppressSelectionChanged = true;
            if (item == null)
            {
                _list.SelectedItem = null;
            }
            else
            {
                _list.SelectedItem = item;
                ImageItem scrollTarget = item;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_selected == scrollTarget && _viewItems.Contains(scrollTarget))
                    {
                        _list.ScrollIntoView(scrollTarget);
                    }
                }), DispatcherPriority.Background);
            }
            _suppressSelectionChanged = false;

            if (item == null)
            {
                StopGif();
                CancelPendingLoad();
                _loaded = null;
                _loadFailed = false;
                _imageView.Source = null;
                _imageView.Visibility = Visibility.Collapsed;
                if (_loadingPill != null) _loadingPill.Visibility = Visibility.Collapsed;
                UpdateEmptyStateForTab();
                UpdateAllUi();
                return;
            }

            HideEmptyAndError();
            UpdateAllUi();

            bool alreadyHandled = same && !forceReload && (_loaded != null || _loadFailed || _loadingInProgress);
            if (alreadyHandled)
            {
                return;
            }
            LoadCurrentAsync(item, addRecent);
        }

        // ── Избранное ────────────────────────────────────────────────────────

        private void ToggleFavorite()
        {
            if (_selected == null)
            {
                return;
            }
            string path = _selected.Path;
            bool nowFavorite = _settings.ToggleFavorite(path);
            _settings.Save();
            UpdateFavoriteButton();
            RefreshContextMenuFavoriteState();
            ShowToast(nowFavorite ? "Добавлено в избранное" : "Удалено из избранного");

            if (_tab == SourceTab.Favorites)
            {
                int oldIndex = IndexOfPath(_viewItems, path);
                string preferred = null;
                for (int i = oldIndex; i < _viewItems.Count; i++)
                {
                    if (!PathEquals(_viewItems[i].Path, path) && AppSettings.ContainsPath(_settings.Favorites, _viewItems[i].Path))
                    {
                        preferred = _viewItems[i].Path;
                        break;
                    }
                }
                if (preferred == null)
                {
                    for (int i = oldIndex - 1; i >= 0; i--)
                    {
                        if (!PathEquals(_viewItems[i].Path, path) && AppSettings.ContainsPath(_settings.Favorites, _viewItems[i].Path))
                        {
                            preferred = _viewItems[i].Path;
                            break;
                        }
                    }
                }
                RebuildSourceItems();
                UpdateTabUi();
                _selected = null;
                _loaded = null;
                ApplyFilter(preferred, false);
                if (_selected == null)
                {
                    UpdateEmptyStateForTab();
                }
            }
        }

        // ── Сортировка ───────────────────────────────────────────────────────

        private void ShowSortMenu()
        {
            if (_tab != SourceTab.Folder) return;
            ContextMenu menu = Ui.CreateContextMenu();
            AddSortMenuItem(menu, "name", "По имени", "А–Я");
            AddSortMenuItem(menu, "date", "По дате изменения", "Сначала новые");
            AddSortMenuItem(menu, "size", "По размеру", "Сначала большие");
            menu.PlacementTarget = _btnSort;
            menu.Placement = PlacementMode.Bottom;
            menu.HorizontalOffset = -172;
            menu.VerticalOffset = 4;
            menu.IsOpen = true;
        }

        private void AddSortMenuItem(ContextMenu menu, string mode, string title, string hint)
        {
            bool active = _settings.SortMode == mode;
            string header = (active ? "✓  " : "     ") + title;
            MenuItem item = Ui.AddMenuItem(menu, header, hint, null);
            item.Click += delegate
            {
                SetSortMode(mode, title);
            };
        }

        private void SetSortMode(string mode, string title)
        {
            if (_settings.SortMode != mode)
            {
                _settings.SortMode = mode;
                _settings.Save();
                string currentPath = _selected != null ? _selected.Path : null;
                ImageLoader.SortFolderItems(_folderAll, mode);
                if (_tab == SourceTab.Folder)
                {
                    _sourceItems = new List<ImageItem>(_folderAll);
                    ApplyFilter(currentPath, false);
                    UpdateTabUi();
                }
                ShowToast("Сортировка: " + title.ToLowerInvariant());
            }
            // После закрытия меню возвращаем фокус области просмотра, чтобы стрелки снова работали.
            Dispatcher.BeginInvoke(new Action(FocusViewer), DispatcherPriority.Input);
        }

        // ── Фокус ────────────────────────────────────────────────────────────

        private void FocusList()
        {
            if (_list == null) return;
            _list.Focus();
            if (_selected != null)
            {
                _list.ScrollIntoView(_selected);
            }
        }
    }
}
