namespace ApexPost.Branch.Controls;

public partial class StatusBadge : ContentView
{
    public static readonly BindableProperty StatusProperty = BindableProperty.Create(nameof(Status), typeof(string), typeof(StatusBadge), "Created");
    public StatusBadge() => InitializeComponent();
    public string Status { get => (string)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
}
