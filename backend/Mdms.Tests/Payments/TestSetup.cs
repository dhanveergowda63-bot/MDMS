using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Notifications;
using Mdms.Api.Features.Payments;
using Mdms.Api.Features.Settings;
using Mdms.Api.Features.Users;
using Mdms.Api.Features.Zones;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.Email;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Mdms.Tests.Payments;

// A fresh in-memory database per test, so tests never touch the real one.
internal static class TestDb
{
    public static MdmsDbContext Create() =>
        new(new DbContextOptionsBuilder<MdmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    public static User AddCustomer(MdmsDbContext db, int id, string settings = "{}", string? phone = "9876543210")
    {
        var user = new User
        {
            UserId = id,
            Name = $"Customer {id}",
            Email = $"customer{id}@example.com",
            Phone = phone,
            Role = Roles.Customer,
            ZoneId = 1,
            PasswordHash = [],
            Salt = [],
            Settings = settings,
        };
        db.Users.Add(user);
        return user;
    }

    public static Bill AddBill(MdmsDbContext db, int id, int customerId, decimal amount = 1000m,
        decimal lateFee = 0m, string status = BillStatus.Pending)
    {
        var bill = new Bill
        {
            BillId = id,
            CustomerId = customerId,
            BillingMonth = new DateOnly(2026, 11, 1),
            UnitsKwh = 200m,
            Amount = amount,
            LateFee = lateFee,
            GeneratedOn = new DateOnly(2026, 12, 1),
            DueDate = new DateOnly(2026, 12, 12),
            Status = status,
        };
        db.Bills.Add(bill);
        return bill;
    }
}

// The logged-in customer (normally read from the token).
internal sealed class FakeCurrentUser(int userId) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => userId;
    public string Role => Roles.Customer;
    public int? ZoneId => 1;
    public bool IsInRole(string role) => role == Role;
    public int RequireZoneId() => 1;
}

// A payment gateway whose answer the test decides; counts how often it was charged.
internal sealed class FakeGateway(bool success) : IPaymentGateway
{
    public int Calls { get; private set; }

        public Task<GatewayResult> ChargeAsync(decimal amount, string method, string? testOutcome, CancellationToken ct)
    {
        Calls++;
        return Task.FromResult(success
            ? new GatewayResult(true, $"TXN{Calls}", null)
            : new GatewayResult(false, $"TXN{Calls}", "Declined by the bank"));
    }
}

// Remembers who got a notification email instead of sending it.
internal sealed class FakeEmailSender : IEmailSender
{
    public List<string> SentTo { get; } = [];

    public Task SendCredentialsAsync(string toEmail, string toName, string password, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task SendPasswordResetAsync(string toEmail, string toName, string rawToken, TimeSpan validFor,
        string? app = null, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task SendNotificationAsync(string toEmail, string toName, string title, string message,
        CancellationToken cancellationToken = default)
    {
        SentTo.Add(toEmail);
        return Task.CompletedTask;
    }
}

// Builds the real services with the fakes above.
internal static class TestServices
{
    public static NotificationService Notifications(MdmsDbContext db, IEmailSender? email = null)
    {
        var user = new FakeCurrentUser(0);
        var settings = new SettingsQueries(db, new ZoneQueries(db, user));
        var preferences = new UserCommands(db, settings, TimeProvider.System);
        return new NotificationService(db, preferences, TimeProvider.System,
            NullLogger<NotificationService>.Instance, email);
    }

    public static PaymentCommands Payments(MdmsDbContext db, int customerId, IPaymentGateway gateway)
    {
        var user = new FakeCurrentUser(customerId);
        var audit = new AuditWriter(db, user, new HttpContextAccessor(), TimeProvider.System);
        return new PaymentCommands(db, user, gateway, audit, Notifications(db), TimeProvider.System,
            NullLogger<PaymentCommands>.Instance);
    }
}