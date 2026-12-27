using System.Globalization;
using System.Text.RegularExpressions;

namespace ApexPost.Branch.Behaviors;

public sealed class NumericRangeBehavior : Behavior<Entry>
{
    private static readonly Regex NumericInput = new("^[0-9]*(?:\\.[0-9]{0,2})?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    public static readonly BindableProperty MinimumProperty = BindableProperty.Create(nameof(Minimum), typeof(double), typeof(NumericRangeBehavior), 0.01d);
    public static readonly BindableProperty MaximumProperty = BindableProperty.Create(nameof(Maximum), typeof(double), typeof(NumericRangeBehavior), 1000d);
    public static readonly BindableProperty IsValidProperty = BindableProperty.Create(nameof(IsValid), typeof(bool), typeof(NumericRangeBehavior), false, BindingMode.OneWayToSource);

    private Entry? _entry;
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public bool IsValid { get => (bool)GetValue(IsValidProperty); private set => SetValue(IsValidProperty, value); }

    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        _entry = bindable;
        bindable.TextChanged += OnTextChanged;
        Validate(bindable.Text);
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= OnTextChanged;
        _entry = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs args)
    {
        if (sender is not Entry entry) { return; }
        if (!string.IsNullOrEmpty(args.NewTextValue) && !NumericInput.IsMatch(args.NewTextValue))
        {
            entry.Text = args.OldTextValue;
            return;
        }
        Validate(args.NewTextValue);
    }

    private void Validate(string? value)
    {
        IsValid = double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            && amount >= Minimum && amount <= Maximum;
        if (_entry is not null) { SemanticProperties.SetDescription(_entry, IsValid ? "Weight is within range" : $"Weight must be between {Minimum} and {Maximum} kilograms"); }
    }
}
