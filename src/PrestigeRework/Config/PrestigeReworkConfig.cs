using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;

namespace PrestigeRework.Config;

/// <summary>
/// Config for the prestige rework. Written to / read from config/config.json next to the mod dll.
/// The prestige conditions are deliberately NOT configurable: they always stay exactly as SPT 5.0 ships them.
/// </summary>
public class PrestigeReworkConfig
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    /// <summary>Master switch. When false nothing is changed and the vanilla prestige flow (wipe + character recreation) is used.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The character is never reset, so transferring items is meaningless.
    /// true  = empty the item transfer filters of every prestige level so no item can be selected (players just press next).
    /// false = leave the vanilla transfer filters untouched.
    /// This only changes the item transfer page; the prestige conditions/rewards are not touched.
    /// </summary>
    public bool DisableItemTransfer { get; set; } = true;

    /// <summary>Grant the prestige achievement of the newly reached level (same ids the vanilla flow uses).</summary>
    public bool GrantAchievements { get; set; } = true;

    /// <summary>How long reward items stay in the inbox of the player (seconds, 31536000 = 1 year).</summary>
    public long RewardMailStorageSeconds { get; set; } = 31536000;

    [JsonIgnore]
    public string FilePath { get; set; } = string.Empty;

    public static PrestigeReworkConfig Load<TLogger>(ISptLogger<TLogger> logger)
    {
        var modDir = Path.GetDirectoryName(typeof(PrestigeReworkConfig).Assembly.Location) ?? ".";
        var path = Path.Combine(modDir, "config", "config.json");
        var defaults = new PrestigeReworkConfig { FilePath = path };

        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(defaults, SerializerOptions));
                logger.Info($"[PrestigeRework] Created default config: {path}");
                return defaults;
            }

            var loaded = JsonSerializer.Deserialize<PrestigeReworkConfig>(File.ReadAllText(path), SerializerOptions);
            if (loaded == null)
            {
                logger.Warning($"[PrestigeRework] Config at {path} was empty, using defaults.");
                return defaults;
            }

            loaded.FilePath = path;
            return loaded;
        }
        catch (Exception ex)
        {
            logger.Error($"[PrestigeRework] Failed to read config at {path}, using defaults: {ex.Message}");
            return defaults;
        }
    }
}
