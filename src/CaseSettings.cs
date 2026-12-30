using System.Text.Json;

namespace MedicalSICC;

internal sealed record CaseSettings(int Price, int Width, int Height)
{
    public static CaseSettings Load(string folder)
    {
        var path = Path.Combine(folder, "config.json");
        if (!File.Exists(path))
        {
            using var defaults = typeof(CaseSettings).Assembly.GetManifestResourceStream("MedicalSICC.config.json")!;
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            defaults.CopyTo(file);
        }

        try
        {
            var settings = JsonSerializer.Deserialize<CaseSettings>(File.ReadAllText(path), JsonSerializerOptions.Web);
            if (settings is not { Price: > 0, Width: > 0, Height: > 0 })
                throw new InvalidDataException($"Check {path}. Price, width and height must be positive integers.");
            return settings;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid JSON in {path}. {ex.Message}", ex);
        }
    }
}
