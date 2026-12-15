using System.Diagnostics.CodeAnalysis;

namespace PaymentEngine.Domain;

public sealed class EventData
{
    public EventData(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Values = new Dictionary<string, string>(values, StringComparer.Ordinal);
    }

    public static EventData Empty { get; } = new(new Dictionary<string, string>());

    public IReadOnlyDictionary<string, string> Values { get; }

    public bool TryGet(string key, [NotNullWhen(true)] out string? value) =>
        Values.TryGetValue(key, out value);
}
