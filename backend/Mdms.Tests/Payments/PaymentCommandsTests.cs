using Mdms.Api.Common;
using Mdms.Api.Features.Notifications;
using Mdms.Contracts.Payments;
using Mdms.Data.Entities;

namespace Mdms.Tests.Payments;

public class PaymentCommandsTests
{
    private static PayBillRequest Request(string key = "key-1", string method = "UPI") =>
        new() { Method = method, IdempotencyKey = key };

    [Fact]
    public async Task Successful_payment_marks_the_bill_paid_and_charges_amount_plus_late_fee()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddBill(db, 10, customerId: 1, amount: 1000m, lateFee: 25m, status: BillStatus.Overdue);
        await db.SaveChangesAsync();
        var gateway = new FakeGateway(success: true);

        var result = await TestServices.Payments(db, 1, gateway).PayAsync(10, Request(), CancellationToken.None);

        Assert.Equal(Outcome.Ok, result.Outcome);
        Assert.Equal(PaymentStatus.Success, result.Value!.Status);
        Assert.Equal(1025m, result.Value.Amount);
        var bill = db.Bills.Single(b => b.BillId == 10);
        Assert.Equal(BillStatus.Paid, bill.Status);
        Assert.NotNull(bill.PaidOn);
        Assert.Equal(NotificationTypes.PaymentReceived, db.Notifications.Single().Type);
    }

    [Fact]
    public async Task Already_paid_bill_cannot_be_paid_again()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddBill(db, 10, customerId: 1, status: BillStatus.Paid);
        await db.SaveChangesAsync();
        var gateway = new FakeGateway(success: true);

        var result = await TestServices.Payments(db, 1, gateway).PayAsync(10, Request(), CancellationToken.None);

        Assert.Equal(Outcome.Conflict, result.Outcome);
        Assert.Equal(0, gateway.Calls);
        Assert.Empty(db.Payments);
    }

    [Fact]
    public async Task Second_payment_with_a_new_key_is_blocked_after_success()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddBill(db, 10, customerId: 1);
        await db.SaveChangesAsync();
        var gateway = new FakeGateway(success: true);
        var payments = TestServices.Payments(db, 1, gateway);

        await payments.PayAsync(10, Request("key-1"), CancellationToken.None);
        var second = await payments.PayAsync(10, Request("key-2"), CancellationToken.None);

        Assert.Equal(Outcome.Conflict, second.Outcome);
        Assert.Equal(1, gateway.Calls);
        Assert.Single(db.Payments);
    }

    [Fact]
    public async Task Same_idempotency_key_returns_the_first_result_without_paying_twice()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddBill(db, 10, customerId: 1);
        await db.SaveChangesAsync();
        var gateway = new FakeGateway(success: true);
        var payments = TestServices.Payments(db, 1, gateway);

        var first = await payments.PayAsync(10, Request("same-key"), CancellationToken.None);
        var again = await payments.PayAsync(10, Request("same-key"), CancellationToken.None);

        Assert.Equal(Outcome.Ok, again.Outcome);
        Assert.Equal(first.Value!.Id, again.Value!.Id);
        Assert.Equal(1, gateway.Calls);
        Assert.Single(db.Payments);
    }

    [Fact]
    public async Task Failed_payment_does_not_mark_the_bill_paid()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddBill(db, 10, customerId: 1);
        await db.SaveChangesAsync();

        var result = await TestServices.Payments(db, 1, new FakeGateway(success: false))
            .PayAsync(10, Request(), CancellationToken.None);

        Assert.Equal(Outcome.Ok, result.Outcome);
        Assert.Equal(PaymentStatus.Failed, result.Value!.Status);
        var bill = db.Bills.Single(b => b.BillId == 10);
        Assert.Equal(BillStatus.Pending, bill.Status);
        Assert.Null(bill.PaidOn);
        Assert.Equal(NotificationTypes.PaymentFailed, db.Notifications.Single().Type);
    }

    [Fact]
    public async Task Another_customers_bill_looks_like_not_found()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddCustomer(db, 2);
        TestDb.AddBill(db, 20, customerId: 2);
        await db.SaveChangesAsync();
        var gateway = new FakeGateway(success: true);

        var result = await TestServices.Payments(db, 1, gateway).PayAsync(20, Request(), CancellationToken.None);

        Assert.Equal(Outcome.NotFound, result.Outcome);
        Assert.Equal(0, gateway.Calls);
        Assert.Equal(BillStatus.Pending, db.Bills.Single(b => b.BillId == 20).Status);
    }

    [Fact]
    public async Task Unknown_payment_method_is_rejected()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        TestDb.AddBill(db, 10, customerId: 1);
        await db.SaveChangesAsync();
        var gateway = new FakeGateway(success: true);

        var result = await TestServices.Payments(db, 1, gateway)
            .PayAsync(10, Request(method: "Cash"), CancellationToken.None);

        Assert.Equal(Outcome.Invalid, result.Outcome);
        Assert.Equal(0, gateway.Calls);
    }
}