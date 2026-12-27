using System.Text.RegularExpressions;

namespace ApexPost.Branch.Behaviors;

public sealed class TrackingNumberBehavior : Behavior<Entry>
{
    private static readonly Regex ValidValue = new("^APX-[0-9]{8}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PartialValue = new("^A(?:P(?:X-(?:[0-9]{0,8})?)?)?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private Color? _originalBackground;
    private Entry? _entry;

    public static readonly BindableProperty IsValidProperty = BindableProperty.Create(nameof(IsValid), typeof(bool), typeof(TrackingNumberBehavior), false, BindingMode.OneWayToSource);
    public bool IsValid { get => (bool)GetValue(IsValidProperty); private set => SetValue(IsValidProperty, value); }

    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        _entry = bindable;
        _originalBackground = bindable.BackgroundColor;
        bindable.TextChanged += OnTextChanged;
        Validate(bindable.Text);
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= OnTextChanged;
        if (_originalBackground is not null) { bindable.BackgroundColor = _originalBackground; }
        _entry = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs args)
    {
        if (sender is not Entry entry) { return; }
        var upper = args.NewTextValue?.ToUpperInvariant() ?? string.Empty;
        var filtered = new string(upper.Where(character => char.IsAsciiLetterOrDigit(character) || character == '-').Take(12).ToArray());
        if (!string.Equals(filtered, args.NewTextValue, StringComparison.Ordinal))
        {
            var cursor = Math.Min(filtered.Length, entry.CursorPosition);
            entry.Text = filtered;
            entry.CursorPosition = cursor;
            return;
        }
        Validate(filtered);
    }

    private void Validate(string? value)
    {
        IsValid = !string.IsNullOrWhiteSpace(value) && ValidValue.IsMatch(value);
        if (_entry is null) { return; }
        var incomplete = string.IsNullOrEmpty(value) || PartialValue.IsMatch(value);
        _entry.BackgroundColor = incomplete || IsValid ? _originalBackground : Color.FromArgb("#FFF0EE");
        SemanticProperties.SetDescription(_entry, IsValid ? "Valid tracking number" : "Enter APX followed by eight digits");
    }
}
