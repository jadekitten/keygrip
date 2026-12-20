using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeyGrip.App;

public partial class HelpWindow : Window
{
    private const string GuideUrl = "https://github.com/jadekitten/keygrip/blob/main/docs/HELP.md";
    private static readonly Regex RichTextRegex = new(@"(\*\*.+?\*\*|`.+?`)", RegexOptions.Compiled);

    public static string AppVersion { get; } =
        typeof(HelpWindow).Assembly.GetName().Version is { } version
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : "1.1.0";

    private readonly AppController _controller;
    private readonly Dictionary<string, Button> _navButtons = new();
    private readonly SolidColorBrush _textBrush;
    private readonly SolidColorBrush _bodyBrush;
    private readonly SolidColorBrush _mutedBrush;
    private readonly SolidColorBrush _dimBrush;
    private readonly SolidColorBrush _accentBrush;
    private readonly SolidColorBrush _inkBrush;
    private readonly SolidColorBrush _cardBrush;
    private readonly SolidColorBrush _borderBrush;
    private readonly SolidColorBrush _borderSoftBrush;

    private IReadOnlyList<HelpTopic> _visibleTopics = HelpContent.Topics;
    private HelpTopic _currentTopic;
    private string _currentTopicId;
    private bool _ready;

    public HelpWindow(AppController controller, string? initialTopicId = null)
    {
        _controller = controller;
        InitializeComponent();

        _textBrush = (SolidColorBrush)FindResource("TextBrush");
        _bodyBrush = MakeBrush(0xD4, 0xDE, 0xE8);
        _mutedBrush = (SolidColorBrush)FindResource("MutedBrush");
        _dimBrush = (SolidColorBrush)FindResource("DimBrush");
        _accentBrush = (SolidColorBrush)FindResource("AccentBrush");
        _inkBrush = (SolidColorBrush)FindResource("AccentInkBrush");
        _cardBrush = (SolidColorBrush)FindResource("CardBrush");
        _borderBrush = (SolidColorBrush)FindResource("BorderBrush");
        _borderSoftBrush = (SolidColorBrush)FindResource("BorderSoftBrush");

        _currentTopic = HelpContent.Find(initialTopicId) ?? HelpContent.Topics[0];
        _currentTopicId = _currentTopic.Id;
        HelpFooterMeta.Text = $"KeyGrip {AppVersion} · an Able-Ware product · GPL-3.0-only · offline help";
        HelpPauseKeyText.Text = _controller.Data.PauseHotkey.Name;
        HelpPauseKeyBadge.ToolTip = $"{_controller.Data.PauseHotkey.Name} is your current pause key. Press it in KeyGrip to start or pause mapping.";

        Loaded += HelpWindow_Loaded;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowHelpers.TryEnableDarkTitleBar(this);
    }

    public void ShowTopic(string? topicId)
    {
        var topic = HelpContent.Find(topicId);
        if (topic is not null)
        {
            SelectTopic(topic.Id);
        }
    }

    private void HelpWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            return;
        }

        _ready = true;
        RefreshTopics();
        RenderTopic(_currentTopic);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            SearchBox.Focus();
            SearchBox.CaretIndex = SearchBox.Text.Length;
        }));
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready)
        {
            return;
        }

        SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        RefreshTopics();

        if (!string.IsNullOrWhiteSpace(SearchBox.Text)
            && _visibleTopics.Count > 0
            && _visibleTopics.All(topic => topic.Id != _currentTopicId))
        {
            _currentTopic = _visibleTopics[0];
            _currentTopicId = _currentTopic.Id;
            RenderTopic(_currentTopic);
            UpdateNavSelection();
        }
    }

    private IReadOnlyList<HelpTopic> RefreshTopics()
    {
        _visibleTopics = HelpContent.Search(SearchBox.Text);
        TopicsStack.Children.Clear();
        _navButtons.Clear();

        string? previousGroup = null;
        foreach (var topic in _visibleTopics)
        {
            if (topic.Group != previousGroup)
            {
                previousGroup = topic.Group;
                TopicsStack.Children.Add(new TextBlock
                {
                    Text = topic.Group.ToUpperInvariant(),
                    FontSize = 9.3,
                    FontWeight = FontWeights.Bold,
                    Foreground = _dimBrush,
                    Margin = new Thickness(8, 10, 0, 4),
                });
            }

            var button = new Button
            {
                Style = (Style)FindResource("ProfileButtonStyle"),
                Content = topic.Title,
                Tag = topic.Id,
                Height = 33,
                FontSize = 12.3,
                FontWeight = FontWeights.SemiBold,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 3),
                ToolTip = topic.Summary,
            };
            button.Click += TopicButton_Click;
            TopicsStack.Children.Add(button);
            _navButtons[topic.Id] = button;
        }

        if (_visibleTopics.Count == 0)
        {
            var empty = new StackPanel { Margin = new Thickness(8, 18, 8, 0) };
            empty.Children.Add(new TextBlock
            {
                Text = "No topics match that search.",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textBrush,
                TextWrapping = TextWrapping.Wrap,
            });
            empty.Children.Add(new TextBlock
            {
                Text = "Try a shorter word such as “driver”, “profile”, “swap” or “F8”. Press Esc to clear the search.",
                FontSize = 11,
                Foreground = _mutedBrush,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 16,
                Margin = new Thickness(0, 5, 0, 0),
            });
            TopicsStack.Children.Add(empty);
        }

        bool filtered = SearchBox.Text.Trim().Length > 0;
        TopicCountText.Text = filtered
            ? $"{_visibleTopics.Count} of {HelpContent.Topics.Count} topics"
            : $"{HelpContent.Topics.Count} topics";
        UpdateNavSelection();
        return _visibleTopics;
    }

    private void UpdateNavSelection()
    {
        foreach (var pair in _navButtons)
        {
            bool selected = pair.Key == _currentTopicId;
            pair.Value.Background = selected ? _accentBrush : Brushes.Transparent;
            pair.Value.BorderBrush = selected ? _accentBrush : Brushes.Transparent;
            pair.Value.Foreground = selected ? _inkBrush : _textBrush;
        }
    }

    private void TopicButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string topicId })
        {
            SelectTopic(topicId);
        }
    }

    private void SelectTopic(string topicId)
    {
        var topic = HelpContent.Find(topicId);
        if (topic is null)
        {
            return;
        }

        if (SearchBox.Text.Length > 0 && _visibleTopics.All(visible => visible.Id != topic.Id))
        {
            _ready = false;
            SearchBox.Text = "";
            SearchPlaceholder.Visibility = Visibility.Visible;
            _ready = true;
            RefreshTopics();
        }

        _currentTopic = topic;
        _currentTopicId = topic.Id;
        RenderTopic(topic);
        UpdateNavSelection();
        TopicsScroll.ScrollToTop();
    }

    private void RenderTopic(HelpTopic topic)
    {
        DocStack.Children.Clear();
        DocStack.Children.Add(new TextBlock
        {
            Text = topic.Eyebrow.ToUpperInvariant(),
            FontSize = 10.2,
            FontWeight = FontWeights.Bold,
            Foreground = _accentBrush,
            Margin = new Thickness(0, 0, 0, 6),
        });
        DocStack.Children.Add(new TextBlock
        {
            Text = topic.Title,
            FontFamily = new FontFamily("Bahnschrift"),
            FontSize = 30,
            FontWeight = FontWeights.Bold,
            Foreground = _textBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        });
        DocStack.Children.Add(BuildRichText(topic.Summary, 14, 21.5, _bodyBrush, new Thickness(0, 0, 0, 8)));
        DocStack.Children.Add(new Border
        {
            Height = 1,
            Background = _borderSoftBrush,
            Margin = new Thickness(0, 5, 0, 10),
        });

        foreach (var block in topic.Blocks)
        {
            DocStack.Children.Add(BuildBlock(block));
        }

        if (topic.RelatedTopicIds.Count > 0)
        {
            var related = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            related.Children.Add(new TextBlock
            {
                Text = "RELATED TOPICS",
                FontSize = 9.6,
                FontWeight = FontWeights.Bold,
                Foreground = _dimBrush,
                Margin = new Thickness(0, 0, 0, 6),
            });

            var panel = new WrapPanel();
            foreach (string id in topic.RelatedTopicIds)
            {
                var relatedTopic = HelpContent.Find(id);
                if (relatedTopic is null)
                {
                    continue;
                }

                var button = new Button
                {
                    Content = relatedTopic.Title,
                    Style = (Style)FindResource("GhostButtonStyle"),
                    Tag = relatedTopic.Id,
                    Height = 30,
                    Padding = new Thickness(11, 0, 11, 0),
                    Margin = new Thickness(0, 0, 6, 6),
                    ToolTip = relatedTopic.Summary,
                };
                button.Click += RelatedButton_Click;
                panel.Children.Add(button);
            }

            related.Children.Add(panel);
            DocStack.Children.Add(related);
        }

        DocScroll.ScrollToTop();
    }

    private void RelatedButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string topicId })
        {
            SelectTopic(topicId);
        }
    }

    private FrameworkElement BuildBlock(HelpBlock block)
    {
        switch (block)
        {
            case HelpParagraphBlock paragraph:
                return BuildRichText(paragraph.Text, 13.2, 20.5, _bodyBrush, new Thickness(0, 0, 0, 11));

            case HelpHeadingBlock heading:
                return new TextBlock
                {
                    Text = heading.Text,
                    FontFamily = new FontFamily("Bahnschrift"),
                    FontSize = 15.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _textBrush,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 11, 0, 6),
                };

            case HelpStepsBlock steps:
                return BuildSteps(steps.Items);

            case HelpBulletsBlock bullets:
                return BuildBullets(bullets.Items);

            case HelpCalloutBlock callout:
                return BuildCallout(callout);

            case HelpTableBlock table:
                return BuildTable(table);

            default:
                return new StackPanel();
        }
    }

    private FrameworkElement BuildSteps(IReadOnlyList<string> items)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        for (int index = 0; index < items.Count; index++)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var badge = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = MakeBrush(0x20, 0x31, 0x24),
                BorderBrush = MakeBrush(0x3E, 0x5B, 0x43),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 10, 0),
                Child = new TextBlock
                {
                    Text = (index + 1).ToString(),
                    FontFamily = new FontFamily("Bahnschrift"),
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = _accentBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Grid.SetColumn(badge, 0);
            row.Children.Add(badge);

            var text = BuildRichText(items[index], 13.0, 19.5, _bodyBrush, new Thickness(0, 2, 0, 0));
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            panel.Children.Add(row);
        }

        return panel;
    }

    private FrameworkElement BuildBullets(IReadOnlyList<string> items)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
        foreach (string item in items)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = _accentBrush,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(3, 8, 10, 0),
            };
            Grid.SetColumn(dot, 0);
            row.Children.Add(dot);

            var text = BuildRichText(item, 13.0, 19.5, _bodyBrush, new Thickness(0));
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            panel.Children.Add(row);
        }

        return panel;
    }

    private FrameworkElement BuildCallout(HelpCalloutBlock callout)
    {
        (Color background, Color border, Color accent) = callout.Kind switch
        {
            HelpCalloutKind.Tip => (Color.FromRgb(0x15, 0x24, 0x1B), Color.FromRgb(0x2B, 0x47, 0x33), Color.FromRgb(0xC7, 0xF4, 0x64)),
            HelpCalloutKind.Note => (Color.FromRgb(0x14, 0x22, 0x2D), Color.FromRgb(0x29, 0x42, 0x54), Color.FromRgb(0x62, 0xB8, 0xFF)),
            _ => (Color.FromRgb(0x28, 0x1D, 0x17), Color.FromRgb(0x5B, 0x3B, 0x2B), Color.FromRgb(0xFF, 0x9F, 0x5A)),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Width = 3,
            CornerRadius = new CornerRadius(1.5),
            Background = MakeBrush(accent.R, accent.G, accent.B),
            Margin = new Thickness(0, 2, 11, 2),
        };
        Grid.SetColumn(bar, 0);
        grid.Children.Add(bar);

        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = callout.Title,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textBrush,
            Margin = new Thickness(0, 0, 0, 3),
        });
        content.Children.Add(BuildRichText(callout.Text, 12.3, 18.2, _bodyBrush, new Thickness(0)));
        Grid.SetColumn(content, 1);
        grid.Children.Add(content);

        return new Border
        {
            Background = MakeBrush(background.R, background.G, background.B),
            BorderBrush = MakeBrush(border.R, border.G, border.B),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(11, 9, 12, 9),
            Margin = new Thickness(0, 8, 0, 12),
            Child = grid,
        };
    }

    private FrameworkElement BuildTable(HelpTableBlock table)
    {
        var stack = new StackPanel();
        stack.Children.Add(BuildTableRow(table.Headers, isHeader: true));
        stack.Children.Add(new Border
        {
            Height = 1,
            Background = _borderBrush,
            Margin = new Thickness(4, 0, 4, 2),
        });

        for (int index = 0; index < table.Rows.Count; index++)
        {
            stack.Children.Add(BuildTableRow(table.Rows[index], isHeader: false));
            if (index < table.Rows.Count - 1)
            {
                stack.Children.Add(new Border
                {
                    Height = 1,
                    Background = _borderSoftBrush,
                    Margin = new Thickness(4, 0, 4, 2),
                });
            }
        }

        return new Border
        {
            Background = _cardBrush,
            BorderBrush = _borderSoftBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 4, 9, 4),
            Margin = new Thickness(0, 2, 0, 12),
            Child = stack,
        };
    }

    private Grid BuildTableRow(IReadOnlyList<string> cells, bool isHeader)
    {
        var grid = new Grid();
        for (int column = 0; column < cells.Count; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int column = 0; column < cells.Count; column++)
        {
            string cellText = isHeader ? cells[column].ToUpperInvariant() : cells[column];
            var text = BuildRichText(
                cellText,
                isHeader ? 9.7 : 12.1,
                isHeader ? 15 : 18.2,
                isHeader ? _mutedBrush : _bodyBrush,
                new Thickness(0));
            if (isHeader)
            {
                text.FontWeight = FontWeights.Bold;
            }

            var cell = new Border
            {
                Padding = new Thickness(6, isHeader ? 6 : 5, 6, isHeader ? 4 : 5),
                Child = text,
            };
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }

        return grid;
    }

    private TextBlock BuildRichText(
        string text,
        double fontSize,
        double lineHeight,
        SolidColorBrush foreground,
        Thickness margin)
    {
        var block = new TextBlock
        {
            FontSize = fontSize,
            LineHeight = lineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Foreground = foreground,
            TextWrapping = TextWrapping.Wrap,
            Margin = margin,
        };

        int position = 0;
        foreach (Match match in RichTextRegex.Matches(text))
        {
            if (match.Index > position)
            {
                block.Inlines.Add(new Run(text[position..match.Index]));
            }

            string token = match.Value;
            if (token.StartsWith("**", StringComparison.Ordinal))
            {
                block.Inlines.Add(new Run(token[2..^2])
                {
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _textBrush,
                });
            }
            else
            {
                block.Inlines.Add(new Run(token[1..^1])
                {
                    FontFamily = new FontFamily("Bahnschrift"),
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _accentBrush,
                });
            }

            position = match.Index + match.Length;
        }

        if (position < text.Length)
        {
            block.Inlines.Add(new Run(text[position..]));
        }

        return block;
    }

    private void HelpWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (SearchBox.Text.Length > 0)
            {
                SearchBox.Clear();
            }
            else
            {
                Close();
            }

            e.Handled = true;
            return;
        }

        if (e.Key == Key.F1)
        {
            Close();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter
            && SearchBox.IsKeyboardFocusWithin
            && !string.IsNullOrWhiteSpace(SearchBox.Text)
            && _visibleTopics.Count > 0)
        {
            SelectTopic(_visibleTopics[0].Id);
            e.Handled = true;
        }
    }

    private void CloseHelpButton_Click(object sender, RoutedEventArgs e) => Close();

    private void OpenGuideButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = GuideUrl,
                UseShellExecute = true,
            });
            HelpFooterStatus.Text = "Opened the full guide in your browser.";
        }
        catch (Exception exception)
        {
            HelpFooterStatus.Text = $"Could not open the browser: {exception.Message}";
        }
    }

    private void CopyDiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var builder = new StringBuilder();
            builder.AppendLine($"KeyGrip {AppVersion}");
            builder.AppendLine("License: GPL-3.0-only");
            builder.AppendLine($"ViGEmBus driver: {(_controller.DriverPresent ? "detected" : "not detected")}");
            builder.AppendLine($"Virtual pad: {(_controller.Output.IsConnected ? "connected" : "disconnected")}");
            builder.AppendLine($"Mapping: {(_controller.IsMappingOn ? "on" : "off")}");
            builder.AppendLine($"Pause key: {_controller.Data.PauseHotkey.Name}");
            builder.AppendLine($"Keyboard hook: {(string.IsNullOrEmpty(_controller.HookError) ? "installed" : _controller.HookError)}");
            builder.AppendLine($"Profiles: {_controller.Data.Profiles.Count} (selected: {_controller.SelectedProfile.Name})");
            builder.AppendLine($"Stick response: {_controller.Data.StickResponseMs} ms");
            builder.AppendLine($"Settings file: {_controller.Store.FilePath}");
            builder.AppendLine($"Captured: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
            Clipboard.SetDataObject(builder.ToString(), copy: true);
            HelpFooterStatus.Text = "Diagnostics copied to the clipboard.";
        }
        catch (Exception exception)
        {
            HelpFooterStatus.Text = $"Could not copy diagnostics: {exception.Message}";
        }
    }

    private static SolidColorBrush MakeBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
