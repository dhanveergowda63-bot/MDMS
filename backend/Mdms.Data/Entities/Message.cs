namespace Mdms.Data.Entities;


/// One email or SMS that MDMS tried to send for a notification.
/// SMS is simulated: the row is the "sent" SMS. Sent = false means the channel
/// was on but nothing went out (no SMTP configured, no phone number, or an error).

public class Message
{
    public int MessageId { get; set; }
    public int UserId { get; set; }
    public int? NotificationId { get; set; }
    public string Channel { get; set; } = null!;
    public string? Recipient { get; set; }

    public string Content { get; set; } = null!;
    public bool Sent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
    public Notification? Notification { get; set; }
}