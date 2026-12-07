using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> b)
    {
        b.HasKey(m => m.MessageId);
        b.Property(m => m.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId);
        b.HasOne(m => m.Notification).WithMany().HasForeignKey(m => m.NotificationId);
        b.HasIndex(m => new { m.UserId, m.CreatedAt }).IsDescending(false, true);

        b.ToTable(t => t.HasCheckConstraint("ck_messages_channel", Sql.In("channel", MessageChannel.All)));
    }
}