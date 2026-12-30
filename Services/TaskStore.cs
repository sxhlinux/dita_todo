using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using TickTickLite.Models;

namespace TickTickLite.Services;

/// <summary>
/// Stores tasks in a local SQLite database under %LOCALAPPDATA%\TickTickLite\tasks.db.
/// Data written by v1.0/v1.1 (tasks.json) is imported automatically on first start and the old
/// JSON file is kept as a timestamped backup. Set TICKTICK_LITE_DATA_DIR to redirect storage.
/// </summary>
public sealed class TaskStore
{
    private const int SchemaVersion = 5;
    private const string LegacyImportedKey = "legacy_json_imported";

    private static readonly JsonSerializerOptions LegacyJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions TagJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _directory;
    private readonly string _databasePath;
    private readonly string _legacyJsonPath;

    public string DatabasePath => _databasePath;

    public TaskStore() : this(ResolveDirectory())
    {
    }

    public TaskStore(string directory)
    {
        _directory = directory;
        _databasePath = Path.Combine(directory, "tasks.db");
        _legacyJsonPath = Path.Combine(directory, "tasks.json");
    }

    private static string ResolveDirectory()
    {
        var custom = Environment.GetEnvironmentVariable("TICKTICK_LITE_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(custom)) return custom;
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TickTickLite");
    }

    // ---------------------------------------------------------------------
    // Public API
    // ---------------------------------------------------------------------

    public List<TodoItem> Load()
    {
        try
        {
            return LoadCore();
        }
        catch (SqliteException)
        {
            // Never silently discard a damaged database: set it aside and start with a fresh schema.
            BackupCorruptDatabase();
            try
            {
                return LoadCore();
            }
            catch
            {
                return new List<TodoItem>();
            }
        }
    }

    public void Save(IEnumerable<TodoItem> items)
    {
        var snapshot = items.ToList();
        Directory.CreateDirectory(_directory);

        using var connection = OpenConnection();
        EnsureSchema(connection);
        using var transaction = connection.BeginTransaction();

        // The app always hands over the complete task list, so a transactional replace keeps
        // inserts, edits, completions, deletions and undo in one atomic commit.
        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM tasks;";
            clear.ExecuteNonQuery();
        }

        using (var insert = CreateInsertCommand(connection, transaction))
        {
            foreach (var task in snapshot)
            {
                BindTask(insert, task);
                insert.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    // ---------------------------------------------------------------------
    // Small key/value settings stored in app_meta (Kanban sort preferences)
    // ---------------------------------------------------------------------

    public string? GetMeta(string key)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM app_meta WHERE key = $key LIMIT 1;";
            command.Parameters.AddWithValue("$key", key);
            return command.ExecuteScalar() as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void SetMeta(string key, string value)
    {
        Directory.CreateDirectory(_directory);
        using var connection = OpenConnection();
        EnsureSchema(connection);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_meta (key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    // ---------------------------------------------------------------------
    // SQLite plumbing
    // ---------------------------------------------------------------------

    private SqliteConnection OpenConnection()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        return connection;
    }

    private static void EnsureSchema(SqliteConnection connection)
    {
        using (var journal = connection.CreateCommand())
        {
            // The app is single-user and writes short transactions, so the classic rollback
            // journal is enough and keeps the data directory to one tidy tasks.db file.
            journal.CommandText = "PRAGMA journal_mode = DELETE;";
            journal.ExecuteScalar();
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE TABLE IF NOT EXISTS tasks (
                id            TEXT PRIMARY KEY NOT NULL,
                title         TEXT NOT NULL,
                notes         TEXT NOT NULL DEFAULT '',
                is_completed  INTEGER NOT NULL DEFAULT 0 CHECK (is_completed IN (0, 1)),
                priority      INTEGER NOT NULL DEFAULT 0 CHECK (priority BETWEEN 0 AND 3),
                due_date      TEXT NULL,
                created_at    TEXT NOT NULL,
                completed_at  TEXT NULL,
                reminder_enabled      INTEGER NOT NULL DEFAULT 1 CHECK (reminder_enabled IN (0, 1)),
                reminder_time         TEXT NULL,
                reminder_notified_at  TEXT NULL,
                is_in_progress INTEGER NOT NULL DEFAULT 0 CHECK (is_in_progress IN (0, 1)),
                manual_order   INTEGER NOT NULL DEFAULT 0,
                recurrence INTEGER NOT NULL DEFAULT 0 CHECK (recurrence BETWEEN 0 AND 5),
                recurrence_series_id TEXT NULL,
                is_recurrence_generated INTEGER NOT NULL DEFAULT 0 CHECK (is_recurrence_generated IN (0, 1)),
                tags          TEXT NOT NULL DEFAULT '[]'
            );
            CREATE INDEX IF NOT EXISTS idx_tasks_due_date ON tasks (due_date);
            CREATE TABLE IF NOT EXISTS app_meta (
                key    TEXT PRIMARY KEY NOT NULL,
                value  TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();

        // Databases created by v1.2 and earlier predate the reminder columns.
        EnsureColumn(connection, "tasks", "reminder_enabled", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumn(connection, "tasks", "reminder_time", "TEXT NULL");
        EnsureColumn(connection, "tasks", "reminder_notified_at", "TEXT NULL");
        EnsureColumn(connection, "tasks", "is_in_progress", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "tasks", "manual_order", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "tasks", "recurrence", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "tasks", "recurrence_series_id", "TEXT NULL");
        EnsureColumn(connection, "tasks", "is_recurrence_generated", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "tasks", "tags", "TEXT NOT NULL DEFAULT '[]'");

        using var version = connection.CreateCommand();
        version.CommandText = $"PRAGMA user_version = {SchemaVersion};";
        version.ExecuteNonQuery();
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        var exists = false;
        using (var info = connection.CreateCommand())
        {
            info.CommandText = $"PRAGMA table_info({table});";
            using var reader = info.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
        }

        if (exists) return;
        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
    }

    private static SqliteCommand CreateInsertCommand(SqliteConnection connection, SqliteTransaction? transaction)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO tasks (
                id, title, notes, is_completed, priority, due_date, created_at, completed_at,
                reminder_enabled, reminder_time, reminder_notified_at,
                is_in_progress, manual_order,
                recurrence, recurrence_series_id, is_recurrence_generated, tags
            )
            VALUES (
                $id, $title, $notes, $is_completed, $priority, $due_date, $created_at, $completed_at,
                $reminder_enabled, $reminder_time, $reminder_notified_at,
                $is_in_progress, $manual_order,
                $recurrence, $recurrence_series_id, $is_recurrence_generated, $tags
            );
            """;
        command.Parameters.Add("$id", SqliteType.Text);
        command.Parameters.Add("$title", SqliteType.Text);
        command.Parameters.Add("$notes", SqliteType.Text);
        command.Parameters.Add("$is_completed", SqliteType.Integer);
        command.Parameters.Add("$priority", SqliteType.Integer);
        command.Parameters.Add("$due_date", SqliteType.Text);
        command.Parameters.Add("$created_at", SqliteType.Text);
        command.Parameters.Add("$completed_at", SqliteType.Text);
        command.Parameters.Add("$reminder_enabled", SqliteType.Integer);
        command.Parameters.Add("$reminder_time", SqliteType.Text);
        command.Parameters.Add("$reminder_notified_at", SqliteType.Text);
        command.Parameters.Add("$is_in_progress", SqliteType.Integer);
        command.Parameters.Add("$manual_order", SqliteType.Integer);
        command.Parameters.Add("$recurrence", SqliteType.Integer);
        command.Parameters.Add("$recurrence_series_id", SqliteType.Text);
        command.Parameters.Add("$is_recurrence_generated", SqliteType.Integer);
        command.Parameters.Add("$tags", SqliteType.Text);
        return command;
    }

    private static void BindTask(SqliteCommand command, TodoItem task)
    {
        command.Parameters["$id"].Value = task.Id;
        command.Parameters["$title"].Value = task.Title;
        command.Parameters["$notes"].Value = task.Notes;
        command.Parameters["$is_completed"].Value = task.IsCompleted ? 1 : 0;
        command.Parameters["$priority"].Value = task.Priority;
        command.Parameters["$due_date"].Value = task.DueDate.HasValue
            ? task.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : DBNull.Value;
        command.Parameters["$created_at"].Value = task.CreatedAt.ToString("O", CultureInfo.InvariantCulture);
        command.Parameters["$completed_at"].Value = task.CompletedAt.HasValue
            ? task.CompletedAt.Value.ToString("O", CultureInfo.InvariantCulture)
            : DBNull.Value;
        command.Parameters["$reminder_enabled"].Value = task.ReminderEnabled ? 1 : 0;
        command.Parameters["$reminder_time"].Value = task.ReminderTime.HasValue
            ? task.ReminderTime.Value.ToString("HH:mm", CultureInfo.InvariantCulture)
            : DBNull.Value;
        command.Parameters["$reminder_notified_at"].Value = task.ReminderNotifiedAt.HasValue
            ? task.ReminderNotifiedAt.Value.ToString("O", CultureInfo.InvariantCulture)
            : DBNull.Value;
        command.Parameters["$is_in_progress"].Value = task.IsInProgress ? 1 : 0;
        command.Parameters["$manual_order"].Value = task.ManualOrder;
        command.Parameters["$recurrence"].Value = (int)task.Recurrence;
        command.Parameters["$recurrence_series_id"].Value = task.RecurrenceSeriesId is null
            ? DBNull.Value
            : task.RecurrenceSeriesId;
        command.Parameters["$is_recurrence_generated"].Value = task.IsRecurrenceGenerated ? 1 : 0;
        command.Parameters["$tags"].Value = JsonSerializer.Serialize(task.Tags, TagJsonOptions);
    }

    private List<TodoItem> LoadCore()
    {
        Directory.CreateDirectory(_directory);
        using var connection = OpenConnection();
        EnsureSchema(connection);
        MigrateLegacyJsonIfNeeded(connection);
        return ReadTasks(connection);
    }

    private static List<TodoItem> ReadTasks(SqliteConnection connection)
    {
        var tasks = new List<TodoItem>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, title, notes, is_completed, priority, due_date, created_at, completed_at,
                   reminder_enabled, reminder_time, reminder_notified_at,
                   is_in_progress, manual_order,
                   recurrence, recurrence_series_id, is_recurrence_generated, tags
            FROM tasks
            ORDER BY created_at;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var title = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var task = new TodoItem
            {
                Id = reader.IsDBNull(0) || string.IsNullOrWhiteSpace(reader.GetString(0))
                    ? Guid.NewGuid().ToString("N")
                    : reader.GetString(0),
                Title = string.IsNullOrEmpty(title) ? "（未命名任务）" : title,
                Notes = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                IsCompleted = !reader.IsDBNull(3) && reader.GetInt64(3) != 0,
                Priority = reader.IsDBNull(4) ? 0 : (int)Math.Clamp(reader.GetInt64(4), 0, 3),
                DueDate = reader.IsDBNull(5)
                    ? null
                    : DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                CreatedAt = reader.IsDBNull(6)
                    ? DateTime.Now
                    : DateTime.Parse(reader.GetString(6), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                CompletedAt = reader.IsDBNull(7)
                    ? null
                    : DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                ReminderEnabled = reader.IsDBNull(8) || reader.GetInt64(8) != 0,
                ReminderTime = reader.IsDBNull(9)
                    ? null
                    : TimeOnly.ParseExact(reader.GetString(9), "HH:mm", CultureInfo.InvariantCulture),
                ReminderNotifiedAt = reader.IsDBNull(10)
                    ? null
                    : DateTime.Parse(reader.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                IsInProgress = !reader.IsDBNull(11) && reader.GetInt64(11) != 0,
                ManualOrder = reader.IsDBNull(12) ? 0 : (int)Math.Clamp(reader.GetInt64(12), int.MinValue, int.MaxValue),
                Recurrence = reader.IsDBNull(13)
                    ? RecurrenceType.None
                    : (RecurrenceType)(int)Math.Clamp(reader.GetInt64(13), 0, 5),
                RecurrenceSeriesId = reader.IsDBNull(14) ? null : reader.GetString(14),
                IsRecurrenceGenerated = !reader.IsDBNull(15) && reader.GetInt64(15) != 0,
                Tags = ReadTags(reader.IsDBNull(16) ? null : reader.GetString(16)),
            };
            tasks.Add(task);
        }
        return tasks;
    }

    private static List<string> ReadTags(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            return TodoItem.NormalizeTags(JsonSerializer.Deserialize<List<string>>(json));
        }
        catch (JsonException)
        {
            return new List<string>();
        }
    }

    // ---------------------------------------------------------------------
    // One-time migration from the v1.0 / v1.1 JSON store
    // ---------------------------------------------------------------------

    private sealed class LegacyData
    {
        [JsonPropertyName("version")]
        public int Version { get; set; } = 1;

        [JsonPropertyName("tasks")]
        public List<TodoItem> Tasks { get; set; } = new();
    }

    private void MigrateLegacyJsonIfNeeded(SqliteConnection connection)
    {
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT value FROM app_meta WHERE key = $key LIMIT 1;";
            check.Parameters.AddWithValue("$key", LegacyImportedKey);
            if (check.ExecuteScalar() is not null) return;
        }

        // Nothing to migrate: leave no marker so a later upgrade can still pick up a JSON file.
        if (!File.Exists(_legacyJsonPath)) return;

        List<TodoItem>? legacyTasks = null;
        var legacyWasCorrupt = false;
        try
        {
            var json = File.ReadAllText(_legacyJsonPath, Encoding.UTF8);
            var data = JsonSerializer.Deserialize<LegacyData>(json, LegacyJsonOptions);
            legacyTasks = NormalizeLegacyTasks(data?.Tasks ?? new List<TodoItem>());
        }
        catch (Exception)
        {
            legacyWasCorrupt = true;
        }

        using (var transaction = connection.BeginTransaction())
        {
            if (legacyTasks is not null)
            {
                using var insert = CreateInsertCommand(connection, transaction);
                foreach (var task in legacyTasks)
                {
                    BindTask(insert, task);
                    insert.ExecuteNonQuery();
                }
            }

            using (var mark = connection.CreateCommand())
            {
                mark.Transaction = transaction;
                mark.CommandText = """
                    INSERT INTO app_meta (key, value) VALUES ($key, $value)
                    ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                    """;
                mark.Parameters.AddWithValue("$key", LegacyImportedKey);
                mark.Parameters.AddWithValue("$value", DateTime.Now.ToString("O", CultureInfo.InvariantCulture));
                mark.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        // The import is committed. Keep the old file as a clearly named backup; the meta marker
        // above guarantees it is never imported twice even if this rename cannot be completed.
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var backup = UniquePath(
                legacyWasCorrupt ? $"tasks.corrupt-{stamp}" : $"tasks.migrated-{stamp}",
                ".json");
            File.Move(_legacyJsonPath, backup);
        }
        catch
        {
            // best-effort: the original JSON remains untouched if it is locked or read-only
        }
    }

    private static List<TodoItem> NormalizeLegacyTasks(List<TodoItem> tasks)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var task in tasks)
        {
            if (string.IsNullOrWhiteSpace(task.Id) || !ids.Add(task.Id))
            {
                task.Id = Guid.NewGuid().ToString("N");
                ids.Add(task.Id);
            }
            if (string.IsNullOrEmpty(task.Title)) task.Title = "（未命名任务）";
            if (task.CreatedAt == default) task.CreatedAt = DateTime.Now;
        }
        return tasks;
    }

    // ---------------------------------------------------------------------
    // Recovery helpers
    // ---------------------------------------------------------------------

    private void BackupCorruptDatabase()
    {
        try
        {
            if (!File.Exists(_databasePath)) return;
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var backup = UniquePath($"tasks.corrupt-{stamp}", ".db");
            File.Move(_databasePath, backup);
            foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
            {
                var sidecar = _databasePath + suffix;
                if (!File.Exists(sidecar)) continue;
                try
                {
                    File.Move(sidecar, backup + suffix);
                }
                catch
                {
                    // sidecar cleanup is best-effort
                }
            }
        }
        catch
        {
            // recovery backup is best-effort; the original failure is handled by the caller
        }
    }

    private string UniquePath(string prefix, string extension)
    {
        var path = Path.Combine(_directory, prefix + extension);
        var counter = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(_directory, $"{prefix}-{counter}{extension}");
            counter++;
        }
        return path;
    }
}
