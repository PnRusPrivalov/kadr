using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Kadr
{
    /// <summary>Фабрика элементов интерфейса и общие стили.</summary>
    public static class Ui
    {
        public static readonly FontFamily FontDisplay = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily FontText = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily FontMono = new FontFamily("Cascadia Mono, Consolas");

        private static Style _iconButtonStyle;
        private static Style _windowButtonStyle;
        private static Style _closeButtonStyle;
        private static Style _primaryButtonStyle;
        private static Style _secondaryButtonStyle;
        private static Style _dangerButtonStyle;
        private static Style _ghostButtonStyle;
        private static Style _segmentButtonStyle;
        private static Style _toolTipStyle;
        private static Style _contextMenuStyle;
        private static Style _menuItemStyle;
        private static Style _menuSeparatorStyle;
        private static Style _scrollBarStyle;
        private static Style _switchStyle;

        // ── Текст и иконки ───────────────────────────────────────────────────

        public static TextBlock Text(string text, double size, FontWeight weight, string brushKey)
        {
            var block = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                FontFamily = FontText
            };
            TextOptions.SetTextFormattingMode(block, TextFormattingMode.Display);
            if (brushKey != null)
            {
                block.Foreground = Theme.Brush(brushKey);
            }
            return block;
        }

        public static IconGlyph Icon(string name, double size, double weight, bool filled, string brushKey)
        {
            var icon = new IconGlyph
            {
                Data = Icons.Get(name),
                Width = size,
                Height = size,
                Weight = weight,
                Filled = filled,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (brushKey != null)
            {
                icon.Foreground = Theme.Brush(brushKey);
            }
            return icon;
        }

        public static IconGlyph Icon(string name, double size, string brushKey)
        {
            return Icon(name, size, 1.8, false, brushKey);
        }

        public static StackPanel ButtonContent(string text, string iconName, double iconSize, double fontSize, Thickness iconMargin, FontWeight weight)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (iconName != null)
            {
                IconGlyph icon = Icon(iconName, iconSize, 1.9, false, null);
                icon.Margin = iconMargin;
                panel.Children.Add(icon);
            }
            if (text != null)
            {
                var label = new TextBlock
                {
                    Text = text,
                    FontSize = fontSize,
                    FontWeight = weight,
                    FontFamily = FontText,
                    VerticalAlignment = VerticalAlignment.Center
                };
                TextOptions.SetTextFormattingMode(label, TextFormattingMode.Display);
                panel.Children.Add(label);
            }
            return panel;
        }

        // ── Кнопки ───────────────────────────────────────────────────────────

        public static Button PrimaryButton(string text, string iconName, double height, double fontSize)
        {
            return new Button
            {
                Style = PrimaryButtonStyle,
                Height = height,
                Content = ButtonContent(text, iconName, 16, fontSize, new Thickness(0, 0, 7, 0), FontWeights.SemiBold)
            };
        }

        public static Button SecondaryButton(string text, string iconName, double height, double fontSize)
        {
            return new Button
            {
                Style = SecondaryButtonStyle,
                Height = height,
                Content = ButtonContent(text, iconName, 16, fontSize, new Thickness(0, 0, 7, 0), FontWeights.SemiBold)
            };
        }

        public static Button DangerButton(string text, string iconName, double height, double fontSize)
        {
            return new Button
            {
                Style = DangerButtonStyle,
                Height = height,
                Content = ButtonContent(text, iconName, 16, fontSize, new Thickness(0, 0, 7, 0), FontWeights.SemiBold)
            };
        }

        public static Button GhostButton(string text, string iconName, double height, double fontSize)
        {
            return new Button
            {
                Style = GhostButtonStyle,
                Height = height,
                Content = ButtonContent(text, iconName, 16, fontSize, new Thickness(0, 0, 6, 0), FontWeights.Medium)
            };
        }

        public static Button IconButton(string iconName, string tooltip, double iconSize, double buttonSize, double weight)
        {
            var button = new Button
            {
                Style = IconButtonStyle,
                Width = buttonSize,
                Height = buttonSize,
                Content = Icon(iconName, iconSize, weight, false, null)
            };
            if (!string.IsNullOrEmpty(tooltip))
            {
                Tip(button, tooltip);
            }
            return button;
        }

        public static Button WindowButton(string iconName, bool close, string tooltip)
        {
            var button = new Button
            {
                Style = close ? CloseButtonStyle : WindowButtonStyle,
                Width = 42,
                Height = 32,
                Content = Icon(iconName, 15, 1.7, false, null)
            };
            if (!string.IsNullOrEmpty(tooltip))
            {
                Tip(button, tooltip);
            }
            return button;
        }

        public static Button SegmentButton(string text, double fontSize)
        {
            return new Button
            {
                Style = SegmentButtonStyle,
                Content = text,
                FontSize = fontSize
            };
        }

        public static void SetSegmentSelection(Button[] buttons, int selectedIndex)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];
                if (i == selectedIndex)
                {
                    button.Background = Theme.Brush("SegSelected");
                    button.Foreground = Theme.Brush("TextPrimary");
                    button.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    button.ClearValue(Control.BackgroundProperty);
                    button.ClearValue(Control.ForegroundProperty);
                    button.FontWeight = FontWeights.Normal;
                }
            }
        }

        // ── Всплывающие подсказки ────────────────────────────────────────────

        public static Style ToolTipStyle
        {
            get
            {
                if (_toolTipStyle == null)
                {
                    var border = new FrameworkElementFactory(typeof(Border));
                    border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
                    border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
                    border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
                    border.SetValue(Border.SnapsToDevicePixelsProperty, true);
                    var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
                    border.AppendChild(presenter);
                    var template = new ControlTemplate(typeof(ToolTip)) { VisualTree = border };
                    template.Seal();

                    var style = new Style(typeof(ToolTip));
                    style.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("TooltipBg")));
                    style.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Brush("TooltipText")));
                    style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
                    style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
                    style.Setters.Add(new Setter(Control.FontSizeProperty, 12.0));
                    style.Setters.Add(new Setter(Control.FontFamilyProperty, FontText));
                    style.Setters.Add(new Setter(ToolTip.HasDropShadowProperty, false));
                    style.Setters.Add(new Setter(Control.TemplateProperty, template));
                    style.Seal();
                    _toolTipStyle = style;
                }
                return _toolTipStyle;
            }
        }

        public static void Tip(FrameworkElement element, string text)
        {
            if (element == null || string.IsNullOrEmpty(text)) return;
            var tip = new ToolTip { Content = text, Style = ToolTipStyle };
            element.ToolTip = tip;
            ToolTipService.SetInitialShowDelay(element, 450);
            ToolTipService.SetShowDuration(element, 20000);
            ToolTipService.SetBetweenShowDelay(element, 120);
        }

        // ── Стили кнопок ─────────────────────────────────────────────────────

        public static Style IconButtonStyle
        {
            get
            {
                if (_iconButtonStyle == null)
                {
                    _iconButtonStyle = BuildButtonStyle(
                        Brushes.Transparent, Theme.Brush("TextSecondary"),
                        Theme.Brush("SurfaceHover"), Theme.Brush("TextPrimary"),
                        Theme.Brush("SurfaceActive"), Theme.Brush("TextPrimary"),
                        null, null, new Thickness(0), 10, false);
                }
                return _iconButtonStyle;
            }
        }

        public static Style WindowButtonStyle
        {
            get
            {
                if (_windowButtonStyle == null)
                {
                    _windowButtonStyle = BuildButtonStyle(
                        Brushes.Transparent, Theme.Brush("TextSecondary"),
                        Theme.Brush("SurfaceHover"), Theme.Brush("TextPrimary"),
                        Theme.Brush("SurfaceActive"), Theme.Brush("TextPrimary"),
                        null, null, new Thickness(0), 8, false);
                }
                return _windowButtonStyle;
            }
        }

        public static Style CloseButtonStyle
        {
            get
            {
                if (_closeButtonStyle == null)
                {
                    _closeButtonStyle = BuildButtonStyle(
                        Brushes.Transparent, Theme.Brush("TextSecondary"),
                        new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D)), Brushes.White,
                        new SolidColorBrush(Color.FromRgb(0xC9, 0x3A, 0x3F)), Brushes.White,
                        null, null, new Thickness(0), 8, false);
                }
                return _closeButtonStyle;
            }
        }

        public static Style PrimaryButtonStyle
        {
            get
            {
                if (_primaryButtonStyle == null)
                {
                    _primaryButtonStyle = BuildButtonStyle(
                        Theme.Brush("Accent"), Theme.Brush("TextOnAccent"),
                        Theme.Brush("AccentHover"), Theme.Brush("TextOnAccent"),
                        Theme.Brush("AccentPressed"), Theme.Brush("TextOnAccent"),
                        null, null, new Thickness(16, 0, 16, 0), 11, false);
                }
                return _primaryButtonStyle;
            }
        }

        public static Style SecondaryButtonStyle
        {
            get
            {
                if (_secondaryButtonStyle == null)
                {
                    _secondaryButtonStyle = BuildButtonStyle(
                        Theme.Brush("Surface"), Theme.Brush("TextPrimary"),
                        Theme.Brush("SurfaceHover"), Theme.Brush("TextPrimary"),
                        Theme.Brush("SurfaceActive"), Theme.Brush("TextPrimary"),
                        Theme.Brush("Border"), Theme.Brush("Border"),
                        new Thickness(14, 0, 14, 0), 11, true);
                }
                return _secondaryButtonStyle;
            }
        }

        public static Style DangerButtonStyle
        {
            get
            {
                if (_dangerButtonStyle == null)
                {
                    _dangerButtonStyle = BuildButtonStyle(
                        Theme.Brush("Danger"), Brushes.White,
                        Theme.Brush("DangerHover"), Brushes.White,
                        Theme.Brush("Danger"), Brushes.White,
                        null, null, new Thickness(16, 0, 16, 0), 11, false);
                }
                return _dangerButtonStyle;
            }
        }

        public static Style GhostButtonStyle
        {
            get
            {
                if (_ghostButtonStyle == null)
                {
                    _ghostButtonStyle = BuildButtonStyle(
                        Brushes.Transparent, Theme.Brush("TextSecondary"),
                        Theme.Brush("SurfaceHover"), Theme.Brush("TextPrimary"),
                        Theme.Brush("SurfaceActive"), Theme.Brush("TextPrimary"),
                        null, null, new Thickness(10, 0, 10, 0), 9, false);
                }
                return _ghostButtonStyle;
            }
        }

        public static Style SegmentButtonStyle
        {
            get
            {
                if (_segmentButtonStyle == null)
                {
                    _segmentButtonStyle = BuildButtonStyle(
                        Brushes.Transparent, Theme.Brush("TextSecondary"),
                        Theme.Brush("SurfaceHover"), Theme.Brush("TextPrimary"),
                        Theme.Brush("SurfaceActive"), Theme.Brush("TextPrimary"),
                        null, null, new Thickness(4, 0, 4, 0), 8, false);
                }
                return _segmentButtonStyle;
            }
        }

        private static Style BuildButtonStyle(Brush background, Brush foreground, Brush hoverBackground, Brush hoverForeground,
            Brush pressedBackground, Brush pressedForeground, Brush borderBrush, Brush hoverBorderBrush,
            Thickness padding, double radius, bool hasBorder)
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.SnapsToDevicePixelsProperty, true);
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.ContentTemplateProperty, new Binding("ContentTemplate") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            border.AppendChild(presenter);

            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
            template.Seal();

            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.BackgroundProperty, background));
            style.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, borderBrush ?? Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, hasBorder ? new Thickness(1) : new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, padding));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, FontText));
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
            // Кнопки основного окна не забирают фокус клавиатуры: пробел и стрелки
            // всегда управляют просмотром. В диалогах кнопкам фокус возвращается явно.
            style.Setters.Add(new Setter(UIElement.FocusableProperty, false));
            style.Setters.Add(new Setter(FrameworkElement.SnapsToDevicePixelsProperty, true));

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, hoverBackground));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, hoverForeground));
            if (hoverBorderBrush != null)
            {
                hover.Setters.Add(new Setter(Control.BorderBrushProperty, hoverBorderBrush));
            }
            style.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Control.BackgroundProperty, pressedBackground));
            pressed.Setters.Add(new Setter(Control.ForegroundProperty, pressedForeground));
            style.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.36));
            style.Triggers.Add(disabled);

            style.Seal();
            return style;
        }

        // ── Контекстное меню ─────────────────────────────────────────────────

        public static Style ContextMenuStyle
        {
            get
            {
                if (_contextMenuStyle == null)
                {
                    var border = new FrameworkElementFactory(typeof(Border));
                    border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
                    border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
                    border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
                    border.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
                    border.SetValue(Border.PaddingProperty, new Thickness(6));
                    border.SetValue(Border.MarginProperty, new Thickness(8));
                    border.SetValue(Border.SnapsToDevicePixelsProperty, true);
                    var shadow = new DropShadowEffect
                    {
                        BlurRadius = 22,
                        ShadowDepth = 5,
                        Direction = 270,
                        Opacity = 0.28,
                        Color = Colors.Black
                    };
                    shadow.Freeze();
                    border.SetValue(UIElement.EffectProperty, shadow);

                    var presenter = new FrameworkElementFactory(typeof(ItemsPresenter));
                    presenter.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Cycle);
                    presenter.SetValue(KeyboardNavigation.TabNavigationProperty, KeyboardNavigationMode.Cycle);
                    border.AppendChild(presenter);

                    var template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = border };
                    template.Seal();

                    var style = new Style(typeof(ContextMenu));
                    style.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("Surface")));
                    style.Setters.Add(new Setter(Control.BorderBrushProperty, Theme.Brush("Border")));
                    style.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Brush("TextPrimary")));
                    style.Setters.Add(new Setter(Control.FontFamilyProperty, FontText));
                    style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
                    style.Setters.Add(new Setter(Control.TemplateProperty, template));
                    style.Setters.Add(new Setter(ContextMenu.HasDropShadowProperty, false));
                    style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 210.0));
                    style.Seal();
                    _contextMenuStyle = style;
                }
                return _contextMenuStyle;
            }
        }

        public static Style MenuItemStyle
        {
            get
            {
                if (_menuItemStyle == null)
                {
                    var border = new FrameworkElementFactory(typeof(Border), "Bd");
                    border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
                    border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
                    border.SetValue(Border.PaddingProperty, new Thickness(10, 7, 10, 7));
                    border.SetValue(Border.SnapsToDevicePixelsProperty, true);

                    var dock = new FrameworkElementFactory(typeof(DockPanel));
                    dock.SetValue(DockPanel.LastChildFillProperty, true);

                    var gesture = new FrameworkElementFactory(typeof(TextBlock));
                    gesture.SetValue(DockPanel.DockProperty, Dock.Right);
                    gesture.SetBinding(TextBlock.TextProperty, new Binding("InputGestureText") { RelativeSource = RelativeSource.TemplatedParent });
                    gesture.SetValue(TextBlock.ForegroundProperty, Theme.Brush("TextTertiary"));
                    gesture.SetValue(TextBlock.FontSizeProperty, 11.5);
                    gesture.SetValue(TextBlock.FontFamilyProperty, FontText);
                    gesture.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                    gesture.SetValue(FrameworkElement.MarginProperty, new Thickness(28, 0, 0, 0));
                    dock.AppendChild(gesture);

                    var header = new FrameworkElementFactory(typeof(ContentPresenter));
                    header.SetBinding(ContentPresenter.ContentProperty, new Binding("Header") { RelativeSource = RelativeSource.TemplatedParent });
                    header.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
                    header.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                    dock.AppendChild(header);
                    border.AppendChild(dock);

                    var template = new ControlTemplate(typeof(MenuItem)) { VisualTree = border };
                    template.Seal();

                    var style = new Style(typeof(MenuItem));
                    style.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Brush("TextPrimary")));
                    style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
                    style.Setters.Add(new Setter(Control.FontFamilyProperty, FontText));
                    style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
                    style.Setters.Add(new Setter(Control.TemplateProperty, template));
                    style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
                    style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));

                    var highlighted = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
                    highlighted.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("SurfaceHover")));
                    style.Triggers.Add(highlighted);

                    var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
                    disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4));
                    style.Triggers.Add(disabled);

                    style.Seal();
                    _menuItemStyle = style;
                }
                return _menuItemStyle;
            }
        }

        public static Style MenuSeparatorStyle
        {
            get
            {
                if (_menuSeparatorStyle == null)
                {
                    var border = new FrameworkElementFactory(typeof(Border));
                    border.SetValue(Border.BackgroundProperty, Theme.Brush("Border"));
                    border.SetValue(FrameworkElement.HeightProperty, 1.0);
                    border.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 5, 6, 5));
                    border.SetValue(FrameworkElement.SnapsToDevicePixelsProperty, true);
                    var template = new ControlTemplate(typeof(Separator)) { VisualTree = border };
                    template.Seal();

                    var style = new Style(typeof(Separator));
                    style.Setters.Add(new Setter(Control.TemplateProperty, template));
                    style.Setters.Add(new Setter(FrameworkElement.FocusableProperty, false));
                    style.Seal();
                    _menuSeparatorStyle = style;
                }
                return _menuSeparatorStyle;
            }
        }

        public static ContextMenu CreateContextMenu()
        {
            return new ContextMenu { Style = ContextMenuStyle };
        }

        public static MenuItem AddMenuItem(ContextMenu menu, string header, string gesture, RoutedEventHandler click)
        {
            var item = new MenuItem
            {
                Header = header,
                InputGestureText = gesture,
                Style = MenuItemStyle
            };
            if (click != null)
            {
                item.Click += click;
            }
            menu.Items.Add(item);
            return item;
        }

        public static void AddMenuSeparator(ContextMenu menu)
        {
            menu.Items.Add(new Separator { Style = MenuSeparatorStyle });
        }

        // ── Полоса прокрутки ─────────────────────────────────────────────────

        public static Style ScrollBarStyle
        {
            get
            {
                if (_scrollBarStyle == null)
                {
                    // Сложный шаблон с Track удобнее и надёжнее описать в XAML.
                    const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='{x:Type ScrollBar}'>
  <Setter Property='Width' Value='10'/>
  <Setter Property='MinWidth' Value='10'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Focusable' Value='False'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type ScrollBar}'>
        <Grid Background='Transparent'>
          <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical' Focusable='False'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='{x:Static ScrollBar.PageUpCommand}' Focusable='False' IsTabStop='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='{x:Type RepeatButton}'>
                    <Border Background='Transparent'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.Thumb>
              <Thumb MinHeight='26' Focusable='False'>
                <Thumb.Template>
                  <ControlTemplate TargetType='{x:Type Thumb}'>
                    <Border x:Name='Bd' Background='{DynamicResource ScrollThumb}' CornerRadius='3' Margin='2,0,2,0' SnapsToDevicePixels='True'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='Bd' Property='Background' Value='{DynamicResource ScrollThumbHover}'/>
                      </Trigger>
                      <Trigger Property='IsDragging' Value='True'>
                        <Setter TargetName='Bd' Property='Background' Value='{DynamicResource ScrollThumbHover}'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='{x:Static ScrollBar.PageDownCommand}' Focusable='False' IsTabStop='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='{x:Type RepeatButton}'>
                    <Border Background='Transparent'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
                    _scrollBarStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
                    _scrollBarStyle.Seal();
                }
                return _scrollBarStyle;
            }
        }

        public static void ApplyModernScrollBars(FrameworkElement element)
        {
            element.Resources[typeof(ScrollBar)] = ScrollBarStyle;
        }

        // ── Переключатель ────────────────────────────────────────────────────

        public static Style SwitchStyle
        {
            get
            {
                if (_switchStyle == null)
                {
                    var grid = new FrameworkElementFactory(typeof(Grid));
                    grid.SetValue(FrameworkElement.WidthProperty, 44.0);
                    grid.SetValue(FrameworkElement.HeightProperty, 24.0);
                    grid.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);

                    var track = new FrameworkElementFactory(typeof(Border), "Track");
                    track.SetValue(Border.BackgroundProperty, Theme.Brush("SurfaceStrong"));
                    track.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
                    track.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                    track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
                    track.SetValue(Border.SnapsToDevicePixelsProperty, true);

                    var knob = new FrameworkElementFactory(typeof(Ellipse), "Knob");
                    knob.SetValue(Shape.FillProperty, Brushes.White);
                    knob.SetValue(FrameworkElement.WidthProperty, 18.0);
                    knob.SetValue(FrameworkElement.HeightProperty, 18.0);
                    knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                    knob.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                    knob.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 0, 3, 0));
                    track.AppendChild(knob);
                    grid.AppendChild(track);

                    var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = grid };

                    var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
                    var trackSetter = new Setter(Border.BackgroundProperty, Theme.Brush("Accent"));
                    trackSetter.TargetName = "Track";
                    checkedTrigger.Setters.Add(trackSetter);
                    var knobSetter = new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
                    knobSetter.TargetName = "Knob";
                    checkedTrigger.Setters.Add(knobSetter);
                    template.Triggers.Add(checkedTrigger);
                    template.Seal();

                    var style = new Style(typeof(CheckBox));
                    style.Setters.Add(new Setter(Control.TemplateProperty, template));
                    style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 44.0));
                    style.Setters.Add(new Setter(FrameworkElement.HeightProperty, 24.0));
                    style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
                    style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
                    var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
                    disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4));
                    style.Triggers.Add(disabled);
                    style.Seal();
                    _switchStyle = style;
                }
                return _switchStyle;
            }
        }

        public static CheckBox Switch()
        {
            return new CheckBox { Style = SwitchStyle };
        }

        // ── Прочее ───────────────────────────────────────────────────────────

        public static DropShadowEffect Shadow(double blur, double depth, double opacity)
        {
            var effect = new DropShadowEffect
            {
                BlurRadius = blur,
                ShadowDepth = depth,
                Direction = 270,
                Opacity = opacity,
                Color = Colors.Black,
                RenderingBias = RenderingBias.Performance
            };
            effect.Freeze();
            return effect;
        }

        public static Border Pill(string text, string backgroundKey, string foregroundKey, double fontSize, double height)
        {
            var label = Text(text, fontSize, FontWeights.SemiBold, foregroundKey);
            label.VerticalAlignment = VerticalAlignment.Center;
            return new Border
            {
                Background = Theme.Brush(backgroundKey),
                CornerRadius = new CornerRadius(height / 2.0),
                Height = height,
                Padding = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = label
            };
        }
    }
}
