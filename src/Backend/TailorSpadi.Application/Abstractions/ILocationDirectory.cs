namespace TailorSpadi.Application.Abstractions;

public sealed record StateLocations(string State, string[] Cities);

public interface ILocationDirectory
{
    Task<List<StateLocations>> ReadAsync(CancellationToken cancellationToken);
}

public static class LocationValidation
{
    public static async Task ValidateChangeAsync(this ILocationDirectory directory,
        string country, string state, string city, string previousCountry, string previousState, string previousCity,
        CancellationToken cancellationToken)
    {
        state = state?.Trim() ?? "";
        city = city?.Trim() ?? "";
        if (country == previousCountry && state == previousState && city == previousCity)
        {
            return;
        }
        if (!string.Equals(country?.Trim(), "Nigeria", StringComparison.OrdinalIgnoreCase))
        {
            throw Common.ProblemException.BadRequest("invalid_country", "Select a location in Nigeria.");
        }
        if (state.Length == 0 && city.Length == 0)
        {
            return;
        }

        var states = await directory.ReadAsync(cancellationToken);
        if (!states.Any(row => row.State == state
            && (city.Length == 0 || row.Cities.Contains(city))))
        {
            throw Common.ProblemException.BadRequest("invalid_location", "Choose a listed state and a city within that state.");
        }
    }
}
