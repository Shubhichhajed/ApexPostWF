using ApexPost.Application;
using ApexPost.Domain;
using Moq;
using Xunit;

namespace ApexPost.UnitTests.Application;

/// <summary>
/// Pins the behaviour of CounterService.VoidAsync/RefundAsync around the Week 6 cognitive-complexity refactoring
/// (QUALITY-REPORT.md): staff rules, stock returned once per SKU, money orders cancelled, one SaveChanges, events.
/// </summary>
public sealed class CounterServiceVoidRefundTests
{
    private const string Branch = "IND01";
    private readonly Mock<ICounterTransactionRepository> _transactions = new();
    private readonly Mock<IStaffRepository> _staff = new();
    private readonly Mock<IStockRepository> _stock = new();
    private readonly Mock<IMoneyOrderRepository> _moneyOrders = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly DomainNotifications _notifications = new();

    [Fact]
    public async Task RefundAsync_ManagerOfSameBranch_ReturnsStockCancelsOrdersAndSavesOnce()
    {
        // Arrange
        var manager = NewStaff(StaffRole.BranchManager, Branch);
        var transaction = PaidTransaction();
        var tape = StockItem.Create(Branch, "APX-001", 5);
        var activeOrder = new MoneyOrder { CounterTransactionId = transaction.Id, Status = MoneyOrderStatus.Issued };
        var cancelledOrder = new MoneyOrder { CounterTransactionId = transaction.Id, Status = MoneyOrderStatus.Cancelled };
        Setup(manager, transaction, [tape], [activeOrder, cancelledOrder]);
        CounterTransaction? refunded = null;
        _notifications.TransactionRefunded += t => refunded = t;

        // Act
        var result = await CreateService().RefundAsync(transaction.Id, manager.Id, "Customer changed mind");

        // Assert
        Assert.Equal(TransactionStatus.Refunded, result.Status);
        Assert.Equal(8, tape.Quantity); // 5 + (1 + 2) returned for the two lines of the same SKU
        _stock.Verify(x => x.UpdateAsync(tape, It.IsAny<CancellationToken>()), Times.Once);
        _moneyOrders.Verify(x => x.UpdateAsync(activeOrder, It.IsAny<CancellationToken>()), Times.Once);
        _moneyOrders.Verify(x => x.UpdateAsync(cancelledOrder, It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(MoneyOrderStatus.Cancelled, activeOrder.Status);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Same(transaction, refunded);
    }

    [Fact]
    public async Task VoidAsync_AdministratorFromAnotherBranch_IsAllowed()
    {
        // Arrange
        var admin = NewStaff(StaffRole.Administrator, "DEL01");
        var transaction = PaidTransaction();
        Setup(admin, transaction, [StockItem.Create(Branch, "APX-001", 5)], []);

        // Act
        var result = await CreateService().VoidAsync(transaction.Id, admin.Id, "Duplicate sale");

        // Assert
        Assert.Equal(TransactionStatus.Voided, result.Status);
    }

    [Theory]
    [InlineData(StaffRole.CounterClerk, Branch, StaffStatus.Active, "Branch Manager authorization is required.")]
    [InlineData(StaffRole.BranchManager, "DEL01", StaffStatus.Active, "Staff can only process transactions for their assigned branch.")]
    [InlineData(StaffRole.BranchManager, Branch, StaffStatus.Inactive, "Inactive staff cannot process transactions.")]
    public async Task VoidAsync_RuleBroken_ThrowsAndSavesNothing(StaffRole role, string homeBranch, StaffStatus status, string message)
    {
        // Arrange
        var staff = NewStaff(role, homeBranch, status);
        var transaction = PaidTransaction();
        Setup(staff, transaction, [StockItem.Create(Branch, "APX-001", 5)], []);

        // Act
        var error = await Assert.ThrowsAsync<DomainException>(() => CreateService().VoidAsync(transaction.Id, staff.Id, "reason"));

        // Assert
        Assert.Equal(message, error.Message);
        Assert.Equal(TransactionStatus.Paid, transaction.Status);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private void Setup(Staff staff, CounterTransaction transaction, IReadOnlyList<StockItem> stock, IReadOnlyList<MoneyOrder> orders)
    {
        _staff.Setup(x => x.GetByIdAsync(staff.Id, It.IsAny<CancellationToken>())).ReturnsAsync(staff);
        _transactions.Setup(x => x.GetByIdAsync(transaction.Id, It.IsAny<CancellationToken>())).ReturnsAsync(transaction);
        _stock.Setup(x => x.GetByBranchAsync(Branch, It.IsAny<CancellationToken>())).ReturnsAsync(stock);
        _moneyOrders.Setup(x => x.GetByTransactionAsync(transaction.Id, It.IsAny<CancellationToken>())).ReturnsAsync(orders);
    }

    private CounterService CreateService() => new(
        _transactions.Object, _staff.Object, Mock.Of<IBranchRepository>(), Mock.Of<IProductRepository>(), _stock.Object,
        Mock.Of<ICourierService>(), Mock.Of<IShipmentRepository>(), Mock.Of<IIdentityVerificationRepository>(), _moneyOrders.Object,
        Mock.Of<IPaymentRepository>(), new MoneyOrderPolicy(1000m), _notifications, Mock.Of<IShippingPricingStrategy>(),
        new LowStockRule(2), _unitOfWork.Object);

    private static Staff NewStaff(StaffRole role, string homeBranch, StaffStatus status = StaffStatus.Active) => new()
    {
        Name = "Demo Staff", Email = "demo@apexpost.local", Role = role, HomeBranchCode = homeBranch, Status = status
    };

    private static CounterTransaction PaidTransaction()
    {
        var transaction = new CounterTransaction { BranchCode = Branch, CounterId = "IND01-C1", ClerkId = "clerk-1", Status = TransactionStatus.Paid };
        transaction.Lines.Add(new TransactionLine("l1", LineKind.RetailProduct, "Tape Roll", "APX-001", 1, 10m, 0m, 10m));
        transaction.Lines.Add(new TransactionLine("l2", LineKind.RetailProduct, "Tape Roll", "apx-001", 2, 10m, 0m, 20m));
        return transaction;
    }
}
