using System.ComponentModel.DataAnnotations;
using ApexPost.Admin.Services;
using ApexPost.Client.Generated;
using Xunit;

namespace ApexPost.Admin.Tests;

/// <summary>Client-side form rules mirror the API, and list queries are always within the API's limits (B2/B3).</summary>
public sealed class FormAndQueryTests
{
    [Fact]
    public void ShipmentForm_ValidModel_HasNoErrors()
    {
        Assert.Empty(Validate(ValidModel()));
    }

    [Theory]
    [InlineData(nameof(ShipmentFormModel.TrackingNumber), "APX-123")]
    [InlineData(nameof(ShipmentFormModel.RecipientPhone), "call me")]
    [InlineData(nameof(ShipmentFormModel.RecipientAddress), "1 St")]
    [InlineData(nameof(ShipmentFormModel.RecipientName), "")]
    public void ShipmentForm_InvalidField_IsReportedAgainstThatField(string field, string value)
    {
        var model = ValidModel();
        typeof(ShipmentFormModel).GetProperty(field)!.SetValue(model, value);

        var results = Validate(model);

        Assert.Contains(results, result => result.MemberNames.Contains(field));
    }

    [Theory]
    [InlineData(0.05)]
    [InlineData(70.5)]
    public void ShipmentForm_WeightOutsideApiLimits_IsInvalid(double weight)
    {
        var model = ValidModel();
        model.Weight = (decimal)weight;

        Assert.Contains(Validate(model), result => result.MemberNames.Contains(nameof(ShipmentFormModel.Weight)));
    }

    [Fact]
    public void FromShipment_CopiesTheV2Representation()
    {
        var shipment = new ShipmentResponseV2
        {
            TrackingNumber = "APX-10000001",
            Weight = 2.5,
            Status = ShipmentStatus.Created,
            Recipient = new RecipientInfo { Name = "Alex Morgan", Phone = "+44 20 7946 0958", Address = "100 Example Avenue", City = "Springfield" },
            Notes = "Leave at reception"
        };

        var model = ShipmentFormModel.FromShipment(shipment);

        Assert.Equal("APX-10000001", model.TrackingNumber);
        Assert.Equal(2.5m, model.Weight);
        Assert.Equal("Springfield", model.RecipientCity);
        Assert.Equal("Leave at reception", model.Notes);
    }

    [Theory]
    [InlineData(ShipmentStatus.Created, new[] { ShipmentStatus.PickedUp })]
    [InlineData(ShipmentStatus.OutForDelivery, new[] { ShipmentStatus.Delivered, ShipmentStatus.Failed })]
    [InlineData(ShipmentStatus.Delivered, new ShipmentStatus[0])]
    public void NextStatuses_MatchTheApiTransitions(ShipmentStatus current, ShipmentStatus[] expected) =>
        Assert.Equal(expected, ShipmentStatusFlow.NextStatuses(current));

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-3, 500, 1, 50)]
    [InlineData(4, 20, 4, 20)]
    public void ShipmentQuery_Normalize_KeepsPagingWithinApiLimits(int page, int pageSize, int expectedPage, int expectedSize)
    {
        var normalized = new ShipmentQuery(page, pageSize, "  ", " Springfield ").Normalize();

        Assert.Equal(expectedPage, normalized.Page);
        Assert.Equal(expectedSize, normalized.PageSize);
        Assert.Null(normalized.Status);
        Assert.Equal("Springfield", normalized.City);
    }

    private static ShipmentFormModel ValidModel() => new()
    {
        TrackingNumber = "APX-12345678",
        Weight = 2.5m,
        RecipientName = "Alex Morgan",
        RecipientPhone = "+44 20 7946 0958",
        RecipientAddress = "100 Example Avenue",
        RecipientCity = "Springfield"
    };

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }
}
