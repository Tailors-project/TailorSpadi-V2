using System.Text.Json;
using TailorSpadi.Application.Common;

namespace TailorSpadi.Application.Features.Commerce;

internal static class CommerceInput
{
    public static string Text(string? value, int maxLength, string field, bool required = true)
    {
        string trimmed = value?.Trim() ?? string.Empty;
        if ((required && trimmed.Length == 0) || trimmed.Length > maxLength || trimmed.Contains('\0'))
        {
            throw ProblemException.BadRequest("invalid_field", $"Enter a valid {field} (up to {maxLength} characters).");
        }

        return trimmed;
    }

    public static void CheckUnit(string? unit)
    {
        if (unit is not ("cm" or "in"))
        {
            throw ProblemException.BadRequest("invalid_unit", "Choose centimetres or inches.");
        }
    }

    public static string Measurements(Dictionary<string, decimal>? input)
    {
        if (input is null || input.Count > 64)
        {
            throw ProblemException.BadRequest("invalid_measurements", "Supply up to 64 named measurements.");
        }

        var values = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach ((string rawName, decimal value) in input)
        {
            string name = Text(rawName, 80, "measurement name");
            if (value <= 0 || value > 10000 || !values.TryAdd(name, value))
            {
                throw ProblemException.BadRequest("invalid_measurements", "Each measurement needs a unique name and a positive value up to 10000.");
            }
        }

        return JsonSerializer.Serialize(values);
    }

    public static Dictionary<string, decimal> ReadMeasurements(string json) =>
        new(JsonSerializer.Deserialize<Dictionary<string, decimal>>(json)!, StringComparer.OrdinalIgnoreCase);

    public static ProblemException NotFound() => ProblemException.NotFound("record_not_found", "This record is unavailable.");
}
