using Avalonia.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.IO;

namespace Ev3Emulator.Settings;

public sealed class KeyBindings
{
    public Key Up { get; set; } = Key.W;
    public Key Down { get; set; } = Key.S;
    public Key Left { get; set; } = Key.A;
    public Key Right { get; set; } = Key.D;
    public Key Back { get; set; } = Key.Q;
    public Key Center { get; set; } = Key.Space;
}

public sealed class AppSettingsData
{
    public int ZoomSizePercent { get; set; } = AppSettings.DefaultZoomSizePercent;
    public int SoundVolumePercent { get; set; } = AppSettings.DefaultSoundVolumePercent;
    public KeyBindings Keys { get; set; } = new KeyBindings();
}

public static class AppSettings
{
    public const int MinZoomSizePercent = 50;
    public const int MaxZoomSizePercent = 100;
    public const int DefaultZoomSizePercent = 88;
    public const int MinSoundVolumePercent = 0;
    public const int MaxSoundVolumePercent = 100;
    public const int DefaultSoundVolumePercent = 100;

    public static int ZoomSizePercent { get; set; } = DefaultZoomSizePercent;
    public static int SoundVolumePercent { get; set; } = DefaultSoundVolumePercent;
    public static KeyBindings Keys { get; set; } = new KeyBindings();

    public static event Action Changed;

    private static readonly string SettingsDirectory;
    private static readonly string SettingsFile;
    private static readonly JsonSerializerSettings SerializerSettings = CreateSerializerSettings();

    static AppSettings()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(root))
            root = AppContext.BaseDirectory;

        SettingsDirectory = Path.Combine(root, "Ev3Emulator");
        SettingsFile = Path.Combine(SettingsDirectory, "settings.json");
        Load();
    }

    public static void Load()
    {
        if (!File.Exists(SettingsFile))
            return;

        try
        {
            AppSettingsData data = JsonConvert.DeserializeObject<AppSettingsData>(
                File.ReadAllText(SettingsFile), SerializerSettings);
            if (data is null)
                return;

            ZoomSizePercent = Math.Clamp(data.ZoomSizePercent, MinZoomSizePercent, MaxZoomSizePercent);
            SoundVolumePercent = Math.Clamp(data.SoundVolumePercent, MinSoundVolumePercent, MaxSoundVolumePercent);
            Keys = data.Keys ?? new KeyBindings();
            NormalizeKeys();
        }
        catch
        {
            // Keep defaults when the settings file is missing, corrupt, or unreadable.
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            AppSettingsData data = new AppSettingsData
            {
                ZoomSizePercent = ZoomSizePercent,
                SoundVolumePercent = SoundVolumePercent,
                Keys = Keys
            };
            File.WriteAllText(SettingsFile, JsonConvert.SerializeObject(data, SerializerSettings));
        }
        catch
        {
            // Settings are best-effort; failing to save must not break the emulator.
        }

        Changed?.Invoke();
    }

    public static void ResetToDefaults()
    {
        ZoomSizePercent = DefaultZoomSizePercent;
        SoundVolumePercent = DefaultSoundVolumePercent;
        Keys = new KeyBindings();
        Save();
    }

    private static void NormalizeKeys()
    {
        if (Keys.Up == Key.None) Keys.Up = Key.W;
        if (Keys.Down == Key.None) Keys.Down = Key.S;
        if (Keys.Left == Key.None) Keys.Left = Key.A;
        if (Keys.Right == Key.None) Keys.Right = Key.D;
        if (Keys.Back == Key.None) Keys.Back = Key.Q;
        if (Keys.Center == Key.None) Keys.Center = Key.Space;
    }

    private static JsonSerializerSettings CreateSerializerSettings()
    {
        JsonSerializerSettings settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented
        };
        settings.Converters.Add(new StringEnumConverter());
        return settings;
    }
}
