using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace GameFeelLab.Game;

/// <summary>Theme and language. Until the player picks one, both follow the system.</summary>
public sealed record Settings(ThemeName? Theme = null, Language? Language = null)
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameFeelLab", "settings.json");

    [JsonIgnore]
    public ThemeName ThemeOrSystem => Theme ?? SystemTheme();

    [JsonIgnore]
    public Language LanguageOrSystem => Language
        ?? (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? Game.Language.Pt : Game.Language.En);

    /// <summary>A missing or damaged file is not a reason to stop the game: it starts with the defaults.</summary>
    public static Settings Load()
    {
        try
        {
            var saved = File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new() : new();
            // JSON accepts any number for an enum, so a value that does not exist counts as not chosen.
            return new Settings(
                saved.Theme is { } theme && Enum.IsDefined(theme) ? theme : null,
                saved.Language is { } language && Enum.IsDefined(language) ? language : null);
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Settings ignored: {error.Message}");
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Settings not saved: {error.Message}");
        }
    }

    /// <summary>Only Windows is asked; elsewhere the game starts dark.</summary>
    private static ThemeName SystemTheme()
    {
        if (!OperatingSystem.IsWindows()) return ThemeName.Dark;
        var light = Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0);
        return light is 1 ? ThemeName.Light : ThemeName.Dark;
    }
}
