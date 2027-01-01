using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace DafPms.Modules.Platform.Features;

internal sealed record FieldLabel(string En, string Am)
{
    public bool Valid() => ValidText(En) && ValidText(Am);
    private static bool ValidText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= 100 && !text.Any(char.IsControl);
}

// Snapshot the labels and selected value so old applications survive edits to the live form.
internal sealed record RegistrationAnswer(Guid Id, FieldLabel Label, string Kind, string Value, FieldLabel? Choice);

internal sealed record RegistrationField(Guid Id, FieldLabel Label, string Kind, bool Required, FieldLabel[]? Options)
{
    public static bool ValidSet(RegistrationField[] fields) =>
        fields.Length <= 30 && fields.All(f => f is not null && f.Id != Guid.Empty && f.Label?.Valid() == true &&
            (f.Kind == "select" ? f.Options is { Length: >= 2 and <= 30 } && f.Options.All(o => o?.Valid() == true)
                && Unique(f.Options) : f.Kind is "text" or "multiline" or "email" or "number" or "date" &&
                f.Options is null or { Length: 0 })) &&
        fields.Select(f => f.Id).Distinct().Count() == fields.Length && Unique(fields.Select(f => f.Label).ToArray());

    private static bool Unique(FieldLabel[] labels) =>
        labels.Select(l => l.En.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == labels.Length &&
        labels.Select(l => l.Am.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == labels.Length;

    public static bool TryCapture(RegistrationField[] fields, Dictionary<Guid, string?> values,
        out List<RegistrationAnswer> answers)
    {
        answers = [];
        if (values.Count > fields.Length || values.Keys.Except(fields.Select(f => f.Id)).Any()) return false;
        foreach (var field in fields)
        {
            var value = values.GetValueOrDefault(field.Id)?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                if (field.Required) return false;
                continue;
            }
            if (!field.Accepts(value)) return false;
            var choice = field.Kind == "select" ? field.Options![int.Parse(value, CultureInfo.InvariantCulture)] : null;
            answers.Add(new(field.Id, field.Label, field.Kind, value, choice));
        }
        return true;
    }

    private bool Accepts(string value)
    {
        if (Kind == "multiline") return value.Length <= 2000 &&
            value.All(c => !char.IsControl(c) || c is '\n' or '\r');
        if (value.Length > 250 || value.Any(char.IsControl)) return false;
        return Kind switch
        {
            "text" => true,
            "email" => new EmailAddressAttribute().IsValid(value),
            "date" => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "number" => decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out _),
            "select" => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                && index >= 0 && index < Options!.Length,
            _ => false
        };
    }
}
