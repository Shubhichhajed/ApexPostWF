using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability.Logging;

/// <summary>
/// Last enricher in the pipeline. Every property of every event is checked before any sink sees it:
/// <list type="bullet">
/// <item>a property whose name looks sensitive (Password, Token, RecipientPhone, Email ...) is replaced by "***";</item>
/// <item>destructured objects ({@Request}) are walked recursively, so nested sensitive members are masked too;</item>
/// <item>any string value that contains a JWT, a Bearer header or a password=/key= pair is redacted.</item>
/// </list>
/// This is a safety net. The first rule is still "do not pass sensitive values to a logger at all".
/// </summary>
public sealed class SensitiveDataMaskingEnricher : ILogEventEnricher
{
    private const int MaxDepth = 8;

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);

        foreach (var property in logEvent.Properties.ToArray())
        {
            var sanitized = Sanitize(property.Key, property.Value, depth: 0);
            if (!ReferenceEquals(sanitized, property.Value))
                logEvent.AddOrUpdateProperty(new LogEventProperty(property.Key, sanitized));
        }
    }

    /// <summary>Returns the same instance when nothing had to change, so clean events are not copied.</summary>
    internal static LogEventPropertyValue Sanitize(string? name, LogEventPropertyValue value, int depth)
    {
        if (SensitiveData.IsSensitiveName(name))
            return new ScalarValue(SensitiveData.Mask);

        if (depth >= MaxDepth)
            return value;

        return value switch
        {
            ScalarValue { Value: string text } when SensitiveData.ContainsSecret(text) => new ScalarValue(SensitiveData.RedactSecrets(text)),
            StructureValue structure => SanitizeStructure(structure, depth),
            SequenceValue sequence => SanitizeSequence(sequence, depth),
            DictionaryValue dictionary => SanitizeDictionary(dictionary, depth),
            _ => value
        };
    }

    private static LogEventPropertyValue SanitizeStructure(StructureValue structure, int depth)
    {
        var changed = false;
        var properties = new List<LogEventProperty>(structure.Properties.Count);
        foreach (var property in structure.Properties)
        {
            var sanitized = Sanitize(property.Name, property.Value, depth + 1);
            changed |= !ReferenceEquals(sanitized, property.Value);
            properties.Add(new LogEventProperty(property.Name, sanitized));
        }

        return changed ? new StructureValue(properties, structure.TypeTag) : structure;
    }

    private static LogEventPropertyValue SanitizeSequence(SequenceValue sequence, int depth)
    {
        var changed = false;
        var elements = new List<LogEventPropertyValue>(sequence.Elements.Count);
        foreach (var element in sequence.Elements)
        {
            var sanitized = Sanitize(name: null, element, depth + 1);
            changed |= !ReferenceEquals(sanitized, element);
            elements.Add(sanitized);
        }

        return changed ? new SequenceValue(elements) : sequence;
    }

    private static LogEventPropertyValue SanitizeDictionary(DictionaryValue dictionary, int depth)
    {
        var changed = false;
        var elements = new List<KeyValuePair<ScalarValue, LogEventPropertyValue>>(dictionary.Elements.Count);
        foreach (var (key, element) in dictionary.Elements)
        {
            var sanitized = Sanitize(key.Value?.ToString(), element, depth + 1);
            changed |= !ReferenceEquals(sanitized, element);
            elements.Add(new KeyValuePair<ScalarValue, LogEventPropertyValue>(key, sanitized));
        }

        return changed ? new DictionaryValue(elements) : dictionary;
    }
}
