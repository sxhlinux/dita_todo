using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TickTickLite.Models;
using TickTickLite.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.System;
using Microsoft.UI.Text;
using Windows.UI;
using Ellipse = Microsoft.UI.Xaml.Shapes.Ellipse;
using Line = Microsoft.UI.Xaml.Shapes.Line;
using Polyline = Microsoft.UI.Xaml.Shapes.Polyline;

namespace TickTickLite;

public sealed partial class MainWindow : Window
{
    private const string TagCatalogMetaKey = "tag_catalog";

    private static readonly string[] PredefinedTagNames = { "工作", "学习", "生活", "健康" };
    private static readonly JsonSerializerOptions TagCatalogJsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private enum ViewFilter
    {
        Today,
        Calendar,
        Kanban,
        All,
        Summary,
    }

    private enum KanbanSortMode
    {
        Created = 0,
        Priority = 1,
        Manual = 2,
    }

    private enum KanbanDueFilter
    {
        Today = 0,
        All = 1,
        Overdue = 2,
        Tomorrow = 3,
        Next7Days = 4,
        NoDate = 5,
    }

    private enum KanbanPriorityFilter
    {
        All = 0,
        High = 1,
        Medium = 2,
        Low = 3,
        None = 4,
    }

    private enum KanbanCreatedFilter
    {
        All = 0,
        Today = 1,
        Last7Days = 2,
        Last30Days = 3,
    }

    private sealed class TagFilterOption
    {
        public TagFilterOption(string label, string? tag)
        {
            Label = label;
            Tag = tag;
        }

        public string Label { get; }
        public string? Tag { get; }
        public override string ToString() => Label;
    }

    private static readonly string[] ChineseWeekdays =
    {
        "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六",
    };

    private static readonly SolidColorBrush NavActiveBackground = Brush(234, 241, 255);
    private static readonly SolidColorBrush NavActiveForeground = Brush(43, 100, 230);
    private static readonly SolidColorBrush NavInactiveForeground = Brush(71, 85, 105);
    private static readonly SolidColorBrush TransparentBrush = new(Color.FromArgb(0, 0, 0, 0));
    private static readonly SolidColorBrush WhiteBrush = new(Colors.White);
    private static readonly SolidColorBrush AccentBrush = Brush(59, 111, 245);
    private static readonly SolidColorBrush AccentSoftBrush = Brush(234, 241, 255);
    private static readonly SolidColorBrush CalendarDayTextBrush = Brush(51, 65, 85);
    private static readonly SolidColorBrush CalendarMutedTextBrush = Brush(163, 175, 194);
    private static readonly SolidColorBrush CalendarWeekdayBrush = Brush(138, 151, 173);
    private static readonly SolidColorBrush DotHighBrush = Brush(229, 72, 77);
    private static readonly SolidColorBrush DotMediumBrush = Brush(245, 158, 11);
    private static readonly SolidColorBrush DotLowBrush = Brush(59, 130, 246);
    private static readonly SolidColorBrush DotNoneBrush = Brush(148, 163, 184);
    private static readonly SolidColorBrush DotDoneBrush = Brush(184, 196, 212);
    private static readonly SolidColorBrush DotSelectedDoneBrush = Brush(176, 198, 255);
    private static readonly SolidColorBrush ReminderTitleBrush = Brush(31, 41, 55);
    private static readonly SolidColorBrush ReminderStatusBrush = Brush(180, 83, 9);
    private static readonly SolidColorBrush ReminderItemBackgroundBrush = Brush(255, 248, 232);
    private static readonly SolidColorBrush KanbanCardBorderBrush = Brush(226, 232, 242);
    private static readonly SolidColorBrush KanbanPlaceholderBorderBrush = Brush(214, 224, 238);
    private static readonly SolidColorBrush KanbanMutedBrush = Brush(100, 116, 139);
    private static readonly SolidColorBrush ChartGridBrush = Brush(232, 237, 245);
    private static readonly SolidColorBrush ChartAxisTextBrush = Brush(123, 135, 155);
    private static readonly SolidColorBrush ChartCompletedBrush = Brush(16, 185, 129);
    private static readonly SolidColorBrush TagTextBrush = Brush(91, 119, 176);

    private readonly TaskStore _store = new();
    private readonly ObservableCollection<TodoItem> _all = new();
    private readonly ObservableCollection<TodoItem> _visible = new();
    private readonly ObservableCollection<TodoItem> _agendaTasks = new();
    private readonly List<TodoItem> _activeReminders = new();
    private readonly DispatcherTimer _toastTimer = new();
    private readonly DispatcherTimer _clockTimer = new();
    private readonly List<TagDefinition> _tagCatalog = new();

    private ViewFilter _view = ViewFilter.Today;
    private int _minWindowWidthPx;
    private int _minWindowHeightPx;
    private DateOnly? _newDueDate;
    private TodoItem? _deletedItem;
    private int _deletedIndex;
    private DateOnly _currentDay;
    private DateOnly _calendarMonth;
    private DateOnly _selectedCalendarDate;
    private KanbanSortMode _todoSort = KanbanSortMode.Manual;
    private KanbanSortMode _doingSort = KanbanSortMode.Manual;
    private KanbanSortMode _doneSort = KanbanSortMode.Manual;
    private KanbanDueFilter _kanbanDueFilter = KanbanDueFilter.Today;
    private KanbanPriorityFilter _kanbanPriorityFilter = KanbanPriorityFilter.All;
    private KanbanCreatedFilter _kanbanCreatedFilter = KanbanCreatedFilter.All;
    private string _kanbanSearch = string.Empty;
    private bool _updatingKanbanFilters;
    private DateOnly _summaryStart;
    private DateOnly _summaryEnd;
    private bool _summaryUpdating;
    private string? _kanbanTag;
    private string? _summaryTag;
    private string? _listTag;
    private string? _calendarTag;
    private bool _updatingTagFilters;
    private TodoItem? _draggedTask;
    private bool _ready;
    private bool _editDialogOpen;
    private TagSelector? _newTagSelector;

    public MainWindow()
    {
        InitializeComponent();
        TaskRepeater.ItemsSource = _visible;
        AgendaRepeater.ItemsSource = _agendaTasks;
        TodoColumn.Tag = TaskProgress.Todo;
        DoingColumn.Tag = TaskProgress.InProgress;
        DoneColumn.Tag = TaskProgress.Done;
        ConfigureWindow();
        LoadTasks();
        LoadTagCatalog();
        _newTagSelector = new TagSelector("NewTagDropDown", "选择新任务标签", "还没有标签，点击「管理标签」添加。");
        _newTagSelector.Button.Width = 180;
        NewTagSelectorHost.Children.Add(_newTagSelector.Button);
        LoadKanbanSettings();
        RefreshTagFilterOptions();
        UpdateKanbanResetButton();

        _currentDay = DateOnly.FromDateTime(DateTime.Today);
        _calendarMonth = new DateOnly(_currentDay.Year, _currentDay.Month, 1);
        _selectedCalendarDate = _currentDay;
        _summaryStart = _currentDay.AddDays(-6);
        _summaryEnd = _currentDay;
        _summaryUpdating = true;
        SummaryStartPicker.Date = ToDateTimeOffset(_summaryStart);
        SummaryEndPicker.Date = ToDateTimeOffset(_summaryEnd);
        _summaryUpdating = false;
        _toastTimer.Tick += ToastTimer_Tick;
        _clockTimer.Interval = TimeSpan.FromSeconds(5);
        _clockTimer.Tick += ClockTimer_Tick;
        RootGrid.Loaded += RootGrid_Loaded;

        UpdateGreeting();
        SetView(ViewFilter.Today);
        _ready = true;
        _clockTimer.Start();

        Closed += (_, _) =>
        {
            _toastTimer.Stop();
            _clockTimer.Stop();
        };
    }

    // ---------------------------------------------------------------------
    // Window chrome
    // ---------------------------------------------------------------------

    private void ConfigureWindow()
    {
        try
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            // AppWindow sizes are raw pixels, so scale the logical window size by the monitor DPI.
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var dpi = GetDpiForWindow(hwnd);
            if (dpi == 0) dpi = 96;
            var scale = dpi / 96.0;

            const int logicalWidth = 1180;
            const int logicalHeight = 820;
            var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            var work = display is not null
                ? display.WorkArea
                : new RectInt32(0, 0, GetSystemMetrics(0), GetSystemMetrics(1));

            var width = Math.Min((int)Math.Round(logicalWidth * scale), work.Width);
            var height = Math.Min((int)Math.Round(logicalHeight * scale), work.Height);
            var x = work.X + Math.Max(0, (work.Width - width) / 2);
            var y = work.Y + Math.Max(0, (work.Height - height) / 2);
            SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);

            _minWindowWidthPx = (int)Math.Round(980 * scale);
            _minWindowHeightPx = (int)Math.Round(640 * scale);
            AppWindow.Changed += (_, args) =>
            {
                if (!args.DidSizeChange) return;
                var size = AppWindow.Size;
                var targetWidth = Math.Max(size.Width, _minWindowWidthPx);
                var targetHeight = Math.Max(size.Height, _minWindowHeightPx);
                if (targetWidth != size.Width || targetHeight != size.Height)
                {
                    AppWindow.Resize(new SizeInt32(targetWidth, targetHeight));
                }
            };

            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);

            var titleBar = AppWindow.TitleBar;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 71, 85, 105);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 148, 163, 184);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(20, 59, 111, 245);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 30, 64, 175);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(32, 59, 111, 245);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 30, 64, 175);
        }
        catch
        {
            // Window chrome is cosmetic; never let it prevent the app from starting.
        }
    }

    // ---------------------------------------------------------------------
    // Data & rendering
    // ---------------------------------------------------------------------

    private void LoadTasks()
    {
        foreach (var task in _store.Load()) _all.Add(task);
    }

    private bool SaveTasks()
    {
        try
        {
            _store.Save(_all);
            return true;
        }
        catch (Exception ex)
        {
            ShowToast("保存失败：" + ex.Message, canUndo: false, seconds: 6);
            return false;
        }
    }

    private void RefreshAll()
    {
        RefreshTagFilterOptions();
        RefreshView();
        UpdateSidebar();
        UpdateHeader();
        RenderReminderBar();
    }

    // ---------------------------------------------------------------------
    // Tags & tag filters
    // ---------------------------------------------------------------------

    private static bool HasTag(TodoItem task, string? tag) =>
        tag is null || task.Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));

    private bool AddCatalogDefinition(string? rawName, bool predefined)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return false;
        var normalized = TodoItem.NormalizeTags(new[] { rawName });
        if (normalized.Count != 1) return false;
        var name = normalized[0];
        if (_tagCatalog.Any(existing => string.Equals(existing.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        _tagCatalog.Add(new TagDefinition { Name = name, IsPredefined = predefined });
        return true;
    }

    private void LoadTagCatalog()
    {
        _tagCatalog.Clear();
        var raw = _store.GetMeta(TagCatalogMetaKey);
        var needsDefaults = string.IsNullOrWhiteSpace(raw);
        if (!needsDefaults)
        {
            try
            {
                var saved = JsonSerializer.Deserialize<List<TagDefinition>>(raw!);
                if (saved is null)
                {
                    needsDefaults = true;
                }
                else
                {
                    foreach (var definition in saved)
                    {
                        AddCatalogDefinition(definition.Name, definition.IsPredefined);
                    }
                }
            }
            catch (JsonException)
            {
                _tagCatalog.Clear();
                needsDefaults = true;
            }
        }

        var changed = needsDefaults;
        if (needsDefaults)
        {
            foreach (var name in PredefinedTagNames)
            {
                if (AddCatalogDefinition(name, predefined: true)) changed = true;
            }
        }

        // Keep tags imported from older databases, JSON migrations or manual DB edits usable.
        foreach (var task in _all)
        {
            foreach (var tag in task.Tags)
            {
                if (AddCatalogDefinition(tag, predefined: false)) changed = true;
            }
        }

        if (changed)
        {
            try
            {
                SaveTagCatalog();
            }
            catch
            {
                // The catalog will be rebuilt from tasks and predefined names on the next start.
            }
        }
    }

    private void SaveTagCatalog() =>
        _store.SetMeta(TagCatalogMetaKey, JsonSerializer.Serialize(_tagCatalog, TagCatalogJsonOptions));

    private List<string> CollectTags()
    {
        var tags = _tagCatalog.Select(definition => definition.Name).ToList();
        foreach (var task in _all)
        {
            foreach (var tag in task.Tags)
            {
                if (!tags.Any(existing => string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase)))
                {
                    tags.Add(tag);
                }
            }
        }
        return tags;
    }

    private static string? ReconcileTag(string? selected, List<string> tags) =>
        selected is not null && tags.Any(tag => string.Equals(tag, selected, StringComparison.OrdinalIgnoreCase))
            ? selected
            : null;

    private static void PopulateTagFilter(ComboBox combo, string? selected, List<string> tags)
    {
        var options = new List<TagFilterOption> { new("全部标签", null) };
        options.AddRange(tags.Select(tag => new TagFilterOption(tag, tag)));
        combo.DisplayMemberPath = nameof(TagFilterOption.Label);
        combo.ItemsSource = options;
        combo.SelectedIndex = 0;
        if (selected is not null)
        {
            var index = options.FindIndex(option =>
                option.Tag is not null && string.Equals(option.Tag, selected, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) combo.SelectedIndex = index;
        }
    }

    private void RefreshTagFilterOptions()
    {
        if (KanbanTagFilterBox is null || SummaryTagFilterBox is null
            || ListTagFilterBox is null || CalendarTagFilterBox is null)
        {
            return;
        }

        var tags = CollectTags();
        _newTagSelector?.SetOptions(tags);
        _updatingTagFilters = true;
        try
        {
            var hasAssignedTags = _all.Any(t => t.Tags.Count > 0);
            if (!hasAssignedTags)
            {
                // The list/calendar tag controls are hidden when no task carries a tag.
                // Never leave a filter active behind a hidden control.
                _listTag = null;
                _calendarTag = null;
            }
            _kanbanTag = ReconcileTag(_kanbanTag, tags);
            _summaryTag = ReconcileTag(_summaryTag, tags);
            _listTag = ReconcileTag(_listTag, tags);
            _calendarTag = ReconcileTag(_calendarTag, tags);
            PopulateTagFilter(KanbanTagFilterBox, _kanbanTag, tags);
            PopulateTagFilter(SummaryTagFilterBox, _summaryTag, tags);
            PopulateTagFilter(ListTagFilterBox, _listTag, tags);
            PopulateTagFilter(CalendarTagFilterBox, _calendarTag, tags);
            ListTagFilterPanel.Visibility = hasAssignedTags ? Visibility.Visible : Visibility.Collapsed;
            CalendarTagFilterPanel.Visibility = hasAssignedTags ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _updatingTagFilters = false;
        }
        UpdateKanbanResetButton();
    }

    private void TagFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _updatingTagFilters || sender is not ComboBox combo) return;
        var tag = (combo.SelectedItem as TagFilterOption)?.Tag;
        if (ReferenceEquals(combo, KanbanTagFilterBox))
        {
            if (_kanbanTag == tag) return;
            _kanbanTag = tag;
            RefreshKanbanFilteredView();
        }
        else if (ReferenceEquals(combo, SummaryTagFilterBox))
        {
            if (_summaryTag == tag) return;
            _summaryTag = tag;
            if (_view == ViewFilter.Summary) UpdateSummary();
        }
        else if (ReferenceEquals(combo, ListTagFilterBox))
        {
            if (_listTag == tag) return;
            _listTag = tag;
            if (_view is ViewFilter.Today or ViewFilter.All)
            {
                RefreshView();
                UpdateHeader();
            }
        }
        else if (ReferenceEquals(combo, CalendarTagFilterBox))
        {
            if (_calendarTag == tag) return;
            _calendarTag = tag;
            if (_view == ViewFilter.Calendar)
            {
                RefreshView();
                UpdateHeader();
            }
        }
    }

    private async void ManageTags_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await OpenTagManagerDialog();
        }
        catch (Exception ex)
        {
            ShowToast("打开标签管理失败：" + ex.Message, canUndo: false, seconds: 6);
        }
    }

    private async Task OpenTagManagerDialog()
    {
        var intro = new TextBlock
        {
            Text = "新建或编辑任务时，从下拉菜单中选择标签。在这里添加自定义标签或删除已有标签（预设标签也可以删除）；删除标签会同时从所有任务中移除。",
            FontSize = 12.5,
            Foreground = Brush(100, 116, 139),
            TextWrapping = TextWrapping.Wrap,
        };

        var addBox = new TextBox
        {
            PlaceholderText = "输入新标签名称，多个用空格分隔",
            MaxLength = 170,
            Height = 38,
            MinHeight = 38,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(addBox, "NewCatalogTagBox");
        AutomationProperties.SetName(addBox, "新标签名称");

        var addButton = new Button
        {
            Style = (Style)RootGrid.Resources["AccentButtonStyle"],
            Content = "添加",
            Height = 38,
            MinHeight = 38,
            MinWidth = 70,
            Padding = new Thickness(14, 0, 14, 0),
            CornerRadius = new CornerRadius(8),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(addButton, "AddCatalogTagButton");
        AutomationProperties.SetName(addButton, "添加自定义标签");

        var addRow = new Grid { ColumnSpacing = 8 };
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addRow.Children.Add(addBox);
        Grid.SetColumn(addButton, 1);
        addRow.Children.Add(addButton);

        var feedbackText = new TextBlock
        {
            FontSize = 12,
            Foreground = Brush(100, 116, 139),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };

        var catalogTitle = new TextBlock
        {
            Text = "标签库",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brush(123, 135, 155),
        };

        var tagsPanel = new StackPanel { Spacing = 6 };
        var scroll = new ScrollViewer
        {
            Content = tagsPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 300,
        };

        string? pendingDelete = null;

        void SetFeedback(string text, bool error = false)
        {
            feedbackText.Text = text;
            feedbackText.Foreground = error ? Brush(220, 38, 38) : Brush(100, 116, 139);
            feedbackText.Visibility = Visibility.Visible;
        }

        void RebuildRows()
        {
            tagsPanel.Children.Clear();
            if (_tagCatalog.Count == 0)
            {
                tagsPanel.Children.Add(new TextBlock
                {
                    Text = "标签库是空的，在上方添加第一个自定义标签吧。",
                    FontSize = 12.5,
                    Foreground = Brush(148, 163, 184),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(2, 10, 2, 10),
                });
                return;
            }

            foreach (var definition in _tagCatalog.ToList())
            {
                if (pendingDelete is not null
                    && string.Equals(pendingDelete, definition.Name, StringComparison.OrdinalIgnoreCase))
                {
                    var confirmStack = new StackPanel { Spacing = 6 };
                    confirmStack.Children.Add(new TextBlock
                    {
                        Text = $"删除标签「#{definition.Name}」？",
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Brush(153, 27, 27),
                        TextWrapping = TextWrapping.Wrap,
                    });
                    confirmStack.Children.Add(new TextBlock
                    {
                        Text = "它会从所有任务（包括已完成记录）和筛选选项中移除。",
                        FontSize = 11.5,
                        Foreground = Brush(100, 116, 139),
                        TextWrapping = TextWrapping.Wrap,
                    });

                    var confirmButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    var confirm = new Button
                    {
                        Content = "确认删除",
                        Height = 30,
                        MinHeight = 30,
                        Padding = new Thickness(12, 0, 12, 0),
                        CornerRadius = new CornerRadius(8),
                        FontSize = 11.5,
                        Background = Brush(220, 38, 38),
                        Foreground = WhiteBrush,
                        BorderThickness = new Thickness(0),
                    };
                    AutomationProperties.SetAutomationId(confirm, "ConfirmDeleteTagButton");
                    AutomationProperties.SetName(confirm, $"确认删除标签：{definition.Name}");
                    var cancel = new Button
                    {
                        Content = "取消",
                        Height = 30,
                        MinHeight = 30,
                        Padding = new Thickness(12, 0, 12, 0),
                        CornerRadius = new CornerRadius(8),
                        FontSize = 11.5,
                        Background = WhiteBrush,
                        Foreground = Brush(71, 85, 105),
                        BorderBrush = Brush(203, 213, 225),
                        BorderThickness = new Thickness(1),
                    };
                    AutomationProperties.SetAutomationId(cancel, "CancelDeleteTagButton");
                    AutomationProperties.SetName(cancel, $"取消删除标签：{definition.Name}");

                    var confirmTerm = definition;
                    confirm.Click += (_, _) =>
                    {
                        var deletedName = confirmTerm.Name;
                        try
                        {
                            foreach (var task in _all)
                            {
                                if (task.Tags.Any(tag => string.Equals(tag, deletedName, StringComparison.OrdinalIgnoreCase)))
                                {
                                    task.Tags = task.Tags
                                        .Where(tag => !string.Equals(tag, deletedName, StringComparison.OrdinalIgnoreCase))
                                        .ToList();
                                }
                            }
                            _tagCatalog.Remove(confirmTerm);
                            SaveTagCatalog();
                            _store.Save(_all);
                            pendingDelete = null;
                            RefreshAll();
                            RebuildRows();
                            SetFeedback($"已删除标签「#{deletedName}」，相关任务已同步更新。");
                        }
                        catch (Exception ex)
                        {
                            SetFeedback("删除标签失败：" + ex.Message, error: true);
                        }
                    };
                    cancel.Click += (_, _) =>
                    {
                        pendingDelete = null;
                        RebuildRows();
                    };
                    confirmButtons.Children.Add(confirm);
                    confirmButtons.Children.Add(cancel);
                    confirmStack.Children.Add(confirmButtons);
                    tagsPanel.Children.Add(new Border
                    {
                        Background = Brush(254, 242, 242),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(10, 8, 10, 8),
                        Child = confirmStack,
                    });
                    continue;
                }

                var label = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                label.Children.Add(new TextBlock
                {
                    Text = "#" + definition.Name,
                    FontSize = 13.5,
                    Foreground = Brush(51, 65, 85),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 220,
                });
                label.Children.Add(new Border
                {
                    Background = definition.IsPredefined ? AccentSoftBrush : Brush(236, 241, 248),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6, 1, 6, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = definition.IsPredefined ? "预设" : "自定义",
                        FontSize = 10,
                        Foreground = definition.IsPredefined ? AccentBrush : Brush(100, 116, 139),
                    },
                });

                var deleteButton = new Button
                {
                    Style = (Style)RootGrid.Resources["RowIconButtonStyle"],
                    Width = 28,
                    Height = 28,
                    Padding = new Thickness(0),
                    Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
                };
                AutomationProperties.SetAutomationId(deleteButton, "DeleteTagButton");
                AutomationProperties.SetName(deleteButton, $"删除标签：{definition.Name}");
                ToolTipService.SetToolTip(deleteButton, "删除标签");
                var deleteTerm = definition;
                deleteButton.Click += (_, _) =>
                {
                    pendingDelete = deleteTerm.Name;
                    feedbackText.Visibility = Visibility.Collapsed;
                    RebuildRows();
                };

                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(label);
                Grid.SetColumn(deleteButton, 1);
                row.Children.Add(deleteButton);
                tagsPanel.Children.Add(new Border
                {
                    Background = Brush(247, 249, 253),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 6, 6, 6),
                    Child = row,
                });
            }
        }

        void TryAddTags()
        {
            pendingDelete = null;
            if (string.IsNullOrWhiteSpace(addBox.Text))
            {
                SetFeedback("请输入标签名称。", error: true);
                return;
            }
            if (!TodoItem.TryParseTags(addBox.Text, out var parsed, out var error))
            {
                SetFeedback(error ?? "标签格式不正确，请调整后再试。", error: true);
                return;
            }
            var added = new List<string>();
            foreach (var tag in parsed)
            {
                if (AddCatalogDefinition(tag, predefined: false)) added.Add(tag);
            }
            if (added.Count == 0)
            {
                RebuildRows();
                SetFeedback("这些标签已经存在，无需重复添加。", error: true);
                return;
            }
            try
            {
                SaveTagCatalog();
            }
            catch (Exception ex)
            {
                foreach (var tag in added)
                {
                    _tagCatalog.RemoveAll(existing => string.Equals(existing.Name, tag, StringComparison.OrdinalIgnoreCase));
                }
                RebuildRows();
                SetFeedback("保存标签库失败：" + ex.Message, error: true);
                return;
            }
            RefreshTagFilterOptions();
            addBox.Text = string.Empty;
            RebuildRows();
            SetFeedback($"已添加自定义标签：{string.Join("、", added.Select(tag => "#" + tag))}");
        }

        addButton.Click += (_, _) => TryAddTags();
        addBox.KeyDown += (_, args) =>
        {
            if (args.Key != VirtualKey.Enter) return;
            TryAddTags();
            args.Handled = true;
        };
        RebuildRows();

        var panel = new StackPanel { Spacing = 12, MinWidth = 420 };
        panel.Children.Add(intro);
        panel.Children.Add(addRow);
        panel.Children.Add(feedbackText);
        panel.Children.Add(catalogTitle);
        panel.Children.Add(scroll);

        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "管理标签",
            CloseButtonText = "完成",
            Content = panel,
        };
        await dialog.ShowAsync();
    }

    private void RefreshView()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (_view == ViewFilter.Calendar)
        {
            _visible.Clear();
            ListArea.Visibility = Visibility.Collapsed;
            CalendarArea.Visibility = Visibility.Visible;
            KanbanArea.Visibility = Visibility.Collapsed;
            SummaryArea.Visibility = Visibility.Collapsed;
            BuildCalendar();
            return;
        }

        if (_view == ViewFilter.Kanban)
        {
            _visible.Clear();
            ListArea.Visibility = Visibility.Collapsed;
            CalendarArea.Visibility = Visibility.Collapsed;
            KanbanArea.Visibility = Visibility.Visible;
            SummaryArea.Visibility = Visibility.Collapsed;
            RenderKanban();
            return;
        }

        if (_view == ViewFilter.Summary)
        {
            _visible.Clear();
            ListArea.Visibility = Visibility.Collapsed;
            CalendarArea.Visibility = Visibility.Collapsed;
            KanbanArea.Visibility = Visibility.Collapsed;
            SummaryArea.Visibility = Visibility.Visible;
            UpdateSummary();
            return;
        }

        ListArea.Visibility = Visibility.Visible;
        CalendarArea.Visibility = Visibility.Collapsed;
        KanbanArea.Visibility = Visibility.Collapsed;
        SummaryArea.Visibility = Visibility.Collapsed;

        IEnumerable<TodoItem> query = _view switch
        {
            ViewFilter.Today => _all
                .Where(t => !t.IsCompleted && t.DueDate.HasValue && t.DueDate.Value <= today)
                .OrderBy(t => t.DueDate!.Value)
                .ThenByDescending(t => t.Priority)
                .ThenByDescending(t => t.CreatedAt),
            ViewFilter.All => _all
                .Where(t => !t.IsCompleted)
                .OrderBy(t => t.DueDate.HasValue ? 0 : 1)
                .ThenBy(t => t.DueDate ?? DateOnly.MaxValue)
                .ThenByDescending(t => t.Priority)
                .ThenByDescending(t => t.CreatedAt),
            _ => Enumerable.Empty<TodoItem>(),
        };
        if (_listTag is not null)
        {
            query = query.Where(t => HasTag(t, _listTag));
        }

        _visible.Clear();
        foreach (var task in query) _visible.Add(task);

        if (_visible.Count == 0)
        {
            switch (_view)
            {
                case ViewFilter.Today:
                    EmptyIcon.Glyph = "\uE73E";
                    EmptyTitle.Text = _listTag is null ? "今天没有待办" : "今天没有符合标签的任务";
                    EmptySubtitle.Text = _listTag is null
                        ? "享受当下，或者在上方添加一个新的小目标。"
                        : $"没有标记「#{_listTag}」的今日任务，换个标签或添加一个带有该标签的任务吧。";
                    break;
                case ViewFilter.All:
                    EmptyIcon.Glyph = "\uE8FD";
                    EmptyTitle.Text = _listTag is null ? "清单是空的" : "没有符合标签的待办";
                    EmptySubtitle.Text = _listTag is null
                        ? "在上方输入框写下第一件要做的事吧。"
                        : $"没有标记「#{_listTag}」的未完成任务，换个标签或为任务添加这个标签吧。";
                    break;
            }
            EmptyState.Visibility = Visibility.Visible;
        }
        else
        {
            EmptyState.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateDailyPoem(DateOnly date)
    {
        var poem = DailyPoemLibrary.ForDate(date);
        PoemTitleText.Text = $"《{poem.Title}》";
        PoemAuthorText.Text = $"{poem.Dynasty} · {poem.Author}";
        PoemContentText.Text = poem.Content;
    }

    private void UpdateSidebar()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var todays = _all.Where(t => t.DueDate == today).ToList();
        var done = todays.Count(t => t.IsCompleted);
        var total = todays.Count;
        TodayProgress.Maximum = Math.Max(1, total);
        TodayProgress.Value = done;
        ProgressHint.Text = total == 0
            ? "今天还没有任务"
            : done == total
                ? "太棒了，今日任务全部完成"
                : done == 0
                    ? "开始完成今天的第一项吧"
                    : "继续完成今天的小目标";
    }

    private void UpdateHeader()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        UpdateDailyPoem(today);
        switch (_view)
        {
            case ViewFilter.Today:
            {
                var active = _all.Where(t => !t.IsCompleted && t.DueDate.HasValue && t.DueDate.Value <= today).ToList();
                var overdue = active.Count(t => t.DueDate!.Value < today);
                ViewTitle.Text = "今天";
                if (active.Count == 0)
                {
                    ViewSubtitle.Text = $"{TodayLabel(today)} · 今天没有待办事项";
                }
                else if (overdue > 0)
                {
                    ViewSubtitle.Text = $"{TodayLabel(today)} · 有逾期待办，优先处理已过期的任务";
                }
                else
                {
                    ViewSubtitle.Text = $"{TodayLabel(today)} · 今天还有待办，按自己的节奏来";
                }
                break;
            }
            case ViewFilter.All:
            {
                var activeCount = _all.Count(t => !t.IsCompleted);
                ViewTitle.Text = "全部";
                ViewSubtitle.Text = activeCount == 0
                    ? "清单还是空的，从第一件小事开始吧"
                    : "所有未完成任务";
                break;
            }
            case ViewFilter.Calendar:
            {
                ViewTitle.Text = "日历";
                ViewSubtitle.Text = $"{_calendarMonth.Year}年{_calendarMonth.Month}月 · 点击日期查看当天任务";
                break;
            }
            case ViewFilter.Kanban:
            {
                ViewTitle.Text = "看板";
                ViewSubtitle.Text = "按进展管理任务 · 可拖动卡片调整进展";
                break;
            }
            case ViewFilter.Summary:
            {
                ViewTitle.Text = "总结";
                ViewSubtitle.Text = "查看指定时间段内新建与完成任务的变化趋势";
                break;
            }
        }
    }

    private static string TodayLabel(DateOnly today)
    {
        var now = DateTime.Today;
        var weekday = ChineseWeekdays[(int)now.DayOfWeek];
        return $"{today.Month}月{today.Day}日 {weekday}";
    }

    private void UpdateGreeting()
    {
        GreetingText.Text = DateTime.Now.Hour switch
        {
            < 5 => "夜深了，注意休息。",
            < 9 => "早上好，新的一天开始了。",
            < 12 => "上午好，保持专注。",
            < 14 => "中午好，休息一下再出发。",
            < 18 => "下午好，继续加油。",
            _ => "晚上好，今天也从容一点。",
        };
    }

    private void SetView(ViewFilter view)
    {
        _view = view;
        UpdateNavStyles();
        RefreshView();
        UpdateSidebar();
        UpdateHeader();
    }

    private void UpdateNavStyles()
    {
        ApplyNavStyle(NavToday, _view == ViewFilter.Today);
        ApplyNavStyle(NavCalendar, _view == ViewFilter.Calendar);
        ApplyNavStyle(NavKanban, _view == ViewFilter.Kanban);
        ApplyNavStyle(NavAll, _view == ViewFilter.All);
        ApplyNavStyle(NavSummary, _view == ViewFilter.Summary);
    }

    private static void ApplyNavStyle(Button button, bool active)
    {
        button.Background = active ? NavActiveBackground : TransparentBrush;
        button.Foreground = active ? NavActiveForeground : NavInactiveForeground;
        button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
    }

    // ---------------------------------------------------------------------
    // Navigation
    // ---------------------------------------------------------------------

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        SetView(tag switch
        {
            "Calendar" => ViewFilter.Calendar,
            "Kanban" => ViewFilter.Kanban,
            "All" => ViewFilter.All,
            "Summary" => ViewFilter.Summary,
            _ => ViewFilter.Today,
        });
    }

    // ---------------------------------------------------------------------
    // Adding tasks
    // ---------------------------------------------------------------------

    private void NewTaskBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready) return;
        AddButton.IsEnabled = !string.IsNullOrWhiteSpace(NewTaskBox.Text);
    }

    private void NewTaskBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        AddTask();
        e.Handled = true;
    }

    private void AddButton_Click(object sender, RoutedEventArgs e) => AddTask();

    private void TodayChip_Click(object sender, RoutedEventArgs e)
    {
        if (TodayChip.IsChecked == true)
        {
            TomorrowChip.IsChecked = false;
            NewDatePicker.Date = null;
            _newDueDate = DateOnly.FromDateTime(DateTime.Today);
        }
        else if (TomorrowChip.IsChecked != true)
        {
            _newDueDate = null;
        }
    }

    private void TomorrowChip_Click(object sender, RoutedEventArgs e)
    {
        if (TomorrowChip.IsChecked == true)
        {
            TodayChip.IsChecked = false;
            NewDatePicker.Date = null;
            _newDueDate = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
        }
        else if (TodayChip.IsChecked != true)
        {
            _newDueDate = null;
        }
    }

    private void NewDatePicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!_ready) return;
        if (args.NewDate.HasValue)
        {
            _newDueDate = DateOnly.FromDateTime(args.NewDate.Value.DateTime);
            TodayChip.IsChecked = false;
            TomorrowChip.IsChecked = false;
        }
    }

    private void AddTask()
    {
        var title = NewTaskBox.Text.Trim();
        if (string.IsNullOrEmpty(title)) return;
        var tags = _newTagSelector?.SelectedTags.ToList() ?? new List<string>();
        var recurrence = NewRepeatBox.SelectedIndex is >= 0 and <= 5
            ? (RecurrenceType)NewRepeatBox.SelectedIndex
            : RecurrenceType.None;

        // While looking at "Today", the Kanban board or a calendar day, a new task without an
        // explicit date is scheduled for that day, so it appears in the current view.
        if ((_view == ViewFilter.Today || _view == ViewFilter.Kanban) && _newDueDate is null)
        {
            _newDueDate = DateOnly.FromDateTime(DateTime.Today);
        }
        else if (_view == ViewFilter.Calendar && _newDueDate is null)
        {
            _newDueDate = _selectedCalendarDate;
        }
        if (recurrence != RecurrenceType.None && _newDueDate is null)
        {
            _newDueDate = DateOnly.FromDateTime(DateTime.Today);
        }

        var now = DateTime.Now;
        var task = new TodoItem
        {
            Title = title,
            DueDate = _newDueDate,
            Priority = NewPriorityBox.SelectedIndex is >= 0 and <= 3 ? NewPriorityBox.SelectedIndex : 0,
            CreatedAt = now,
            ManualOrder = _all.Count == 0 ? 0 : _all.Max(t => t.ManualOrder) + 1,
            Recurrence = recurrence,
            RecurrenceSeriesId = recurrence == RecurrenceType.None ? null : Guid.NewGuid().ToString("N"),
            IsRecurrenceGenerated = false,
            Tags = tags,
        };
        // A brand-new task whose default reminder time has already passed should not immediately
        // ping the user; an explicitly scheduled future reminder still fires normally.
        if (task.ReminderAt.HasValue && task.ReminderAt.Value <= now)
        {
            task.ReminderNotifiedAt = now;
        }
        _all.Add(task);

        SaveTasks();
        RefreshAll();

        // Reset the composer.
        _newDueDate = null;
        NewTaskBox.Text = string.Empty;
        TodayChip.IsChecked = false;
        TomorrowChip.IsChecked = false;
        NewDatePicker.Date = null;
        NewPriorityBox.SelectedIndex = 0;
        NewRepeatBox.SelectedIndex = 0;
        _newTagSelector?.ClearSelection();
        AddButton.IsEnabled = false;
        NewTaskBox.Focus(FocusState.Programmatic);

        if (_view == ViewFilter.Calendar)
        {
            if (task.DueDate != _selectedCalendarDate)
            {
                var due = task.DueDate!.Value;
                ShowToast($"已安排到 {due.Month}月{due.Day}日，点击日历上的日期即可查看", canUndo: false, seconds: 3);
            }
            else if (!HasTag(task, _calendarTag))
            {
                ShowToast("已添加任务，但被当前标签筛选隐藏", canUndo: false, seconds: 3);
            }
        }
        else if (_view == ViewFilter.Kanban)
        {
            if (!MatchesKanbanFilters(task))
            {
                ShowToast("已添加任务，但被当前筛选条件隐藏", canUndo: false, seconds: 3);
            }
        }
        else if (_view is ViewFilter.Today or ViewFilter.All)
        {
            if (_listTag is not null && !HasTag(task, _listTag))
            {
                ShowToast("已添加任务，但被当前标签筛选隐藏", canUndo: false, seconds: 3);
            }
            else if (!_visible.Contains(task))
            {
                ShowToast("已添加到清单，可在「全部」中查看", canUndo: false, seconds: 3);
            }
        }
        else if (!_visible.Contains(task))
        {
            ShowToast("已添加到清单，可在「全部」中查看", canUndo: false, seconds: 3);
        }
    }

    // ---------------------------------------------------------------------
    // Calendar view
    // ---------------------------------------------------------------------

    private void CalendarPrev_Click(object sender, RoutedEventArgs e) => ShiftCalendarMonth(-1);

    private void CalendarNext_Click(object sender, RoutedEventArgs e) => ShiftCalendarMonth(1);

    private void ShiftCalendarMonth(int delta)
    {
        _calendarMonth = _calendarMonth.AddMonths(delta);
        var daysInMonth = DateTime.DaysInMonth(_calendarMonth.Year, _calendarMonth.Month);
        _selectedCalendarDate = new DateOnly(
            _calendarMonth.Year,
            _calendarMonth.Month,
            Math.Min(_selectedCalendarDate.Day, daysInMonth));
        RefreshView();
        UpdateHeader();
    }

    private void CalendarToday_Click(object sender, RoutedEventArgs e)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        _calendarMonth = new DateOnly(today.Year, today.Month, 1);
        _selectedCalendarDate = today;
        RefreshView();
        UpdateHeader();
    }

    private void CalendarDay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DateOnly date }) return;
        _selectedCalendarDate = date;
        if (date.Year != _calendarMonth.Year || date.Month != _calendarMonth.Month)
        {
            _calendarMonth = new DateOnly(date.Year, date.Month, 1);
        }
        RefreshView();
        UpdateHeader();
    }

    private List<TodoItem> TasksOn(DateOnly date) =>
        _all
            .Where(t => t.DueDate == date && HasTag(t, _calendarTag))
            .OrderBy(t => t.IsCompleted ? 1 : 0)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.CreatedAt)
            .ToList();

    private void BuildCalendar()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var first = new DateOnly(_calendarMonth.Year, _calendarMonth.Month, 1);

        CalendarMonthTitle.Text = $"{first.Year}年{first.Month}月";
        CalendarTodayBadge.Visibility =
            first.Year == today.Year && first.Month == today.Month
                ? Visibility.Visible
                : Visibility.Collapsed;

        CalendarWeekHeader.Children.Clear();
        CalendarWeekHeader.ColumnDefinitions.Clear();
        CalendarDaysGrid.Children.Clear();
        CalendarDaysGrid.ColumnDefinitions.Clear();
        CalendarDaysGrid.RowDefinitions.Clear();

        const string weekdayLabels = "一二三四五六日";
        for (var c = 0; c < 7; c++)
        {
            CalendarWeekHeader.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star),
            });
            CalendarDaysGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star),
            });
            var weekdayLabel = new TextBlock
            {
                Text = weekdayLabels[c].ToString(),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = CalendarWeekdayBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(weekdayLabel, c);
            CalendarWeekHeader.Children.Add(weekdayLabel);
        }
        for (var r = 0; r < 6; r++)
        {
            CalendarDaysGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(1, GridUnitType.Star),
            });
        }

        var dayStyle = (Style)RootGrid.Resources["CalendarDayButtonStyle"];
        var offset = ((int)first.DayOfWeek + 6) % 7; // Monday-first grid
        var start = first.AddDays(-offset);

        for (var i = 0; i < 42; i++)
        {
            var date = start.AddDays(i);
            var inMonth = date.Year == first.Year && date.Month == first.Month;
            var isToday = date == today;
            var selected = date == _selectedCalendarDate;
            var dayTasks = TasksOn(date);

            var button = new Button
            {
                Style = dayStyle,
                Tag = date,
                Background = selected ? AccentBrush : isToday ? AccentSoftBrush : TransparentBrush,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            AutomationProperties.SetAutomationId(button, $"CalendarDay_{date:yyyyMMdd}");
            AutomationProperties.SetName(
                button,
                isToday
                    ? $"{date.Year}年{date.Month}月{date.Day}日 今天，{dayTasks.Count} 项任务"
                    : $"{date.Year}年{date.Month}月{date.Day}日，{dayTasks.Count} 项任务");
            ToolTipService.SetToolTip(
                button,
                dayTasks.Count == 0
                    ? $"{date.Month}月{date.Day}日 · 暂无任务"
                    : $"{date.Month}月{date.Day}日 · {dayTasks.Count} 项任务");
            button.Click += CalendarDay_Click;

            var cell = new Grid
            {
                Padding = new Thickness(8, 4, 6, 4),
                VerticalAlignment = VerticalAlignment.Center,
            };
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) });
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) });

            var dayNumber = new TextBlock
            {
                Text = date.Day.ToString(),
                FontSize = 13,
                FontWeight = selected || isToday ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = selected
                    ? WhiteBrush
                    : isToday
                        ? AccentBrush
                        : inMonth
                            ? CalendarDayTextBrush
                            : CalendarMutedTextBrush,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };
            cell.Children.Add(dayNumber);

            var dots = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 3,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 0),
                Opacity = inMonth ? 1.0 : 0.55,
            };
            foreach (var task in dayTasks.Take(4))
            {
                var dotBrush = selected
                    ? task.IsCompleted ? DotSelectedDoneBrush : WhiteBrush
                    : task.IsCompleted
                        ? DotDoneBrush
                        : task.Priority switch
                        {
                            3 => DotHighBrush,
                            2 => DotMediumBrush,
                            1 => DotLowBrush,
                            _ => DotNoneBrush,
                        };
                dots.Children.Add(new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Fill = dotBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
            if (dayTasks.Count > 4)
            {
                dots.Children.Add(new TextBlock
                {
                    Text = $"+{dayTasks.Count - 4}",
                    FontSize = 9,
                    Foreground = selected ? WhiteBrush : DotNoneBrush,
                    Margin = new Thickness(1, -2, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            Grid.SetRow(dots, 1);
            cell.Children.Add(dots);
            button.Content = cell;
            Grid.SetRow(button, i / 7);
            Grid.SetColumn(button, i % 7);
            CalendarDaysGrid.Children.Add(button);
        }

        UpdateAgenda();
    }

    private void UpdateAgenda()
    {
        var date = _selectedCalendarDate;
        var dayTasks = TasksOn(date);

        _agendaTasks.Clear();
        foreach (var task in dayTasks) _agendaTasks.Add(task);

        AgendaDateTitle.Text = $"{date.Month}月{date.Day}日";
        var weekday = ChineseWeekdays[(int)date.DayOfWeek];
        var today = DateOnly.FromDateTime(DateTime.Today);
        var relative = date == today
            ? "今天"
            : date == today.AddDays(1)
                ? "明天"
                : date == today.AddDays(-1)
                    ? "昨天"
                    : null;
        AgendaDateSubtitle.Text = relative is null ? weekday : $"{weekday} · {relative}";
        AgendaEmptyTitle.Text = _calendarTag is null ? "这一天还没有任务" : "这一天没有符合标签的任务";
        AgendaEmptySubtitle.Text = _calendarTag is null
            ? "在顶部输入框添加，\n默认安排在这一天。"
            : $"没有标记「#{_calendarTag}」的任务，换个标签或在编辑任务时添加这个标签吧。";
        AgendaEmpty.Visibility = dayTasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------------------------------------------------------------------
    // Kanban board
    // ---------------------------------------------------------------------

    private static string SortSettingKey(TaskProgress status) => status switch
    {
        TaskProgress.Todo => "kanban_sort_todo",
        TaskProgress.InProgress => "kanban_sort_doing",
        _ => "kanban_sort_done",
    };

    private static KanbanSortMode ParseSortMode(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "created" => KanbanSortMode.Created,
        "priority" => KanbanSortMode.Priority,
        _ => KanbanSortMode.Manual,
    };

    private static string SortModeValue(KanbanSortMode mode) => mode switch
    {
        KanbanSortMode.Created => "created",
        KanbanSortMode.Priority => "priority",
        _ => "manual",
    };

    private void LoadKanbanSettings()
    {
        _todoSort = ParseSortMode(_store.GetMeta(SortSettingKey(TaskProgress.Todo)));
        _doingSort = ParseSortMode(_store.GetMeta(SortSettingKey(TaskProgress.InProgress)));
        _doneSort = ParseSortMode(_store.GetMeta(SortSettingKey(TaskProgress.Done)));
        TodoSortBox.SelectedIndex = (int)_todoSort;
        DoingSortBox.SelectedIndex = (int)_doingSort;
        DoneSortBox.SelectedIndex = (int)_doneSort;
    }

    private KanbanSortMode SortModeFor(TaskProgress status) => status switch
    {
        TaskProgress.Todo => _todoSort,
        TaskProgress.InProgress => _doingSort,
        _ => _doneSort,
    };

    private static string ProgressTitle(TaskProgress status) => status switch
    {
        TaskProgress.Todo => "待办",
        TaskProgress.InProgress => "进行中",
        _ => "已完成",
    };

    private bool MatchesKanbanFilters(TodoItem task)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (!HasTag(task, _kanbanTag)) return false;
        switch (_kanbanDueFilter)
        {
            case KanbanDueFilter.Today:
                if (task.DueDate != today) return false;
                break;
            case KanbanDueFilter.Overdue:
                if (!task.DueDate.HasValue || task.DueDate.Value >= today || task.IsCompleted) return false;
                break;
            case KanbanDueFilter.Tomorrow:
                if (task.DueDate != today.AddDays(1)) return false;
                break;
            case KanbanDueFilter.Next7Days:
                if (!task.DueDate.HasValue || task.DueDate.Value <= today || task.DueDate.Value > today.AddDays(7)) return false;
                break;
            case KanbanDueFilter.NoDate:
                if (task.DueDate.HasValue) return false;
                break;
        }

        var requiredPriority = _kanbanPriorityFilter switch
        {
            KanbanPriorityFilter.High => 3,
            KanbanPriorityFilter.Medium => 2,
            KanbanPriorityFilter.Low => 1,
            KanbanPriorityFilter.None => 0,
            _ => -1,
        };
        if (requiredPriority >= 0 && task.Priority != requiredPriority) return false;

        if (_kanbanCreatedFilter != KanbanCreatedFilter.All)
        {
            var created = DateOnly.FromDateTime(task.CreatedAt);
            var minDate = _kanbanCreatedFilter switch
            {
                KanbanCreatedFilter.Today => today,
                KanbanCreatedFilter.Last7Days => today.AddDays(-6),
                KanbanCreatedFilter.Last30Days => today.AddDays(-29),
                _ => DateOnly.MinValue,
            };
            if (created < minDate || created > today) return false;
        }

        if (!string.IsNullOrEmpty(_kanbanSearch))
        {
            var comparison = StringComparison.OrdinalIgnoreCase;
            var search = _kanbanSearch.TrimStart('#');
            if (string.IsNullOrEmpty(search)) return true;
            if (task.Title.IndexOf(_kanbanSearch, comparison) < 0
                && task.Notes.IndexOf(_kanbanSearch, comparison) < 0
                && !task.Tags.Any(tag => tag.IndexOf(search, comparison) >= 0))
            {
                return false;
            }
        }
        return true;
    }

    private void KanbanFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _updatingKanbanFilters || sender is not ComboBox combo || combo.SelectedIndex < 0) return;
        if (ReferenceEquals(combo, KanbanDueFilterBox))
        {
            _kanbanDueFilter = (KanbanDueFilter)combo.SelectedIndex;
        }
        else if (ReferenceEquals(combo, KanbanPriorityFilterBox))
        {
            _kanbanPriorityFilter = (KanbanPriorityFilter)combo.SelectedIndex;
        }
        else if (ReferenceEquals(combo, KanbanCreatedFilterBox))
        {
            _kanbanCreatedFilter = (KanbanCreatedFilter)combo.SelectedIndex;
        }
        else
        {
            return;
        }
        RefreshKanbanFilteredView();
    }

    private void KanbanSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready || _updatingKanbanFilters) return;
        _kanbanSearch = KanbanSearchBox.Text.Trim();
        RefreshKanbanFilteredView();
    }

    private void KanbanReset_Click(object sender, RoutedEventArgs e)
    {
        _updatingKanbanFilters = true;
        _updatingTagFilters = true;
        try
        {
            KanbanDueFilterBox.SelectedIndex = (int)KanbanDueFilter.Today;
            KanbanPriorityFilterBox.SelectedIndex = (int)KanbanPriorityFilter.All;
            KanbanCreatedFilterBox.SelectedIndex = (int)KanbanCreatedFilter.All;
            KanbanTagFilterBox.SelectedIndex = 0;
            KanbanSearchBox.Text = string.Empty;
            _kanbanDueFilter = KanbanDueFilter.Today;
            _kanbanPriorityFilter = KanbanPriorityFilter.All;
            _kanbanCreatedFilter = KanbanCreatedFilter.All;
            _kanbanTag = null;
            _kanbanSearch = string.Empty;
        }
        finally
        {
            _updatingKanbanFilters = false;
            _updatingTagFilters = false;
        }
        RefreshKanbanFilteredView();
    }

    private void RefreshKanbanFilteredView()
    {
        UpdateKanbanResetButton();
        if (_view != ViewFilter.Kanban) return;
        RenderKanban();
        UpdateHeader();
    }

    private void UpdateKanbanResetButton()
    {
        if (KanbanResetButton is null) return;
        KanbanResetButton.IsEnabled = _kanbanDueFilter != KanbanDueFilter.Today
            || _kanbanPriorityFilter != KanbanPriorityFilter.All
            || _kanbanCreatedFilter != KanbanCreatedFilter.All
            || _kanbanTag is not null
            || !string.IsNullOrEmpty(_kanbanSearch);
    }

    private List<TodoItem> GetKanbanTasks(TaskProgress status, KanbanSortMode mode, bool applyFilters = true)
    {
        var query = _all.Where(t => t.Progress == status);
        if (applyFilters) query = query.Where(MatchesKanbanFilters);
        query = mode switch
        {
            KanbanSortMode.Created => query
                .OrderByDescending(t => t.CreatedAt)
                .ThenBy(t => t.Id, StringComparer.Ordinal),
            KanbanSortMode.Priority => query
                .OrderByDescending(t => t.Priority)
                .ThenByDescending(t => t.CreatedAt)
                .ThenBy(t => t.Id, StringComparer.Ordinal),
            _ => query
                .OrderBy(t => t.ManualOrder)
                .ThenByDescending(t => t.CreatedAt)
                .ThenBy(t => t.Id, StringComparer.Ordinal),
        };
        return query.ToList();
    }

    private void KanbanSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || sender is not ComboBox combo || combo.SelectedIndex < 0) return;
        var mode = (KanbanSortMode)combo.SelectedIndex;
        TaskProgress status;
        if (ReferenceEquals(combo, TodoSortBox))
        {
            if (_todoSort == mode) return;
            _todoSort = mode;
            status = TaskProgress.Todo;
        }
        else if (ReferenceEquals(combo, DoingSortBox))
        {
            if (_doingSort == mode) return;
            _doingSort = mode;
            status = TaskProgress.InProgress;
        }
        else if (ReferenceEquals(combo, DoneSortBox))
        {
            if (_doneSort == mode) return;
            _doneSort = mode;
            status = TaskProgress.Done;
        }
        else
        {
            return;
        }

        try
        {
            _store.SetMeta(SortSettingKey(status), SortModeValue(mode));
        }
        catch (Exception ex)
        {
            ShowToast("保存排序设置失败：" + ex.Message, canUndo: false, seconds: 5);
        }
        RenderKanban();
    }

    private void RenderKanban()
    {
        RenderKanbanColumn(TodoCardsPanel, TodoColumnCount, TaskProgress.Todo, _todoSort);
        RenderKanbanColumn(DoingCardsPanel, DoingColumnCount, TaskProgress.InProgress, _doingSort);
        RenderKanbanColumn(DoneCardsPanel, DoneColumnCount, TaskProgress.Done, _doneSort);
    }

    private void RenderKanbanColumn(StackPanel panel, TextBlock countText, TaskProgress status, KanbanSortMode mode)
    {
        var tasks = GetKanbanTasks(status, mode);
        countText.Text = tasks.Count.ToString();
        panel.Children.Clear();
        if (tasks.Count == 0)
        {
            panel.Children.Add(CreateKanbanEmptyState(status));
            return;
        }

        for (var i = 0; i < tasks.Count; i++)
        {
            panel.Children.Add(CreateKanbanCard(tasks[i], status, mode, i, tasks.Count));
        }
    }

    private static Border CreateKanbanEmptyState(TaskProgress status)
    {
        var stack = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new TextBlock
        {
            Text = status switch
            {
                TaskProgress.Todo => "没有符合条件的待办",
                TaskProgress.InProgress => "没有符合条件的进行中任务",
                _ => "没有符合条件的已完成任务",
            },
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = KanbanMutedBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        stack.Children.Add(new TextBlock
        {
            Text = "调整筛选条件，或拖动卡片到这里",
            FontSize = 11,
            Foreground = DotNoneBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        return new Border
        {
            Background = WhiteBrush,
            CornerRadius = new CornerRadius(10),
            BorderBrush = KanbanPlaceholderBorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 22, 10, 22),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = stack,
        };
    }

    private Border CreateKanbanCard(TodoItem task, TaskProgress columnStatus, KanbanSortMode sortMode, int index, int count)
    {
        var card = new Border
        {
            Tag = task,
            CanDrag = true,
            AllowDrop = true,
            Background = WhiteBrush,
            CornerRadius = new CornerRadius(10),
            BorderBrush = KanbanCardBorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 9, 10, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        card.DragStarting += KanbanCard_DragStarting;
        card.DragOver += KanbanCard_DragOver;
        card.Drop += KanbanCard_Drop;
        card.IsDoubleTapEnabled = true;
        card.DoubleTapped += TaskCard_DoubleTapped;
        ToolTipService.SetToolTip(card, "双击打开任务详情");

        var body = new StackPanel { Spacing = 4 };
        var top = new Grid { ColumnSpacing = 6 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var check = new Button
        {
            Style = (Style)RootGrid.Resources["CheckButtonStyle"],
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(0),
            Tag = task,
            VerticalAlignment = VerticalAlignment.Top,
        };
        AutomationProperties.SetName(check, $"切换完成：{task.Title}");
        ToolTipService.SetToolTip(check, "标记完成 / 取消完成");
        check.Click += ToggleComplete_Click;
        var checkVisual = new Grid { Width = 18, Height = 18 };
        checkVisual.Children.Add(new Ellipse
        {
            Fill = task.CircleFill,
            Stroke = task.CircleStroke,
            StrokeThickness = 2,
        });
        checkVisual.Children.Add(new FontIcon
        {
            Glyph = "\uE73E",
            FontSize = 9,
            Foreground = WhiteBrush,
            Visibility = task.CheckVisibility,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        check.Content = checkVisual;
        top.Children.Add(check);

        var title = new TextBlock
        {
            Text = task.Title,
            FontSize = 13.5,
            Foreground = task.TitleForeground,
            TextWrapping = TextWrapping.Wrap,
            TextDecorations = task.TitleDecorations,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0),
        };
        Grid.SetColumn(title, 1);
        top.Children.Add(title);
        body.Children.Add(top);

        var hasMeta = task.PriorityVisibility == Visibility.Visible
            || task.DueDate.HasValue
            || task.ReminderVisibility == Visibility.Visible
            || task.RecurrenceVisibility == Visibility.Visible
            || task.NotesVisibility == Visibility.Visible;
        if (hasMeta)
        {
            var meta = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Margin = new Thickness(2, 0, 0, 0),
            };
            meta.Children.Add(new FontIcon
            {
                Glyph = "\uE7C1",
                FontSize = 12,
                Foreground = task.PriorityBrush,
                Visibility = task.PriorityVisibility,
                VerticalAlignment = VerticalAlignment.Center,
            });
            if (task.DueDate.HasValue)
            {
                meta.Children.Add(new Border
                {
                    Background = task.DueBackground,
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = task.DueText,
                        FontSize = 11,
                        Foreground = task.DueForeground,
                    },
                });
            }
            if (task.ReminderVisibility == Visibility.Visible)
            {
                var bell = new FontIcon
                {
                    Glyph = "\uEA8F",
                    FontSize = 10,
                    Foreground = DotNoneBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                ToolTipService.SetToolTip(bell, task.ReminderText);
                meta.Children.Add(bell);
            }
            if (task.RecurrenceVisibility == Visibility.Visible)
            {
                var repeatIcon = new FontIcon
                {
                    Glyph = "\uE8EE",
                    FontSize = 11,
                    Foreground = DotNoneBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                ToolTipService.SetToolTip(repeatIcon, "重复：" + task.RecurrenceLabel);
                meta.Children.Add(repeatIcon);
            }
            if (task.NotesVisibility == Visibility.Visible)
            {
                var noteIcon = new FontIcon
                {
                    Glyph = "\uE70B",
                    FontSize = 11,
                    Foreground = DotNoneBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                ToolTipService.SetToolTip(noteIcon, "有备注");
                meta.Children.Add(noteIcon);
            }
            body.Children.Add(meta);
        }

        if (task.Tags.Count > 0)
        {
            body.Children.Add(new TextBlock
            {
                Text = task.TagsText,
                FontSize = 11,
                Foreground = TagTextBrush,
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 0, 0),
            });
        }

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        if (sortMode == KanbanSortMode.Manual)
        {
            actions.Children.Add(CreateKanbanIconButton("\uE70E", $"上移：{task.Title}", index > 0, KanbanMoveUp_Click, task));
            actions.Children.Add(CreateKanbanIconButton("\uE70D", $"下移：{task.Title}", index < count - 1, KanbanMoveDown_Click, task));
        }
        if (columnStatus == TaskProgress.Todo)
        {
            actions.Children.Add(CreateKanbanIconButton("\uE768", $"移到进行中：{task.Title}", true, KanbanStart_Click, task, AccentBrush));
        }
        else if (columnStatus == TaskProgress.InProgress)
        {
            actions.Children.Add(CreateKanbanIconButton("\uE769", $"退回待办：{task.Title}", true, KanbanPause_Click, task, DotMediumBrush));
        }
        actions.Children.Add(CreateKanbanIconButton("\uE70F", $"看板编辑：{task.Title}", true, EditTask_Click, task));
        actions.Children.Add(CreateKanbanIconButton("\uE74D", $"看板删除：{task.Title}", true, DeleteTask_Click, task));
        body.Children.Add(actions);

        card.Child = body;
        return card;
    }

    private Button CreateKanbanIconButton(
        string glyph,
        string name,
        bool enabled,
        RoutedEventHandler handler,
        TodoItem task,
        SolidColorBrush? foreground = null)
    {
        var button = new Button
        {
            Style = (Style)RootGrid.Resources["RowIconButtonStyle"],
            Width = 26,
            Height = 26,
            Padding = new Thickness(0),
            Tag = task,
            IsEnabled = enabled,
            Content = new FontIcon { Glyph = glyph, FontSize = 11 },
        };
        if (foreground is not null) button.Foreground = foreground;
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += handler;
        return button;
    }

    private void KanbanCard_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (sender is not FrameworkElement { Tag: TodoItem task }) return;
        _draggedTask = task;
        args.AllowedOperations = DataPackageOperation.Move;
        args.Data.RequestedOperation = DataPackageOperation.Move;
        args.Data.SetText(task.Id);
    }

    private void KanbanCard_DragOver(object sender, DragEventArgs e)
    {
        if (_draggedTask is null || sender is not FrameworkElement { Tag: TodoItem target }) return;
        if (ReferenceEquals(_draggedTask, target)) return;
        e.AcceptedOperation = DataPackageOperation.Move;
        e.DragUIOverride.Caption = $"移到「{ProgressTitle(target.Progress)}」";
        e.DragUIOverride.IsCaptionVisible = true;
        e.Handled = true;
    }

    private void KanbanColumn_DragOver(object sender, DragEventArgs e)
    {
        if (_draggedTask is null || sender is not FrameworkElement { Tag: TaskProgress status }) return;
        e.AcceptedOperation = DataPackageOperation.Move;
        e.DragUIOverride.Caption = $"移到「{ProgressTitle(status)}」";
        e.DragUIOverride.IsCaptionVisible = true;
        e.Handled = true;
    }

    private void KanbanCard_Drop(object sender, DragEventArgs e)
    {
        if (_draggedTask is null || sender is not FrameworkElement { Tag: TodoItem target }) return;
        var task = _draggedTask;
        _draggedTask = null;
        var element = (UIElement)sender;
        var after = e.GetPosition(element).Y > ((FrameworkElement)sender).ActualHeight / 2;
        HandleKanbanDrop(task, target.Progress, target, after);
        e.Handled = true;
    }

    private void KanbanColumn_Drop(object sender, DragEventArgs e)
    {
        if (_draggedTask is null || sender is not FrameworkElement { Tag: TaskProgress status }) return;
        var task = _draggedTask;
        _draggedTask = null;
        HandleKanbanDrop(task, status, null, true);
        e.Handled = true;
    }

    private void HandleKanbanDrop(TodoItem task, TaskProgress targetStatus, TodoItem? targetTask, bool after)
    {
        var sourceStatus = task.Progress;
        var targetMode = SortModeFor(targetStatus);

        if (sourceStatus == targetStatus)
        {
            if (targetMode != KanbanSortMode.Manual) return;
            var ordered = GetKanbanTasks(targetStatus, KanbanSortMode.Manual, applyFilters: false);
            for (var i = 0; i < ordered.Count; i++) ordered[i].ManualOrder = i;
            var oldIndex = ordered.IndexOf(task);
            if (oldIndex < 0) return;

            if (targetTask is null)
            {
                ordered.RemoveAt(oldIndex);
                ordered.Add(task);
            }
            else
            {
                if (ReferenceEquals(task, targetTask)) return;
                var targetIndex = ordered.IndexOf(targetTask);
                if (targetIndex < 0) return;
                ordered.RemoveAt(oldIndex);
                if (oldIndex < targetIndex) targetIndex--;
                var insertIndex = Math.Clamp(after ? targetIndex + 1 : targetIndex, 0, ordered.Count);
                ordered.Insert(insertIndex, task);
            }
            for (var i = 0; i < ordered.Count; i++) ordered[i].ManualOrder = i;
            SaveTasks();
            RefreshAll();
            return;
        }

        if (targetMode == KanbanSortMode.Manual)
        {
            var ordered = GetKanbanTasks(targetStatus, KanbanSortMode.Manual, applyFilters: false);
            for (var i = 0; i < ordered.Count; i++) ordered[i].ManualOrder = i;
            var insertIndex = ordered.Count;
            if (targetTask is not null)
            {
                var targetIndex = ordered.IndexOf(targetTask);
                if (targetIndex >= 0) insertIndex = after ? targetIndex + 1 : targetIndex;
            }
            ApplyProgress(task, targetStatus);
            insertIndex = Math.Clamp(insertIndex, 0, ordered.Count);
            ordered.Insert(insertIndex, task);
            for (var i = 0; i < ordered.Count; i++) ordered[i].ManualOrder = i;
        }
        else
        {
            ApplyProgress(task, targetStatus);
            var others = _all.Where(t => t.Progress == targetStatus && !ReferenceEquals(t, task)).ToList();
            task.ManualOrder = others.Count == 0 ? 0 : others.Max(t => t.ManualOrder) + 1;
        }

        NormalizeManualOrder(sourceStatus);
        SaveTasks();
        RefreshAll();
    }

    private void ApplyProgress(TodoItem task, TaskProgress status)
    {
        if (status == TaskProgress.Done)
        {
            if (!task.IsCompleted)
            {
                CompleteTask(task, DateTime.Now);
            }
            return;
        }

        if (task.IsCompleted) UncompleteTask(task);
        task.IsInProgress = status == TaskProgress.InProgress;
    }

    private void CompleteTask(TodoItem task, DateTime now)
    {
        if (task.IsCompleted) return;
        task.IsCompleted = true;
        task.CompletedAt = now;
        if (task.Recurrence != RecurrenceType.None && task.DueDate.HasValue)
        {
            GenerateNextOccurrence(task, now);
        }
    }

    private void UncompleteTask(TodoItem task)
    {
        if (!task.IsCompleted) return;
        task.IsCompleted = false;
        task.CompletedAt = null;
        RemoveActiveGeneratedSuccessors(task);
    }

    private void GenerateNextOccurrence(TodoItem completed, DateTime now)
    {
        if (completed.Recurrence == RecurrenceType.None || !completed.DueDate.HasValue) return;
        var seriesId = completed.RecurrenceSeriesId;
        if (string.IsNullOrWhiteSpace(seriesId))
        {
            seriesId = Guid.NewGuid().ToString("N");
            completed.RecurrenceSeriesId = seriesId;
        }

        // Only one active occurrence per recurring series is kept.
        if (_all.Any(t => !ReferenceEquals(t, completed)
                          && !t.IsCompleted
                          && t.RecurrenceSeriesId == seriesId))
        {
            return;
        }

        var next = new TodoItem
        {
            Title = completed.Title,
            Notes = completed.Notes,
            Priority = completed.Priority,
            DueDate = ComputeNextDue(completed.DueDate.Value, completed.Recurrence),
            CreatedAt = now,
            ReminderEnabled = completed.ReminderEnabled,
            ReminderTime = completed.ReminderTime,
            Recurrence = completed.Recurrence,
            RecurrenceSeriesId = seriesId,
            IsRecurrenceGenerated = true,
            IsInProgress = false,
            Tags = completed.Tags.ToList(),
            ManualOrder = _all.Count == 0 ? 0 : _all.Max(t => t.ManualOrder) + 1,
        };
        if (next.ReminderAt.HasValue && next.ReminderAt.Value <= now)
        {
            next.ReminderNotifiedAt = now;
        }
        _all.Add(next);
    }

    private void RemoveActiveGeneratedSuccessors(TodoItem task)
    {
        if (string.IsNullOrWhiteSpace(task.RecurrenceSeriesId) || !task.DueDate.HasValue) return;
        var due = task.DueDate.Value;
        var successors = _all
            .Where(t => !ReferenceEquals(t, task)
                        && t.IsRecurrenceGenerated
                        && t.RecurrenceSeriesId == task.RecurrenceSeriesId
                        && !t.IsCompleted
                        && t.DueDate.HasValue
                        && t.DueDate.Value > due)
            .ToList();
        foreach (var successor in successors)
        {
            _all.Remove(successor);
            if (ReferenceEquals(_deletedItem, successor)) _deletedItem = null;
        }
    }

    private static DateOnly ComputeNextDue(DateOnly current, RecurrenceType recurrence)
    {
        switch (recurrence)
        {
            case RecurrenceType.Daily:
                return current.AddDays(1);
            case RecurrenceType.Weekdays:
            {
                var next = current.AddDays(1);
                while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) next = next.AddDays(1);
                return next;
            }
            case RecurrenceType.Weekends:
            {
                var next = current.AddDays(1);
                while (next.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) next = next.AddDays(1);
                return next;
            }
            case RecurrenceType.Weekly:
                return current.AddDays(7);
            case RecurrenceType.Monthly:
                return current.AddMonths(1);
            default:
                return current;
        }
    }

    private void NormalizeManualOrder(TaskProgress status)
    {
        var ordered = GetKanbanTasks(status, KanbanSortMode.Manual, applyFilters: false);
        for (var i = 0; i < ordered.Count; i++) ordered[i].ManualOrder = i;
    }

    private void KanbanStart_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is TodoItem task) MoveTaskBetweenColumns(task, TaskProgress.InProgress);
    }

    private void KanbanPause_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is TodoItem task) MoveTaskBetweenColumns(task, TaskProgress.Todo);
    }

    private void MoveTaskBetweenColumns(TodoItem task, TaskProgress target)
    {
        if (task.Progress == target) return;
        var source = task.Progress;
        ApplyProgress(task, target);
        var others = _all.Where(t => t.Progress == target && !ReferenceEquals(t, task)).ToList();
        task.ManualOrder = others.Count == 0 ? 0 : others.Max(t => t.ManualOrder) + 1;
        NormalizeManualOrder(source);
        SaveTasks();
        RefreshAll();
    }

    private void KanbanMoveUp_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is TodoItem task) MoveKanbanManually(task, -1);
    }

    private void KanbanMoveDown_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is TodoItem task) MoveKanbanManually(task, 1);
    }

    private void MoveKanbanManually(TodoItem task, int delta)
    {
        var full = GetKanbanTasks(task.Progress, KanbanSortMode.Manual, applyFilters: false);
        for (var i = 0; i < full.Count; i++) full[i].ManualOrder = i;
        var visible = full.Where(MatchesKanbanFilters).ToList();
        var index = visible.IndexOf(task);
        var newIndex = index + delta;
        if (index < 0 || newIndex < 0 || newIndex >= visible.Count) return;
        var neighbor = visible[newIndex];
        (task.ManualOrder, neighbor.ManualOrder) = (neighbor.ManualOrder, task.ManualOrder);
        SaveTasks();
        RefreshAll();
    }

    // ---------------------------------------------------------------------
    // Task actions
    // ---------------------------------------------------------------------

    private static TodoItem? ItemFrom(object sender) =>
        sender is FrameworkElement element
            ? element.Tag as TodoItem ?? element.DataContext as TodoItem
            : null;

    private void ToggleComplete_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is not TodoItem task) return;
        if (task.IsCompleted)
        {
            UncompleteTask(task);
        }
        else
        {
            CompleteTask(task, DateTime.Now);
        }
        SaveTasks();
        RefreshAll();
    }

    private void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is TodoItem task) DeleteTask(task);
    }

    private void DeleteTask(TodoItem task)
    {
        var index = _all.IndexOf(task);
        if (index < 0) return;
        _all.RemoveAt(index);
        _deletedItem = task;
        _deletedIndex = index;
        SaveTasks();
        RefreshAll();
        var shortTitle = task.Title.Length > 18 ? task.Title[..18] + "…" : task.Title;
        ShowToast($"已删除「{shortTitle}」", canUndo: true, seconds: 6);
    }

    private void UndoDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_deletedItem is null) return;
        var task = _deletedItem;
        _deletedItem = null;
        _all.Insert(Math.Clamp(_deletedIndex, 0, _all.Count), task);
        _toastTimer.Stop();
        HideToast();
        SaveTasks();
        RefreshAll();
    }

    // ---------------------------------------------------------------------
    // Toast
    // ---------------------------------------------------------------------

    private void ShowToast(string message, bool canUndo, double seconds)
    {
        _toastTimer.Stop();
        if (!canUndo) _deletedItem = null;
        ToastText.Text = message;
        UndoButton.Visibility = canUndo ? Visibility.Visible : Visibility.Collapsed;
        ToastBar.Visibility = Visibility.Visible;
        if (seconds > 0)
        {
            _toastTimer.Interval = TimeSpan.FromSeconds(seconds);
            _toastTimer.Start();
        }
    }

    private void HideToast()
    {
        ToastBar.Visibility = Visibility.Collapsed;
        UndoButton.Visibility = Visibility.Collapsed;
    }

    private void ToastTimer_Tick(object? sender, object e)
    {
        _toastTimer.Stop();
        HideToast();
        _deletedItem = null;
    }

    private void ClockTimer_Tick(object? sender, object e)
    {
        UpdateGreeting();
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (today != _currentDay)
        {
            _currentDay = today;
            RefreshAll();
        }
        CheckDueReminders();
    }

    // ---------------------------------------------------------------------
    // Due reminders
    // ---------------------------------------------------------------------

    private void RootGrid_Loaded(object sender, RoutedEventArgs e) => CheckDueReminders();

    private void CheckDueReminders()
    {
        if (!_ready) return;
        var now = DateTime.Now;
        var due = _all
            .Where(t => !t.IsCompleted
                        && t.ReminderAt.HasValue
                        && t.ReminderAt.Value <= now
                        && t.ReminderNotifiedAt is null)
            .OrderBy(t => t.ReminderAt!.Value)
            .ToList();
        if (due.Count == 0) return;

        foreach (var task in due)
        {
            task.ReminderNotifiedAt = now;
            if (!_activeReminders.Contains(task)) _activeReminders.Add(task);
        }

        // Persist the notified marker first so a restart (or the next timer tick) never repeats it.
        SaveTasks();
        RenderReminderBar();
        ReminderNotifier.ShowDueReminder(due, now);
    }

    private void RenderReminderBar()
    {
        var now = DateTime.Now;
        _activeReminders.RemoveAll(t =>
            !_all.Contains(t)
            || t.IsCompleted
            || !t.ReminderAt.HasValue
            || t.ReminderAt.Value > now
            || !t.ReminderNotifiedAt.HasValue);

        ReminderItemsPanel.Children.Clear();
        if (_activeReminders.Count == 0)
        {
            ReminderBar.Visibility = Visibility.Collapsed;
            return;
        }

        ReminderSubtitle.Text = $"有 {_activeReminders.Count} 项任务已到提醒时间";
        ReminderCountText.Text = $"{_activeReminders.Count} 项";
        foreach (var task in _activeReminders.OrderBy(t => t.ReminderAt).Take(4))
        {
            var textPanel = new StackPanel { Spacing = 2 };
            textPanel.Children.Add(new TextBlock
            {
                Text = task.Title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = ReminderTitleBrush,
                TextWrapping = TextWrapping.Wrap,
            });
            textPanel.Children.Add(new TextBlock
            {
                Text = BuildReminderStatus(task, now),
                FontSize = 11,
                Foreground = ReminderStatusBrush,
            });
            var reminderItem = new Border
            {
                Tag = task,
                Background = ReminderItemBackgroundBrush,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 7, 10, 7),
                Child = textPanel,
            };
            reminderItem.IsDoubleTapEnabled = true;
            reminderItem.DoubleTapped += TaskCard_DoubleTapped;
            ToolTipService.SetToolTip(reminderItem, "双击打开任务详情");
            ReminderItemsPanel.Children.Add(reminderItem);
        }
        if (_activeReminders.Count > 4)
        {
            ReminderItemsPanel.Children.Add(new TextBlock
            {
                Text = $"另有 {_activeReminders.Count - 4} 项任务也已到期",
                FontSize = 11,
                Foreground = ReminderStatusBrush,
            });
        }
        ReminderBar.Visibility = Visibility.Visible;
    }

    private static string BuildReminderStatus(TodoItem task, DateTime now)
    {
        if (!task.ReminderAt.HasValue) return string.Empty;
        var at = task.ReminderAt.Value;
        if (at.Date == now.Date)
        {
            return $"今天 {at:HH:mm} 到期";
        }
        var dateText = at.Year == now.Year
            ? $"{at.Month}月{at.Day}日"
            : $"{at.Year}年{at.Month}月{at.Day}日";
        return $"已逾期 · 原定 {dateText} {at:HH:mm}";
    }

    private void DismissReminders_Click(object sender, RoutedEventArgs e)
    {
        _activeReminders.Clear();
        ReminderItemsPanel.Children.Clear();
        ReminderBar.Visibility = Visibility.Collapsed;
    }

    // ---------------------------------------------------------------------
    // Summary view
    // ---------------------------------------------------------------------

    private static DateTimeOffset ToDateTimeOffset(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local));

    private void SummaryDate_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!_ready || _summaryUpdating || !args.NewDate.HasValue) return;
        var date = DateOnly.FromDateTime(args.NewDate.Value.DateTime);
        if (ReferenceEquals(sender, SummaryStartPicker))
        {
            _summaryStart = date;
        }
        else
        {
            _summaryEnd = date;
        }
        if (_summaryStart > _summaryEnd)
        {
            (_summaryStart, _summaryEnd) = (_summaryEnd, _summaryStart);
        }
        _summaryUpdating = true;
        SummaryStartPicker.Date = ToDateTimeOffset(_summaryStart);
        SummaryEndPicker.Date = ToDateTimeOffset(_summaryEnd);
        _summaryUpdating = false;
        if (_view == ViewFilter.Summary) UpdateSummary();
    }

    private void SummaryPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        var today = DateOnly.FromDateTime(DateTime.Today);
        DateOnly start;
        DateOnly end;
        if (tag == "Month")
        {
            start = new DateOnly(today.Year, today.Month, 1);
            end = today;
        }
        else
        {
            var days = int.TryParse(tag, out var parsed) ? parsed : 7;
            start = today.AddDays(-(days - 1));
            end = today;
        }
        SetSummaryRange(start, end);
    }

    private void SetSummaryRange(DateOnly start, DateOnly end)
    {
        if (start > end) (start, end) = (end, start);
        _summaryStart = start;
        _summaryEnd = end;
        _summaryUpdating = true;
        SummaryStartPicker.Date = ToDateTimeOffset(start);
        SummaryEndPicker.Date = ToDateTimeOffset(end);
        _summaryUpdating = false;
        if (_view == ViewFilter.Summary) UpdateSummary();
    }

    private void SummaryChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_view == ViewFilter.Summary) DrawSummaryChart();
    }

    private (int[] Created, int[] Completed) BuildSummarySeries()
    {
        if (_summaryStart > _summaryEnd) (_summaryStart, _summaryEnd) = (_summaryEnd, _summaryStart);
        var days = _summaryEnd.DayNumber - _summaryStart.DayNumber + 1;
        var created = new int[days];
        var completed = new int[days];
        for (var i = 0; i < days; i++)
        {
            var date = _summaryStart.AddDays(i);
            created[i] = _all.Count(t =>
                !t.IsRecurrenceGenerated
                && HasTag(t, _summaryTag)
                && DateOnly.FromDateTime(t.CreatedAt) == date);
            completed[i] = _all.Count(t =>
                t.CompletedAt.HasValue
                && HasTag(t, _summaryTag)
                && DateOnly.FromDateTime(t.CompletedAt.Value) == date);
        }
        return (created, completed);
    }

    private void UpdateSummary()
    {
        var (created, completed) = BuildSummarySeries();
        var days = created.Length;
        var createdTotal = created.Sum();
        var completedTotal = completed.Sum();

        SummaryCreatedTotal.Text = createdTotal.ToString();
        SummaryCompletedTotal.Text = completedTotal.ToString();
        SummaryRangeText.Text = $"{_summaryStart:yyyy-MM-dd} 至 {_summaryEnd:yyyy-MM-dd} · 共 {days} 天";
        SummaryEmptyHint.Text = _summaryTag is null
            ? "该时间段内还没有任务记录"
            : $"该时间段内没有 #{_summaryTag} 的任务记录";
        SummaryEmptyHint.Visibility = createdTotal + completedTotal == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        DrawSummaryChart();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_view == ViewFilter.Summary) DrawSummaryChart();
        });
    }

    private void DrawSummaryChart()
    {
        var canvas = SummaryChartCanvas;
        canvas.Children.Clear();
        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width < 80 || height < 80 || _summaryStart > _summaryEnd) return;

        var (created, completed) = BuildSummarySeries();
        var days = created.Length;
        var maxValue = Math.Max(created.DefaultIfEmpty(0).Max(), completed.DefaultIfEmpty(0).Max());

        var tickStep = Math.Max(1, (int)Math.Ceiling(maxValue / 4.0));
        var yMax = tickStep * 4;
        const double left = 48;
        const double right = 18;
        const double top = 12;
        const double bottom = 34;
        var plotWidth = Math.Max(10, width - left - right);
        var plotHeight = Math.Max(10, height - top - bottom);
        var bottomY = top + plotHeight;

        for (var tick = 0; tick <= 4; tick++)
        {
            var value = tick * tickStep;
            var y = bottomY - plotHeight * value / yMax;
            canvas.Children.Add(new Line
            {
                X1 = left,
                Y1 = y,
                X2 = left + plotWidth,
                Y2 = y,
                Stroke = ChartGridBrush,
                StrokeThickness = 1,
            });
            var label = new TextBlock
            {
                Text = value.ToString(),
                FontSize = 11,
                Foreground = ChartAxisTextBrush,
                Width = 36,
                TextAlignment = TextAlignment.Right,
            };
            Canvas.SetLeft(label, left - 44);
            Canvas.SetTop(label, y - 9);
            canvas.Children.Add(label);
        }

        var labelCount = Math.Min(days, 7);
        var indices = new List<int>();
        if (days == 1)
        {
            indices.Add(0);
        }
        else
        {
            for (var i = 0; i < labelCount; i++)
            {
                var idx = (int)Math.Round(i * (days - 1.0) / (labelCount - 1));
                if (!indices.Contains(idx)) indices.Add(idx);
            }
        }
        var multiYear = _summaryStart.Year != _summaryEnd.Year;
        foreach (var idx in indices)
        {
            var date = _summaryStart.AddDays(idx);
            var label = new TextBlock
            {
                Text = multiYear ? date.ToString("yy/M/d") : date.ToString("M/d"),
                FontSize = 11,
                Foreground = ChartAxisTextBrush,
                Width = 60,
                TextAlignment = TextAlignment.Center,
            };
            var x = days == 1 ? left + plotWidth / 2 : left + plotWidth * idx / (days - 1.0);
            Canvas.SetLeft(label, x - 30);
            Canvas.SetTop(label, bottomY + 10);
            canvas.Children.Add(label);
        }

        // Draw the completed series first with a slightly larger marker, then overlay the
        // created series as a dashed line so both remain visible when values overlap.
        DrawSeries(completed, ChartCompletedBrush, dashed: false, markerSize: 10);
        DrawSeries(created, AccentBrush, dashed: true, markerSize: 6);

        void DrawSeries(int[] values, SolidColorBrush brush, bool dashed, double markerSize)
        {
            var points = new PointCollection();
            var positions = new List<Windows.Foundation.Point>();
            for (var i = 0; i < days; i++)
            {
                var x = days == 1 ? left + plotWidth / 2 : left + plotWidth * i / (days - 1.0);
                var y = bottomY - plotHeight * values[i] / yMax;
                var point = new Windows.Foundation.Point(x, y);
                points.Add(point);
                positions.Add(point);
            }
            if (points.Count > 0)
            {
                var line = new Polyline
                {
                    Points = points,
                    Stroke = brush,
                    StrokeThickness = 2.5,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                };
                if (dashed) line.StrokeDashArray = new DoubleCollection { 4, 2 };
                canvas.Children.Add(line);
            }
            if (days <= 45)
            {
                foreach (var point in positions)
                {
                    var marker = new Ellipse
                    {
                        Width = markerSize,
                        Height = markerSize,
                        Fill = WhiteBrush,
                        Stroke = brush,
                        StrokeThickness = 2,
                    };
                    Canvas.SetLeft(marker, point.X - markerSize / 2);
                    Canvas.SetTop(marker, point.Y - markerSize / 2);
                    canvas.Children.Add(marker);
                }
            }
        }
    }

    // ---------------------------------------------------------------------
    // Edit dialog
    // ---------------------------------------------------------------------

    private async void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is not TodoItem task) return;
        await OpenTaskEditorAsync(task);
    }

    private async void TaskCard_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: TodoItem task }) return;
        if (IsFromButton(e.OriginalSource as DependencyObject, sender as DependencyObject)) return;
        e.Handled = true;
        await OpenTaskEditorAsync(task);
    }

    private static bool IsFromButton(DependencyObject? source, DependencyObject? stopAt)
    {
        for (var current = source; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is ButtonBase) return true;
            if (ReferenceEquals(current, stopAt)) break;
        }
        return false;
    }

    private async Task OpenTaskEditorAsync(TodoItem task)
    {
        if (_editDialogOpen) return;
        _editDialogOpen = true;
        try
        {
            await OpenEditDialog(task);
        }
        catch (Exception ex)
        {
            ShowToast("打开编辑窗口失败：" + ex.Message, canUndo: false, seconds: 6);
        }
        finally
        {
            _editDialogOpen = false;
        }
    }

    private async Task OpenEditDialog(TodoItem task)
    {
        var titleBox = new TextBox
        {
            Header = "标题",
            PlaceholderText = "任务标题",
            MaxLength = 200,
            Text = task.Title,
        };
        AutomationProperties.SetAutomationId(titleBox, "EditTitleBox");

        var notesBox = new TextBox
        {
            Header = "备注",
            PlaceholderText = "添加一些细节…",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 84,
            VerticalContentAlignment = VerticalAlignment.Top,
            MaxLength = 2000,
            Text = task.Notes,
        };
        AutomationProperties.SetAutomationId(notesBox, "EditNotesBox");

        var duePicker = new CalendarDatePicker
        {
            Header = "截止日期",
            PlaceholderText = "未设置",
            DateFormat = "{year.full}-{month.integer(2)}-{day.integer(2)}",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Date = task.DueDate.HasValue
            ? new DateTimeOffset(task.DueDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local))
            : null,
        };
        AutomationProperties.SetAutomationId(duePicker, "EditDuePicker");

        var priorityBox = new ComboBox
        {
            Header = "优先级",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = task.Priority,
        };
        foreach (var label in new[] { "无优先级", "低优先级", "中优先级", "高优先级" })
        {
            priorityBox.Items.Add(label);
        }
        AutomationProperties.SetAutomationId(priorityBox, "EditPriorityBox");

        var repeatBox = new ComboBox
        {
            Header = "重复",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = (int)task.Recurrence,
        };
        foreach (var label in new[] { "不重复", "每天", "工作日", "周末", "每周", "每月" })
        {
            repeatBox.Items.Add(label);
        }
        AutomationProperties.SetAutomationId(repeatBox, "EditRepeatBox");

        var tagSelector = new TagSelector("EditTagDropDown", "选择任务标签", "标签库为空，请先在主界面「管理标签」中添加。");
        tagSelector.Button.HorizontalAlignment = HorizontalAlignment.Stretch;
        tagSelector.Button.Height = 36;
        tagSelector.Button.MinHeight = 36;
        tagSelector.Button.Padding = new Thickness(10, 0, 8, 0);
        tagSelector.SetOptions(CollectTags());
        tagSelector.SetSelection(task.Tags);
        var tagHeader = new TextBlock
        {
            Text = "标签",
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 4),
        };
        var tagField = new StackPanel();
        tagField.Children.Add(tagHeader);
        tagField.Children.Add(tagSelector.Button);

        var clearDue = new HyperlinkButton
        {
            Content = "清除截止日期",
            Padding = new Thickness(0),
            FontSize = 12,
        };
        clearDue.Click += (_, _) => duePicker.Date = null;

        var reminderToggle = new ToggleSwitch
        {
            Header = "到期提醒",
            OnContent = "开启",
            OffContent = "关闭",
            IsOn = task.DueDate.HasValue && task.ReminderEnabled,
            IsEnabled = task.DueDate.HasValue,
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetAutomationId(reminderToggle, "EditReminderToggle");

        var reminderPicker = new TimePicker
        {
            Header = "提醒时间",
            ClockIdentifier = "24HourClock",
            MinuteIncrement = 1,
            SelectedTime = task.EffectiveReminderTime.ToTimeSpan(),
            IsEnabled = task.DueDate.HasValue && task.ReminderEnabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetAutomationId(reminderPicker, "EditReminderPicker");

        reminderToggle.Toggled += (_, _) =>
        {
            reminderPicker.IsEnabled = reminderToggle.IsEnabled && reminderToggle.IsOn;
        };
        duePicker.DateChanged += (_, args) =>
        {
            var hasDue = args.NewDate.HasValue;
            reminderToggle.IsEnabled = hasDue;
            if (hasDue)
            {
                if (!reminderToggle.IsOn) reminderToggle.IsOn = true;
            }
            else
            {
                reminderToggle.IsOn = false;
            }
            reminderPicker.IsEnabled = hasDue && reminderToggle.IsOn;
        };

        var errorText = new TextBlock
        {
            Foreground = Brush(229, 72, 77),
            FontSize = 12,
            Visibility = Visibility.Collapsed,
        };

        var fields = new Grid { ColumnSpacing = 12 };
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fields.Children.Add(duePicker);
        Grid.SetColumn(priorityBox, 1);
        fields.Children.Add(priorityBox);

        var reminderRow = new Grid { ColumnSpacing = 12 };
        reminderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        reminderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        reminderRow.Children.Add(reminderToggle);
        Grid.SetColumn(reminderPicker, 1);
        reminderRow.Children.Add(reminderPicker);

        var repeatTagRow = new Grid { ColumnSpacing = 12 };
        repeatTagRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        repeatTagRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        repeatTagRow.Children.Add(repeatBox);
        Grid.SetColumn(tagField, 1);
        repeatTagRow.Children.Add(tagField);

        var panel = new StackPanel { Spacing = 14, MinWidth = 400 };
        panel.Children.Add(titleBox);
        panel.Children.Add(notesBox);
        panel.Children.Add(fields);
        panel.Children.Add(clearDue);
        panel.Children.Add(repeatTagRow);
        panel.Children.Add(reminderRow);
        panel.Children.Add(errorText);

        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "编辑任务",
            PrimaryButtonText = "保存",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
            Content = panel,
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var title = titleBox.Text.Trim();
            if (string.IsNullOrEmpty(title))
            {
                args.Cancel = true;
                errorText.Text = "标题不能为空，请写点什么吧。";
                errorText.Visibility = Visibility.Visible;
                return;
            }
            task.Title = title;
            task.Notes = notesBox.Text.Trim();
            task.Priority = priorityBox.SelectedIndex is >= 0 and <= 3 ? priorityBox.SelectedIndex : 0;
            var newDueDate = duePicker.Date.HasValue
                ? DateOnly.FromDateTime(duePicker.Date.Value.DateTime)
                : (DateOnly?)null;
            var newRecurrence = repeatBox.SelectedIndex is >= 0 and <= 5
                ? (RecurrenceType)repeatBox.SelectedIndex
                : RecurrenceType.None;
            if (newRecurrence != RecurrenceType.None && !newDueDate.HasValue)
            {
                args.Cancel = true;
                errorText.Text = "重复任务需要设置截止日期。";
                errorText.Visibility = Visibility.Visible;
                return;
            }
            task.Tags = tagSelector.SelectedTags.ToList();
            var newReminderEnabled = newDueDate.HasValue && reminderToggle.IsOn;
            var picked = reminderPicker.SelectedTime ?? TodoItem.DefaultReminderTime.ToTimeSpan();
            var newReminderTime = new TimeOnly(picked.Hours, picked.Minutes);
            var scheduleChanged = task.DueDate != newDueDate
                || task.ReminderEnabled != newReminderEnabled
                || (newReminderEnabled && task.EffectiveReminderTime != newReminderTime);

            task.DueDate = newDueDate;
            task.ReminderEnabled = newReminderEnabled;
            task.ReminderTime = newDueDate.HasValue ? newReminderTime : null;
            task.Recurrence = newRecurrence;
            if (newRecurrence == RecurrenceType.None)
            {
                task.RecurrenceSeriesId = null;
            }
            else if (string.IsNullOrWhiteSpace(task.RecurrenceSeriesId))
            {
                task.RecurrenceSeriesId = Guid.NewGuid().ToString("N");
            }
            if (scheduleChanged) task.ReminderNotifiedAt = null;
            SaveTasks();
            RefreshAll();
        };

        await dialog.ShowAsync();
    }

    /// <summary>
    /// Multi-select tag dropdown backed by the tag catalog. Tags are only chosen here;
    /// creating and deleting tag definitions happens in the tag manager.
    /// </summary>
    private sealed class TagSelector
    {
        private readonly DropDownButton _button;
        private readonly StackPanel _optionsPanel;
        private readonly TextBlock _summary;
        private readonly string _emptyText;
        private readonly List<string> _options = new();
        private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);
        private const string Placeholder = "选择标签";

        public TagSelector(string automationId, string automationName, string emptyText)
        {
            _emptyText = emptyText;
            _summary = new TextBlock
            {
                Text = Placeholder,
                FontSize = 12,
                Foreground = Brush(138, 151, 173),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 124,
            };
            var content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
            };
            content.Children.Add(new FontIcon
            {
                Glyph = "\uE8EC",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
            });
            content.Children.Add(_summary);

            _optionsPanel = new StackPanel { Spacing = 2, MinWidth = 190 };
            var scroll = new ScrollViewer
            {
                Content = _optionsPanel,
                MaxHeight = 300,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            _button = new DropDownButton
            {
                Height = 42,
                MinHeight = 42,
                Padding = new Thickness(10, 0, 8, 0),
                CornerRadius = new CornerRadius(10),
                Background = Brush(245, 247, 251),
                Foreground = Brush(91, 107, 140),
                BorderThickness = new Thickness(0),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Content = content,
                Flyout = new Flyout { Content = scroll },
            };
            AutomationProperties.SetAutomationId(_button, automationId);
            AutomationProperties.SetName(_button, automationName);
            ToolTipService.SetToolTip(_button, Placeholder);
        }

        public DropDownButton Button => _button;

        public IReadOnlyList<string> SelectedTags =>
            _options.Where(tag => _selected.Contains(tag)).ToList();

        public void SetOptions(IEnumerable<string> options)
        {
            _options.Clear();
            foreach (var option in options)
            {
                if (!_options.Any(existing => string.Equals(existing, option, StringComparison.OrdinalIgnoreCase)))
                {
                    _options.Add(option);
                }
            }

            // Drop selections that no longer exist and adopt the catalog's spelling.
            var stillAvailable = _options.Where(tag => _selected.Contains(tag)).ToList();
            _selected.Clear();
            foreach (var tag in stillAvailable) _selected.Add(tag);

            _optionsPanel.Children.Clear();
            if (_options.Count == 0)
            {
                _optionsPanel.Children.Add(new TextBlock
                {
                    Text = _emptyText,
                    FontSize = 12,
                    Foreground = Brush(138, 151, 173),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 220,
                });
            }
            else
            {
                foreach (var option in _options)
                {
                    var check = new CheckBox
                    {
                        Content = "#" + option,
                        IsChecked = _selected.Contains(option),
                        FontSize = 13,
                        MinWidth = 0,
                        MinHeight = 32,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                    };
                    AutomationProperties.SetAutomationId(check, "TagOption_" + option);
                    AutomationProperties.SetName(check, "选择标签：" + option);
                    var tag = option;
                    check.Checked += (_, _) => OnOptionChanged(tag, true);
                    check.Unchecked += (_, _) => OnOptionChanged(tag, false);
                    _optionsPanel.Children.Add(check);
                }
            }
            UpdateSummary();
        }

        public void SetSelection(IEnumerable<string> tags)
        {
            _selected.Clear();
            foreach (var tag in tags)
            {
                var match = _options.FirstOrDefault(option =>
                    string.Equals(option, tag, StringComparison.OrdinalIgnoreCase));
                if (match is not null) _selected.Add(match);
            }
            SetOptions(_options.ToList());
        }

        public void ClearSelection()
        {
            if (_selected.Count == 0) return;
            _selected.Clear();
            foreach (var child in _optionsPanel.Children)
            {
                if (child is CheckBox check) check.IsChecked = false;
            }
            UpdateSummary();
        }

        private void OnOptionChanged(string tag, bool selected)
        {
            if (selected)
            {
                _selected.Add(tag);
            }
            else
            {
                _selected.Remove(tag);
            }
            UpdateSummary();
        }

        private void UpdateSummary()
        {
            var selected = SelectedTags;
            if (selected.Count == 0)
            {
                _summary.Text = Placeholder;
                _summary.Foreground = Brush(138, 151, 173);
                ToolTipService.SetToolTip(_button, Placeholder);
                return;
            }
            var text = string.Join(" ", selected.Select(tag => "#" + tag));
            _summary.Text = text;
            _summary.Foreground = TagTextBrush;
            ToolTipService.SetToolTip(_button, "已选标签：" + string.Join("、", selected.Select(tag => "#" + tag)));
        }
    }

    private static SolidColorBrush Brush(byte r, byte g, byte b) =>
        new(Color.FromArgb(255, r, g, b));

    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
