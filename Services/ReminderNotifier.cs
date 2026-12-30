using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using TickTickLite.Models;

namespace TickTickLite.Services;

/// <summary>
/// Best-effort Windows toast notifications for due reminders. The in-app reminder card is the
/// primary channel; if the system notification service is unavailable the app keeps working.
/// </summary>
internal static class ReminderNotifier
{
    private static bool _initialized;
    private static bool _available;

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        try
        {
            AppNotificationManager.Default.Register();
            _available = true;
            DebugLog("registered");
        }
        catch (Exception ex)
        {
            _available = false;
            DebugLog("register failed: " + ex.Message);
        }
    }

    public static void ShowDueReminder(IReadOnlyList<TodoItem> tasks, DateTime now)
    {
        if (!_available || tasks.Count == 0) return;
        try
        {
            var first = tasks[0];
            var heading = tasks.Count == 1
                ? first.Title
                : $"{first.Title} 等 {tasks.Count} 项任务";
            var detail = tasks.Count == 1
                ? BuildSingleDetail(first, now)
                : $"共 {tasks.Count} 项任务已到提醒时间，请及时处理。";

            var notification = new AppNotificationBuilder()
                .AddArgument("action", "dueReminder")
                .AddText("滴答待办 · 到期提醒")
                .AddText(heading)
                .AddText(detail)
                .BuildNotification();
            AppNotificationManager.Default.Show(notification);
            DebugLog("shown for " + tasks.Count + " task(s)");
        }
        catch (Exception ex)
        {
            DebugLog("show failed: " + ex.Message);
        }
    }

    private static string BuildSingleDetail(TodoItem task, DateTime now)
    {
        if (!task.ReminderAt.HasValue) return "任务已到提醒时间，请及时处理。";
        var at = task.ReminderAt.Value;
        if (at.Date == now.Date)
        {
            return $"今天 {at:HH:mm} 到期，请及时处理。";
        }
        return $"原定 {at:M月d日 HH:mm}，已逾期，请及时处理。";
    }

    private static void DebugLog(string message)
    {
        var path = Environment.GetEnvironmentVariable("TICKTICK_LITE_DEBUG_LOG");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            File.AppendAllText(
                path,
                $"[{DateTime.Now:HH:mm:ss.fff}] ReminderNotifier: {message}{Environment.NewLine}");
        }
        catch
        {
            // diagnostics only
        }
    }
}
