using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.Text;

namespace TickTickLite.Models;

public enum TaskProgress
{
    Todo = 0,
    InProgress = 1,
    Done = 2,
}

public enum RecurrenceType
{
    None = 0,
    Daily = 1,
    Weekdays = 2,
    Weekends = 3,
    Weekly = 4,
    Monthly = 5,
}

/// <summary>
/// A single todo. Persisted in SQLite (and read from legacy JSON during migration);
/// all UI-facing computed properties are ignored by the serializer.
/// </summary>
public sealed class TodoItem : INotifyPropertyChanged
{
    public static readonly TimeOnly DefaultReminderTime = new(9, 0);
    public const int MaxTagCount = 8;
    public const int MaxTagLength = 20;

    private static readonly char[] TagSeparators =
    {
        ' ', '\t', '\r', '\n', ',', '，', ';', '；', '、',
    };

    private string _title = string.Empty;
    private string _notes = string.Empty;
    private bool _isCompleted;
    private int _priority;
    private DateOnly? _dueDate;
    private bool _reminderEnabled = true;
    private TimeOnly? _reminderTime;
    private bool _isInProgress;
    private RecurrenceType _recurrence = RecurrenceType.None;
    private List<string> _tags = new();

    // ---- persisted state -------------------------------------------------

    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("title")]
    public string Title
    {
        get => _title;
        set
        {
            value ??= string.Empty;
            if (_title == value) return;
            _title = value;
            OnPropertyChanged();
        }
    }

    [JsonPropertyName("notes")]
    public string Notes
    {
        get => _notes;
        set
        {
            value ??= string.Empty;
            if (_notes == value) return;
            _notes = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NotesVisibility));
            OnPropertyChanged(nameof(MetaVisibility));
        }
    }

    [JsonPropertyName("isCompleted")]
    public bool IsCompleted
    {
        get => _isCompleted;
        set
        {
            if (_isCompleted == value) return;
            _isCompleted = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CircleFill));
            OnPropertyChanged(nameof(CircleStroke));
            OnPropertyChanged(nameof(CheckVisibility));
            OnPropertyChanged(nameof(TitleForeground));
            OnPropertyChanged(nameof(TitleDecorations));
            OnPropertyChanged(nameof(DueText));
            OnPropertyChanged(nameof(DueForeground));
            OnPropertyChanged(nameof(DueBackground));
            OnPropertyChanged(nameof(PriorityVisibility));
            OnPropertyChanged(nameof(ReminderVisibility));
            OnPropertyChanged(nameof(Progress));
            OnPropertyChanged(nameof(RecurrenceVisibility));
        }
    }

    /// <summary>0 = none, 1 = low, 2 = medium, 3 = high.</summary>
    [JsonPropertyName("priority")]
    public int Priority
    {
        get => _priority;
        set
        {
            var clamped = Math.Clamp(value, 0, 3);
            if (_priority == clamped) return;
            _priority = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PriorityBrush));
            OnPropertyChanged(nameof(PriorityVisibility));
            OnPropertyChanged(nameof(PriorityLabel));
        }
    }

    [JsonPropertyName("dueDate")]
    public DateOnly? DueDate
    {
        get => _dueDate;
        set
        {
            if (_dueDate == value) return;
            _dueDate = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DueVisibility));
            OnPropertyChanged(nameof(DueText));
            OnPropertyChanged(nameof(DueForeground));
            OnPropertyChanged(nameof(DueBackground));
            OnPropertyChanged(nameof(MetaVisibility));
            OnPropertyChanged(nameof(ReminderVisibility));
        }
    }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [JsonPropertyName("completedAt")]
    public DateTime? CompletedAt { get; set; }

    /// <summary>Whether a dated task should raise a due reminder. Defaults to on.</summary>
    [JsonPropertyName("reminderEnabled")]
    public bool ReminderEnabled
    {
        get => _reminderEnabled;
        set
        {
            if (_reminderEnabled == value) return;
            _reminderEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReminderVisibility));
        }
    }

    /// <summary>Time of day on the due date. Null means the default 09:00.</summary>
    [JsonPropertyName("reminderTime")]
    public TimeOnly? ReminderTime
    {
        get => _reminderTime;
        set
        {
            if (_reminderTime == value) return;
            _reminderTime = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReminderText));
        }
    }

    /// <summary>Set once a reminder for the current schedule has been delivered, preventing repeats.</summary>
    [JsonPropertyName("reminderNotifiedAt")]
    public DateTime? ReminderNotifiedAt { get; set; }

    [JsonIgnore]
    public TimeOnly EffectiveReminderTime => ReminderTime ?? DefaultReminderTime;

    [JsonIgnore]
    public DateTime? ReminderAt =>
        DueDate.HasValue && ReminderEnabled
            ? DueDate.Value.ToDateTime(EffectiveReminderTime)
            : null;

    /// <summary>True while the task is actively being worked on (Kanban "进行中").</summary>
    [JsonPropertyName("isInProgress")]
    public bool IsInProgress
    {
        get => _isInProgress;
        set
        {
            if (_isInProgress == value) return;
            _isInProgress = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Progress));
        }
    }

    /// <summary>Position inside its progress column when that column is sorted manually.</summary>
    [JsonPropertyName("manualOrder")]
    public int ManualOrder { get; set; }

    [JsonIgnore]
    public TaskProgress Progress => IsCompleted
        ? TaskProgress.Done
        : IsInProgress
            ? TaskProgress.InProgress
            : TaskProgress.Todo;

    /// <summary>Repeat rule for habit-style recurring tasks. None means a one-off task.</summary>
    [JsonPropertyName("recurrence")]
    public RecurrenceType Recurrence
    {
        get => _recurrence;
        set
        {
            if (_recurrence == value) return;
            _recurrence = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RecurrenceLabel));
            OnPropertyChanged(nameof(RecurrenceVisibility));
        }
    }

    /// <summary>Identifies all occurrences generated from the same recurring task.</summary>
    [JsonPropertyName("recurrenceSeriesId")]
    public string? RecurrenceSeriesId { get; set; }

    /// <summary>True for the next occurrences created automatically after completing a recurring task.</summary>
    [JsonPropertyName("isRecurrenceGenerated")]
    public bool IsRecurrenceGenerated { get; set; }

    [JsonIgnore]
    public string RecurrenceLabel => Recurrence switch
    {
        RecurrenceType.Daily => "每天",
        RecurrenceType.Weekdays => "工作日",
        RecurrenceType.Weekends => "周末",
        RecurrenceType.Weekly => "每周",
        RecurrenceType.Monthly => "每月",
        _ => string.Empty,
    };

    [JsonIgnore]
    public Visibility RecurrenceVisibility =>
        Recurrence != RecurrenceType.None && !IsCompleted ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>User-defined tags. Stored as a JSON array in SQLite; split on spaces or commas in the UI.</summary>
    [JsonPropertyName("tags")]
    public List<string> Tags
    {
        get => _tags;
        set
        {
            _tags = NormalizeTags(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(TagsText));
            OnPropertyChanged(nameof(TagsVisibility));
        }
    }

    [JsonIgnore]
    public string TagsText => string.Join("  ", _tags.Select(tag => "#" + tag));

    [JsonIgnore]
    public Visibility TagsVisibility => _tags.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    private static IEnumerable<string> SplitTagTokens(string? text) =>
        (text ?? string.Empty)
            .Replace('#', ' ')
            .Split(TagSeparators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Best-effort normalization used for persisted/legacy data (dedupe, trim, cap limits).</summary>
    public static List<string> NormalizeTags(IEnumerable<string>? raw)
    {
        var result = new List<string>();
        if (raw is null) return result;
        foreach (var item in raw)
        {
            foreach (var token in SplitTagTokens(item))
            {
                var tag = token.Length > MaxTagLength ? token[..MaxTagLength] : token;
                if (tag.Length == 0) continue;
                if (result.Any(existing => string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase))) continue;
                if (result.Count >= MaxTagCount) return result;
                result.Add(tag);
            }
        }
        return result;
    }

    /// <summary>Strict parsing for user input; surfaces a friendly message instead of silently truncating.</summary>
    public static bool TryParseTags(string? text, out List<string> tags, out string? error)
    {
        tags = new List<string>();
        error = null;
        foreach (var token in SplitTagTokens(text))
        {
            if (token.Length > MaxTagLength)
            {
                error = $"单个标签最多 {MaxTagLength} 个字符：{token[..Math.Min(token.Length, 14)]}…";
                return false;
            }
            if (tags.Any(existing => string.Equals(existing, token, StringComparison.OrdinalIgnoreCase))) continue;
            if (tags.Count >= MaxTagCount)
            {
                error = $"每个任务最多添加 {MaxTagCount} 个标签。";
                return false;
            }
            tags.Add(token);
        }
        return true;
    }

    // ---- palette ---------------------------------------------------------

    private static SolidColorBrush Brush(byte r, byte g, byte b) =>
        new(Color.FromArgb(255, r, g, b));

    private static readonly SolidColorBrush TransparentBrush = new(Color.FromArgb(0, 0, 0, 0));
    private static readonly SolidColorBrush AccentBrush = Brush(59, 111, 245);
    private static readonly SolidColorBrush PrimaryTextBrush = Brush(31, 41, 55);
    private static readonly SolidColorBrush CompletedTextBrush = Brush(148, 163, 184);
    private static readonly SolidColorBrush CircleIdleBrush = Brush(203, 213, 225);
    private static readonly SolidColorBrush DangerBrush = Brush(229, 72, 77);
    private static readonly SolidColorBrush DangerSoftBrush = Brush(254, 236, 236);
    private static readonly SolidColorBrush AccentSoftBrush = Brush(234, 241, 255);
    private static readonly SolidColorBrush NeutralSoftBrush = Brush(241, 245, 249);
    private static readonly SolidColorBrush NeutralTextBrush = Brush(100, 116, 139);
    private static readonly SolidColorBrush HighBrush = Brush(229, 72, 77);
    private static readonly SolidColorBrush MediumBrush = Brush(245, 158, 11);
    private static readonly SolidColorBrush LowBrush = Brush(59, 130, 246);

    // ---- computed / view-only state --------------------------------------

    [JsonIgnore]
    public SolidColorBrush CircleFill => IsCompleted ? AccentBrush : TransparentBrush;

    [JsonIgnore]
    public SolidColorBrush CircleStroke => IsCompleted ? AccentBrush : CircleIdleBrush;

    [JsonIgnore]
    public Visibility CheckVisibility => IsCompleted ? Visibility.Visible : Visibility.Collapsed;

    [JsonIgnore]
    public SolidColorBrush TitleForeground => IsCompleted ? CompletedTextBrush : PrimaryTextBrush;

    [JsonIgnore]
    public TextDecorations TitleDecorations => IsCompleted ? TextDecorations.Strikethrough : TextDecorations.None;

    [JsonIgnore]
    public Visibility PriorityVisibility =>
        Priority > 0 && !IsCompleted ? Visibility.Visible : Visibility.Collapsed;

    [JsonIgnore]
    public SolidColorBrush PriorityBrush => Priority switch
    {
        3 => HighBrush,
        2 => MediumBrush,
        1 => LowBrush,
        _ => TransparentBrush,
    };

    [JsonIgnore]
    public string PriorityLabel => Priority switch
    {
        3 => "高优先级",
        2 => "中优先级",
        1 => "低优先级",
        _ => string.Empty,
    };

    [JsonIgnore]
    public Visibility DueVisibility => DueDate.HasValue ? Visibility.Visible : Visibility.Collapsed;

    [JsonIgnore]
    public Visibility ReminderVisibility =>
        DueDate.HasValue && ReminderEnabled && !IsCompleted ? Visibility.Visible : Visibility.Collapsed;

    [JsonIgnore]
    public string ReminderText =>
        $"{EffectiveReminderTime.ToString("HH:mm", CultureInfo.InvariantCulture)} 提醒";

    [JsonIgnore]
    public Visibility NotesVisibility =>
        string.IsNullOrWhiteSpace(Notes) ? Visibility.Collapsed : Visibility.Visible;

    [JsonIgnore]
    public Visibility MetaVisibility =>
        DueDate.HasValue || !string.IsNullOrWhiteSpace(Notes) ? Visibility.Visible : Visibility.Collapsed;

    [JsonIgnore]
    public string DueText
    {
        get
        {
            if (!DueDate.HasValue) return string.Empty;
            var d = DueDate.Value;
            var today = DateOnly.FromDateTime(DateTime.Today);
            var friendly = d == today
                ? "今天"
                : d == today.AddDays(1)
                    ? "明天"
                    : d == today.AddDays(-1)
                        ? "昨天"
                        : d.Year == today.Year
                            ? $"{d.Month}月{d.Day}日"
                            : $"{d.Year}年{d.Month}月{d.Day}日";
            return !IsCompleted && d < today ? $"已逾期 · {friendly}" : friendly;
        }
    }

    [JsonIgnore]
    public SolidColorBrush DueForeground
    {
        get
        {
            if (IsCompleted) return CompletedTextBrush;
            if (!DueDate.HasValue) return NeutralTextBrush;
            var today = DateOnly.FromDateTime(DateTime.Today);
            if (DueDate.Value < today) return DangerBrush;
            if (DueDate.Value == today) return AccentBrush;
            return NeutralTextBrush;
        }
    }

    [JsonIgnore]
    public SolidColorBrush DueBackground
    {
        get
        {
            if (IsCompleted) return NeutralSoftBrush;
            if (!DueDate.HasValue) return NeutralSoftBrush;
            var today = DateOnly.FromDateTime(DateTime.Today);
            if (DueDate.Value < today) return DangerSoftBrush;
            if (DueDate.Value == today) return AccentSoftBrush;
            return NeutralSoftBrush;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
