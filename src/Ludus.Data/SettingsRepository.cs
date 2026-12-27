using Ludus.Domain;

namespace Ludus.Data;

public class SettingsRepository(Database database) : ISettingsRepository
{
    private static readonly IReadOnlyDictionary<GameOrder, string> Orders = new Dictionary<GameOrder, string>
    {
        [GameOrder.LastPlayed] = "last_played", [GameOrder.Name] = "name"
    };

    public AppSettings Get() => Read("settings");

    public AppSettings GetDefaults() => Read("setting_defaults");

    public void Save(AppSettings settings) =>
        database.Execute(
            """
            UPDATE settings SET
                monitor_id = $monitorId,
                columns = $columns,
                meter_interval_seconds = $meterIntervalSeconds,
                start_with_windows = $startWithWindows,
                max_pin_attempts = $maxPinAttempts,
                pin_wait_seconds = $pinWaitSeconds,
                mark_adult = $markAdult,
                close_store_window = $closeStoreWindow,
                language = $language,
                theme = $theme,
                game_order = $gameOrder,
                steam_tag_limit = $steamTagLimit
            """,
            ("$monitorId", settings.MonitorId),
            ("$columns", settings.Columns),
            ("$meterIntervalSeconds", settings.MeterIntervalSeconds),
            ("$startWithWindows", settings.StartWithWindows),
            ("$maxPinAttempts", settings.MaxPinAttempts),
            ("$pinWaitSeconds", settings.PinWaitSeconds),
            ("$markAdult", settings.MarkAdult),
            ("$closeStoreWindow", settings.CloseStoreWindow),
            ("$language", settings.Language),
            ("$theme", settings.Theme?.ToString().ToLowerInvariant()),
            ("$gameOrder", Orders[settings.Order]),
            ("$steamTagLimit", settings.SteamTagLimit));

    private AppSettings Read(string table) =>
        database.Query(
            $"""
            SELECT monitor_id, columns, meter_interval_seconds, start_with_windows, max_pin_attempts, pin_wait_seconds,
                   mark_adult, close_store_window, language, theme, game_order, steam_tag_limit
            FROM {table}
            """,
            r => new AppSettings(
                Database.ToNullableText(r, 0), r.GetInt32(1), r.GetInt32(2), r.GetBoolean(3), r.GetInt32(4), r.GetInt32(5),
                r.GetBoolean(6), r.GetBoolean(7)) 
            {
                Language = Database.ToNullableText(r, 8),
                Theme = Database.ToNullableText(r, 9) is { } theme ? Enum.Parse<Theme>(theme, ignoreCase: true) : null,
                // One of a later version is read as the usual one.
                Order = Orders.FirstOrDefault(o => o.Value == r.GetString(10)).Key,
                SteamTagLimit = r.GetInt32(11)
            }).Single();
}
