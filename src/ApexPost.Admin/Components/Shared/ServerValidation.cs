using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace ApexPost.Admin.Components.Shared;

/// <summary>
/// Puts the API's ValidationProblemDetails errors next to the matching form fields (same red text as client-side
/// validation). An error is cleared as soon as the user edits that field.
/// </summary>
public sealed class ServerValidation : ComponentBase, IDisposable
{
    private EditContext? _editContext;
    private ValidationMessageStore? _messages;

    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    protected override void OnParametersSet()
    {
        if (CurrentEditContext is null)
            throw new InvalidOperationException($"{nameof(ServerValidation)} must be placed inside an EditForm.");
        if (ReferenceEquals(_editContext, CurrentEditContext))
            return;

        Detach();
        _editContext = CurrentEditContext;
        _messages = new ValidationMessageStore(_editContext);
        _editContext.OnFieldChanged += OnFieldChanged;
        _editContext.OnValidationRequested += OnValidationRequested;
    }

    /// <summary>Shows the errors; returns the messages that match no field on the model.</summary>
    public IReadOnlyList<string> Display(IReadOnlyDictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (_editContext is null || _messages is null)
            return errors.SelectMany(error => error.Value).ToList();

        _messages.Clear();
        var unmatched = new List<string>();
        var modelType = _editContext.Model.GetType();
        foreach (var (key, messages) in errors)
        {
            var property = modelType.GetProperty(key, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property is null)
                unmatched.AddRange(messages);
            else
                _messages.Add(new FieldIdentifier(_editContext.Model, property.Name), messages);
        }

        _editContext.NotifyValidationStateChanged();
        return unmatched;
    }

    public void Dispose() => Detach();

    private void OnFieldChanged(object? sender, FieldChangedEventArgs e) => _messages?.Clear(e.FieldIdentifier);

    private void OnValidationRequested(object? sender, ValidationRequestedEventArgs e) => _messages?.Clear();

    private void Detach()
    {
        if (_editContext is null)
            return;
        _editContext.OnFieldChanged -= OnFieldChanged;
        _editContext.OnValidationRequested -= OnValidationRequested;
        _editContext = null;
        _messages = null;
    }
}
