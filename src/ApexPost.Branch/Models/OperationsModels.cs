using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.Models;

public sealed class IntakeRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string TrackingNumber { get; set; } = string.Empty;
    public string Condition { get; set; } = "Good";
    public string? Notes { get; set; }
    public string? PhotoPath { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public string? LocationName { get; set; }
    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoPath) && File.Exists(PhotoPath);
}

public sealed class DispatchBag
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset? EndedAt { get; set; }
    public List<ShipmentModel> Items { get; set; } = [];
    public int Limit { get; set; } = 20;
}

public sealed class DispatchBagGroup : List<ShipmentModel>
{
    public DispatchBagGroup(string name, IEnumerable<ShipmentModel> items) : base(items) => Name = name;
    public string Name { get; }
}

public sealed class BranchLocation
{
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? DistanceMeters { get; set; }
    public string Address { get; set; } = string.Empty;
}

public partial class CsvImportRow : ObservableObject
{
    public int RowNumber { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public double Weight { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public string RecipientAddress { get; set; } = string.Empty;
    public string RecipientCity { get; set; } = string.Empty;
    public string? Notes { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValid))]
    public partial string State { get; set; } = "Pending";
    [ObservableProperty] public partial string? Reason { get; set; }
    public bool IsValid => State is "Valid" or "Imported";
}

public sealed class CsvImportGroup : List<CsvImportRow>
{
    public CsvImportGroup(string name, IEnumerable<CsvImportRow> rows) : base(rows) => Name = name;
    public string Name { get; }
}

public sealed class DailyReport
{
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public List<IntakeRecord> Records { get; set; } = [];
    public int Total => Records.Count;
    public int GoodCount => Records.Count(r => r.Condition == "Good");
    public int DamagedCount => Records.Count(r => r.Condition == "Damaged");
    public int WetCount => Records.Count(r => r.Condition == "Wet");
    public int OpenedCount => Records.Count(r => r.Condition == "Opened");
}
