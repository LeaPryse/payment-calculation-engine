using System.Globalization;
using System.Text.Json;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

public static class EventJsonParser
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>
    /// Parses {EventId, StartDate, EndDate, Data}. Property names are case-sensitive. Dates must be "yyyy-MM-dd".
    /// Failure: InvalidJson | MissingField | InvalidDate.
    /// </summary>
    public static Result<CalculationRequest> Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Invalid(ErrorCode.InvalidJson, "Input is empty.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return ParseRoot(document.RootElement);
        }
        catch (JsonException ex)
        {
            return Invalid(ErrorCode.InvalidJson, $"Input is not valid JSON: {ex.Message}");
        }
    }

    private static Result<CalculationRequest> ParseRoot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Invalid(ErrorCode.InvalidJson, "Root must be a JSON object.");
        }

        var errors = new List<CalculationError>();
        var eventId = ReadString(root, "EventId", errors);
        var startDate = ReadDate(root, "StartDate", errors);
        var endDate = ReadDate(root, "EndDate", errors);
        var data = ReadData(root, errors);

        return errors.Count > 0
            ? Result<CalculationRequest>.Failure(errors)
            : Result<CalculationRequest>.Success(new CalculationRequest(eventId!, startDate!.Value, endDate!.Value, data!));
    }

    private static string? ReadString(JsonElement root, string name, List<CalculationError> errors)
    {
        if (!TryGetPresent(root, name, out var element))
        {
            errors.Add(CalculationError.Validation(ErrorCode.MissingField, $"'{name}' is missing or null."));
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            errors.Add(CalculationError.Validation(ErrorCode.MissingField, $"'{name}' must be a string."));
            return null;
        }

        return element.GetString();
    }

    private static DateOnly? ReadDate(JsonElement root, string name, List<CalculationError> errors)
    {
        if (!TryGetPresent(root, name, out var element))
        {
            errors.Add(CalculationError.Validation(ErrorCode.MissingField, $"'{name}' is missing or null."));
            return null;
        }

        if (element.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(element.GetString(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        errors.Add(CalculationError.Validation(ErrorCode.InvalidDate, $"'{name}' must be a date in the format {DateFormat}."));
        return null;
    }

    private static EventData? ReadData(JsonElement root, List<CalculationError> errors)
    {
        if (!TryGetPresent(root, "Data", out var element))
        {
            errors.Add(CalculationError.Validation(ErrorCode.MissingField, "'Data' is missing or null."));
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(CalculationError.Validation(ErrorCode.MissingField, "'Data' must be a JSON object."));
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var text = ToText(property.Value);
            if (text is not null)
            {
                values[property.Name] = text;
            }
        }

        return new EventData(values);
    }

    private static string? ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.GetRawText()
    };

    private static bool TryGetPresent(JsonElement root, string name, out JsonElement element) =>
        root.TryGetProperty(name, out element) && element.ValueKind != JsonValueKind.Null;

    private static Result<CalculationRequest> Invalid(ErrorCode code, string message) =>
        Result<CalculationRequest>.Failure(CalculationError.Validation(code, message));
}
