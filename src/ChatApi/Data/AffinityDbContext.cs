using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace ChatApi.Data;

public class AffinityDbContext : DbContext
{
    public AffinityDbContext(DbContextOptions<AffinityDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();

    public DbSet<Interest> Interests => Set<Interest>();

    public DbSet<AnonymousSession> AnonymousSessions
        => Set<AnonymousSession>();

    public DbSet<UserInterest> UserInterests => Set<UserInterest>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<SaveRequest> SaveRequests => Set<SaveRequest>();

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<ReportEvidence> ReportEvidence => Set<ReportEvidence>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");

            entity.HasKey(u => u.Id);

            entity.Property(u => u.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(u => u.Nickname)
                .HasColumnName("nickname")
                .HasMaxLength(24)
                .IsRequired();

            entity.Property(u => u.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()");
        });
        modelBuilder.Entity<Interest>(entity =>
        {
            entity.ToTable("interests");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(i => i.Name).HasColumnName("name").HasMaxLength(60).IsRequired();
        });

        modelBuilder.Entity<AnonymousSession>(entity =>
        {
            entity.ToTable("anonymous_sessions");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(s => s.UserId)
                .HasColumnName("user_id")
                .IsRequired();

            entity.Property(s => s.TokenHash)
                .HasColumnName("token_hash")
                .IsRequired();

            entity.HasIndex(s => s.TokenHash)
                .IsUnique();

            entity.Property(s => s.ExpiresAt)
                .HasColumnName("expires_at")
                .IsRequired();

            entity.Property(s => s.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()");

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(s => s.UserId);
        });

        modelBuilder.Entity<ChatSession>(entity =>
        {
            entity.ToTable("chat_sessions");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(c => c.UserOneId).HasColumnName("user_one_id").IsRequired();
            entity.Property(c => c.UserTwoId).HasColumnName("user_two_id").IsRequired();
            entity.Property(c => c.Status).HasColumnName("status").HasMaxLength(10).IsRequired();
            entity.Property(c => c.StartedAt).HasColumnName("started_at").HasDefaultValueSql("now()");
            entity.Property(c => c.EndedAt).HasColumnName("ended_at");
            entity.HasOne<User>().WithMany().HasForeignKey(c => c.UserOneId);
            entity.HasOne<User>().WithMany().HasForeignKey(c => c.UserTwoId);
        });
        modelBuilder.Entity<UserInterest>(entity =>
        {
            entity.ToTable("user_interests");

            entity.HasKey(x => new { x.UserId, x.InterestId });

            entity.Property(x => x.UserId)
                .HasColumnName("user_id");

            entity.Property(x => x.InterestId)
                .HasColumnName("interest_id");

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<Interest>()
                .WithMany()
                .HasForeignKey(x => x.InterestId)
                .OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<Message>(entity =>
        {
            entity.ToTable("messages");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(x => x.ChatId)
                .HasColumnName("chat_id");

            entity.Property(x => x.SenderId)
                .HasColumnName("sender_id");

            entity.Property(x => x.Body)
                .HasColumnName("body")
                .IsRequired();

            entity.Property(x => x.SentAt)
                .HasColumnName("sent_at")
                .HasDefaultValueSql("now()");

            entity.HasOne<ChatSession>()
                .WithMany()
                .HasForeignKey(x => x.ChatId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.SenderId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(x => new { x.ChatId, x.SentAt, x.Id })
                .HasDatabaseName("idx_messages_chat_time");
        });
        modelBuilder.Entity<SaveRequest>(entity =>
        {
            entity.ToTable("save_requests");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(x => x.ChatId)
                .HasColumnName("chat_id");

            entity.Property(x => x.InitiatedById)
                .HasColumnName("initiated_by_id");

            entity.Property(x => x.Status)
                .HasColumnName("status")
                .HasMaxLength(10)
                .HasDefaultValue("pending")
                .IsRequired();

            entity.Property(x => x.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()");

            entity.HasIndex(x => x.ChatId)
                .IsUnique();

            entity.HasOne<ChatSession>()
                .WithMany()
                .HasForeignKey(x => x.ChatId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.InitiatedById)
                .OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<Report>(entity =>
        {
            entity.ToTable("reports");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(x => x.ChatId)
                .HasColumnName("chat_id");

            entity.Property(x => x.ReporterId)
                .HasColumnName("reporter_id");

            entity.Property(x => x.MessageId)
                .HasColumnName("message_id");

            entity.Property(x => x.Reason)
                .HasColumnName("reason")
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasColumnName("status")
                .HasMaxLength(10)
                .HasDefaultValue("pending")
                .IsRequired();

            entity.Property(x => x.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()");

            entity.Property(x => x.ReviewedAt)
                .HasColumnName("reviewed_at");

            entity.HasOne<ChatSession>()
                .WithMany()
                .HasForeignKey(x => x.ChatId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.ReporterId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<Message>()
                .WithMany()
                .HasForeignKey(x => x.MessageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(x => x.ChatId)
                .HasDatabaseName("idx_reports_chat");

            entity.HasIndex(x => new { x.Status, x.CreatedAt })
                .HasDatabaseName("idx_reports_status");
        });
        modelBuilder.Entity<ReportEvidence>(entity =>
        {
            entity.ToTable("report_evidence");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(x => x.ReportId)
                .HasColumnName("report_id");

            entity.Property(x => x.OriginalMessageId)
                .HasColumnName("original_message_id");

            entity.Property(x => x.SenderId)
                .HasColumnName("sender_id");

            entity.Property(x => x.Body)
                .HasColumnName("body")
                .IsRequired();

            entity.Property(x => x.SentAt)
                .HasColumnName("sent_at");

            entity.HasOne<Report>()
                .WithMany()
                .HasForeignKey(x => x.ReportId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.SenderId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(x => x.ReportId)
                .HasDatabaseName("idx_evidence_report");

            entity.HasIndex(x => new
            {
                x.ReportId,
                x.OriginalMessageId,
            }).IsUnique();
        });
    }
}