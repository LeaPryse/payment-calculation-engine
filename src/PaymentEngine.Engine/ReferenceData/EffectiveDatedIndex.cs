using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal sealed class EffectiveDatedIndex<T>
{
    private readonly Dictionary<(string Code, string Key), T[]> _entries;
    private readonly Func<T, DateOnly> _validFrom;
    private readonly Func<T, DateOnly?> _validTo;

    private EffectiveDatedIndex(
        Dictionary<(string Code, string Key), T[]> entries,
        Func<T, DateOnly> validFrom,
        Func<T, DateOnly?> validTo)
    {
        _entries = entries;
        _validFrom = validFrom;
        _validTo = validTo;
    }

    public static Result<EffectiveDatedIndex<T>> Build(
        string label,
        IEnumerable<T> items,
        Func<T, string> code,
        Func<T, string> key,
        Func<T, DateOnly> validFrom,
        Func<T, DateOnly?> validTo)
    {
        var errors = new List<CalculationError>();
        var groups = new Dictionary<(string, string), T[]>();

        foreach (var group in items.GroupBy(i => (code(i), key(i))))
        {
            var (groupCode, groupKey) = group.Key;
            if (string.IsNullOrWhiteSpace(groupCode) || string.IsNullOrWhiteSpace(groupKey))
            {
                errors.Add(CalculationError.Configuration(ErrorCode.InvalidReferenceData, $"{label} has an empty code or key."));
                continue;
            }

            var sorted = group.OrderBy(validFrom).ToArray();
            ValidateRanges(label, groupCode, groupKey, sorted, validFrom, validTo, errors);
            groups[group.Key] = sorted;
        }

        return errors.Count > 0
            ? Result<EffectiveDatedIndex<T>>.Failure(errors)
            : Result<EffectiveDatedIndex<T>>.Success(new EffectiveDatedIndex<T>(groups, validFrom, validTo));
    }

    public T? Find(string code, string key, DateOnly date)
    {
        if (!_entries.TryGetValue((code, key), out var entries))
        {
            return default;
        }

        return entries.FirstOrDefault(e => _validFrom(e) <= date && (_validTo(e) is not { } to || date <= to));
    }

    /// <summary>Contiguous entries covering [from, to], or null when any day is uncovered.</summary>
    public IReadOnlyList<T>? FindCovering(string code, string key, DateOnly from, DateOnly to)
    {
        if (!_entries.TryGetValue((code, key), out var entries))
        {
            return null;
        }

        var overlapping = entries
            .Where(e => _validFrom(e) <= to && (_validTo(e) is not { } end || end >= from))
            .ToList();

        return IsContiguousCover(overlapping, from, to) ? overlapping : null;
    }

    private bool IsContiguousCover(List<T> overlapping, DateOnly from, DateOnly to)
    {
        if (overlapping.Count == 0 || _validFrom(overlapping[0]) > from)
        {
            return false;
        }

        for (var i = 0; i < overlapping.Count - 1; i++)
        {
            if (_validTo(overlapping[i]) is not { } end || end.AddDays(1) != _validFrom(overlapping[i + 1]))
            {
                return false;
            }
        }

        return _validTo(overlapping[^1]) is not { } last || last >= to;
    }

    private static void ValidateRanges(
        string label,
        string code,
        string key,
        T[] sorted,
        Func<T, DateOnly> validFrom,
        Func<T, DateOnly?> validTo,
        List<CalculationError> errors)
    {
        foreach (var entry in sorted.Where(e => validTo(e) is { } to && to < validFrom(e)))
        {
            errors.Add(CalculationError.Configuration(
                ErrorCode.InvalidReferenceData, $"{label} '{code}'/'{key}' has ValidTo before ValidFrom ({validFrom(entry):yyyy-MM-dd})."));
        }

        for (var i = 0; i < sorted.Length - 1; i++)
        {
            if (validTo(sorted[i]) is not { } end || end >= validFrom(sorted[i + 1]))
            {
                errors.Add(CalculationError.Configuration(
                    ErrorCode.OverlappingValidity,
                    $"{label} '{code}'/'{key}' has overlapping validity ranges starting {validFrom(sorted[i]):yyyy-MM-dd} and {validFrom(sorted[i + 1]):yyyy-MM-dd}."));
            }
        }
    }
}
