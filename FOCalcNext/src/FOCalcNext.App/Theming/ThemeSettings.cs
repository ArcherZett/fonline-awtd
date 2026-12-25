using System.Text.Json;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.App.Theming;

public sealed class UiSettings
{
    public ThemeMode Theme { get; set; } = ThemeMode.Light;
    public bool SaveSettings { get; set; } = true;
    public bool StepX3 { get; set; }
    public bool AutoPerkDialog { get; set; } = true;
    public bool IgnoreQuestRequirements { get; set; }
    public bool DisableParamColors { get; set; }
    public bool EnableSkillColors { get; set; } = true;
    public bool UseBuildCode { get; set; }
    public bool NoBuildCodeFilename { get; set; }
    public bool DisableBarcode { get; set; }
}

public static class ThemeSettings
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FOCalcNext");

    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

    public static UiSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new UiSettings();

            string json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<UiSettings>(json);
            if (settings == null)
                return new UiSettings();

            if (!Enum.IsDefined(typeof(ThemeMode), settings.Theme))
                settings.Theme = ThemeMode.Light;

            if (!settings.SaveSettings)
            {
                return new UiSettings
                {
                    Theme = settings.Theme,
                    SaveSettings = false
                };
            }

            return settings;
        }
        catch (Exception)
        {
            // Fall back to defaults if user settings file is unreadable.
        }
        return new UiSettings();
    }

    public static void SaveSettings(UiSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            var toWrite = settings.SaveSettings
                ? settings
                : new UiSettings { Theme = settings.Theme, SaveSettings = false };
            string json = JsonSerializer.Serialize(toWrite, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception)
        {
            // Non-fatal UI preference write failure.
        }
    }

    public static ThemeMode Load() => LoadSettings().Theme;

    public static void Save(ThemeMode mode)
    {
        var current = LoadSettings();
        current.Theme = mode;
        SaveSettings(current);
    }
}
