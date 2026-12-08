using Mdms.Api.Features.Notifications;
using Mdms.Data.Entities;

namespace Mdms.Tests.Payments;

public class NotificationServiceTests
{
    private const string EmailOffSmsOn = """{"notificationPreferences":{"email":false,"sms":true}}""";

    [Fact]
    public async Task Default_preferences_send_email_and_no_sms()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        await db.SaveChangesAsync();
        var email = new FakeEmailSender();

        await TestServices.Notifications(db, email)
            .NotifyAsync(1, NotificationTypes.PaymentReceived, "Title", "Message", CancellationToken.None);

        Assert.Single(db.Notifications);
        Assert.Equal(["customer1@example.com"], email.SentTo);
        var message = Assert.Single(db.Messages);
        Assert.Equal(MessageChannel.Email, message.Channel);
        Assert.True(message.Sent);
    }

    [Fact]
    public async Task Email_turned_off_is_skipped_and_sms_turned_on_is_saved()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1, settings: EmailOffSmsOn);
        await db.SaveChangesAsync();
        var email = new FakeEmailSender();

        await TestServices.Notifications(db, email)
            .NotifyAsync(1, NotificationTypes.PaymentReceived, "Title", "Message", CancellationToken.None);

        Assert.Empty(email.SentTo);
        var message = Assert.Single(db.Messages);
        Assert.Equal(MessageChannel.Sms, message.Channel);
        Assert.Equal("9876543210", message.Recipient);
    }

    [Fact]
    public async Task Email_is_marked_not_sent_when_smtp_is_not_configured()
    {
        using var db = TestDb.Create();
        TestDb.AddCustomer(db, 1);
        await db.SaveChangesAsync();

        await TestServices.Notifications(db, email: null)
            .NotifyAsync(1, NotificationTypes.BillGenerated, "Title", "Message", CancellationToken.None);

        Assert.Single(db.Notifications);
        Assert.False(Assert.Single(db.Messages).Sent);
    }

    [Fact]
    public async Task Missing_user_gets_nothing()
    {
        using var db = TestDb.Create();

        await TestServices.Notifications(db, new FakeEmailSender())
            .NotifyAsync(99, NotificationTypes.Alert, "Title", "Message", CancellationToken.None);

        Assert.Empty(db.Notifications);
        Assert.Empty(db.Messages);
    }
}