using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Motobuddy.Model;

namespace Motobuddy.Services.Database;

public sealed class MotobuddyDbContext(DbContextOptions<MotobuddyDbContext> options) : DbContext(options)
{
    public DbSet<Rider> Riders => Set<Rider>();
    public DbSet<RiderPhoto> RiderPhotos => Set<RiderPhoto>();
    public DbSet<AnnouncementImage> AnnouncementImages => Set<AnnouncementImage>();
    public DbSet<RevokedSession> RevokedSessions => Set<RevokedSession>();
    public DbSet<PasswordRecovery> PasswordRecoveries => Set<PasswordRecovery>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<MotorcycleRoute> Routes => Set<MotorcycleRoute>();
    public DbSet<RouteRating> Ratings => Set<RouteRating>();
    public DbSet<RouteFavorite> Favorites => Set<RouteFavorite>();
    public DbSet<GroupRide> Rides => Set<GroupRide>();
    public DbSet<Participation> Participations => Set<Participation>();
    public DbSet<ParticipationEvent> ParticipationEvents => Set<ParticipationEvent>();
    public DbSet<RiderNotification> Notifications => Set<RiderNotification>();

    public DbSet<RiderFollow> Follows => Set<RiderFollow>();
    public DbSet<RiderBlock> Blocks => Set<RiderBlock>();
    public DbSet<CommunityComment> Comments => Set<CommunityComment>();
    public DbSet<CommunityReaction> Reactions => Set<CommunityReaction>();
    public DbSet<RiderMessage> Messages => Set<RiderMessage>();
    public DbSet<MessageReport> MessageReports => Set<MessageReport>();

    public DbSet<AdminAudit> Audit => Set<AdminAudit>();
    public DbSet<ContentReport> ContentReports => Set<ContentReport>();
    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
    public DbSet<SupportReply> TicketReplies => Set<SupportReply>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AccountNotice> AccountNotices => Set<AccountNotice>();
    public DbSet<PlatformSetting> Settings => Set<PlatformSetting>();

    public DbSet<SavedSearch> SavedSearches => Set<SavedSearch>();
    public DbSet<RiderPreferences> Preferences => Set<RiderPreferences>();
    public DbSet<FeatureNotice> FeatureNotices => Set<FeatureNotice>();
    public DbSet<RoadAlert> RoadAlerts => Set<RoadAlert>();
    public DbSet<VerifiedReview> VerifiedReviews => Set<VerifiedReview>();

    public DbSet<RecommendationFeedback> RecommendationFeedback => Set<RecommendationFeedback>();
    public DbSet<RecommendationVersion> RecommendationVersions => Set<RecommendationVersion>();
    public DbSet<RecommendationDeployment> RecommendationDeployments => Set<RecommendationDeployment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        var rider = model.Entity<Rider>();
        rider.Property(x => x.Email).HasMaxLength(254);
        rider.Property(x => x.NormalizedEmail).HasMaxLength(254);
        rider.HasIndex(x => x.NormalizedEmail).IsUnique();
        rider.Property(x => x.DisplayName).HasMaxLength(80);
        rider.Property(x => x.MotorcycleType).HasMaxLength(80);
        rider.Property(x => x.Interests).HasMaxLength(500);
        rider.Property(x => x.CredentialStamp).IsConcurrencyToken();
        model.Entity<RiderPhoto>().HasKey(x => x.RiderId);
        model.Entity<RiderPhoto>().HasOne(x => x.Rider).WithOne().HasForeignKey<RiderPhoto>(x => x.RiderId);
        model.Entity<AnnouncementImage>().HasKey(x => x.AnnouncementId);
        model.Entity<AnnouncementImage>().HasOne(x => x.Announcement).WithOne()
            .HasForeignKey<AnnouncementImage>(x => x.AnnouncementId);
        model.Entity<RevokedSession>().HasIndex(x => x.ExpiresAt);
        model.Entity<PasswordRecovery>().Property(x => x.Id).HasMaxLength(64);
        model.Entity<PasswordRecovery>().HasIndex(x => x.ExpiresAt);

        var category = model.Entity<Category>();
        category.Property(x => x.Name).HasMaxLength(80);
        category.Property(x => x.NormalizedName).HasMaxLength(80);
        category.HasIndex(x => new { x.Kind, x.NormalizedName }).IsUnique().HasFilter("[IsActive] = 1");
        category.HasData(
            new { Id = 1, Kind = CategoryKind.RidingStyle, Name = "Touring", NormalizedName = "TOURING", IsActive = true },
            new { Id = 2, Kind = CategoryKind.RidingStyle, Name = "Adventure", NormalizedName = "ADVENTURE", IsActive = true },
            new { Id = 3, Kind = CategoryKind.Surface, Name = "Asfalt", NormalizedName = "ASFALT", IsActive = true },
            new { Id = 4, Kind = CategoryKind.Surface, Name = "Makadam", NormalizedName = "MAKADAM", IsActive = true },
            new { Id = 5, Kind = CategoryKind.Difficulty, Name = "Lagana", NormalizedName = "LAGANA", IsActive = true },
            new { Id = 6, Kind = CategoryKind.Difficulty, Name = "Srednja", NormalizedName = "SREDNJA", IsActive = true },
            new { Id = 7, Kind = CategoryKind.Difficulty, Name = "Zahtjevna", NormalizedName = "ZAHTJEVNA", IsActive = true });

        var route = model.Entity<MotorcycleRoute>();
        route.Property(x => x.Name).HasMaxLength(100);
        route.HasOne(x => x.RegionCategory).WithMany().HasForeignKey(x => x.RegionId);
        route.Property(x => x.Description).HasMaxLength(2000);
        route.Property(x => x.Version).IsConcurrencyToken();
        route.HasIndex(x => new { x.Visibility, x.IsHidden, x.CreatedAt });

        var rating = model.Entity<RouteRating>();
        rating.HasKey(x => new { x.RouteId, x.RiderId });
        rating.Property(x => x.Review).HasMaxLength(1000);
        model.Entity<RouteFavorite>().HasKey(x => new { x.RouteId, x.RiderId });

        var ride = model.Entity<GroupRide>();
        ride.Property(x => x.Title).HasMaxLength(100);
        ride.Property(x => x.MeetingPlace).HasMaxLength(200);
        ride.Property(x => x.Version).IsConcurrencyToken();
        ride.HasIndex(x => new { x.Status, x.StartsAt });

        var participation = model.Entity<Participation>();
        participation.HasKey(x => new { x.RideId, x.RiderId });
        participation.Property(x => x.DecisionReason).HasMaxLength(500);

        var participationEvent = model.Entity<ParticipationEvent>();
        participationEvent.HasOne(x => x.Registration).WithMany()
            .HasForeignKey(x => new { x.RideId, x.RiderId });
        participationEvent.Property(x => x.Reason).HasMaxLength(500);

        var notification = model.Entity<RiderNotification>();
        notification.Property(x => x.Type).HasMaxLength(40);
        notification.Property(x => x.Detail).HasMaxLength(500);
        notification.HasIndex(x => new { x.RiderId, x.CreatedAt });

        model.Entity<RiderFollow>().HasKey(x => new { x.FollowerId, x.FollowedId });
        model.Entity<RiderBlock>().HasKey(x => new { x.BlockerId, x.BlockedId });

        const string contentTarget = "([RouteId] IS NULL AND [RideId] IS NOT NULL) OR ([RouteId] IS NOT NULL AND [RideId] IS NULL)";
        var comment = model.Entity<CommunityComment>();
        comment.ToTable(table => table.HasCheckConstraint("CK_Comments_Target", contentTarget));
        comment.Property(x => x.Text).HasMaxLength(1000);
        comment.HasIndex(x => new { x.RouteId, x.Id });
        comment.HasIndex(x => new { x.RideId, x.Id });

        var reaction = model.Entity<CommunityReaction>();
        reaction.ToTable(table => table.HasCheckConstraint("CK_Reactions_Target", contentTarget));
        reaction.HasIndex(x => new { x.RouteId, x.RiderId }).IsUnique().HasFilter("[RouteId] IS NOT NULL");
        reaction.HasIndex(x => new { x.RideId, x.RiderId }).IsUnique().HasFilter("[RideId] IS NOT NULL");

        var message = model.Entity<RiderMessage>();
        message.ToTable(table => table.HasCheckConstraint("CK_Messages_Target",
            "([RecipientId] IS NULL AND [RideId] IS NOT NULL) OR ([RecipientId] IS NOT NULL AND [RideId] IS NULL)"));
        message.Property(x => x.Text).HasMaxLength(2000);
        message.HasIndex(x => new { x.SenderId, x.RecipientId, x.Id });
        message.HasIndex(x => new { x.RideId, x.Id });

        var report = model.Entity<MessageReport>();
        report.HasKey(x => new { x.MessageId, x.ReporterId });
        report.Property(x => x.Reason).HasMaxLength(500);

        var audit = model.Entity<AdminAudit>();
        audit.Property(x => x.Target).HasMaxLength(30);
        audit.HasIndex(x => new { x.Target, x.TargetId, x.Id });
        audit.HasOne<Rider>().WithMany().HasForeignKey(x => x.AdministratorId);

        var contentReport = model.Entity<ContentReport>();
        contentReport.Property(x => x.Target).HasMaxLength(30);
        contentReport.Property(x => x.Status).HasMaxLength(20);
        contentReport.HasIndex(x => new { x.ReporterId, x.Target, x.TargetId }).IsUnique().HasFilter("[Status] = 'Open'");
        contentReport.HasIndex(x => new { x.Target, x.TargetId });
        contentReport.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId);
        contentReport.HasOne<ContentReport>().WithMany().HasForeignKey(x => x.MergedIntoId);

        var ticket = model.Entity<SupportTicket>();
        ticket.HasIndex(x => new { x.RiderId, x.CreatedAt });
        ticket.HasOne(x => x.Rider).WithMany().HasForeignKey(x => x.RiderId);
        ticket.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId);
        ticket.HasOne<Rider>().WithMany().HasForeignKey(x => x.AdministratorId);
        model.Entity<SupportReply>().HasOne<SupportTicket>().WithMany().HasForeignKey(x => x.TicketId);
        model.Entity<SupportReply>().HasOne<Rider>().WithMany().HasForeignKey(x => x.AuthorId);
        var notice = model.Entity<AccountNotice>();
        notice.HasIndex(x => new { x.RiderId, x.CreatedAt });
        notice.HasOne<Rider>().WithMany().HasForeignKey(x => x.RiderId);
        notice.HasOne<SupportTicket>().WithMany().HasForeignKey(x => x.TicketId);
        model.Entity<PlatformSetting>().HasKey(x => x.Key);
        model.Entity<PlatformSetting>().Property(x => x.Key).HasMaxLength(80);

        var savedSearch = model.Entity<SavedSearch>();
        savedSearch.HasIndex(x => new { x.Kind, x.RiderId });
        savedSearch.HasOne<Category>().WithMany().HasForeignKey(x => x.StyleId);
        savedSearch.HasOne<Category>().WithMany().HasForeignKey(x => x.SurfaceId);
        savedSearch.HasOne<Category>().WithMany().HasForeignKey(x => x.DifficultyId);
        model.Entity<RiderPreferences>().HasKey(x => x.RiderId);
        model.Entity<RiderPreferences>().HasOne<Rider>().WithOne().HasForeignKey<RiderPreferences>(x => x.RiderId);
        model.Entity<FeatureNotice>().HasIndex(x => new { x.RiderId, x.Id });
        model.Entity<FeatureNotice>().HasOne<Rider>().WithMany().HasForeignKey(x => x.PeerId);
        model.Entity<RoadAlert>().HasIndex(x => new { x.RouteId, x.ExpiresAt });
        model.Entity<VerifiedReview>().HasKey(x => new { x.RideId, x.RiderId });
        model.Entity<VerifiedReview>().Property(x => x.Review).HasMaxLength(1000);

        var feedback = model.Entity<RecommendationFeedback>();
        feedback.HasKey(x => new { x.RiderId, x.Kind, x.ItemId });
        feedback.Property(x => x.Kind).HasMaxLength(10);
        feedback.HasOne<Rider>().WithMany().HasForeignKey(x => x.RiderId);
        feedback.HasOne<MotorcycleRoute>().WithMany().HasForeignKey(x => x.RouteId);

        var version = model.Entity<RecommendationVersion>();
        version.Property(x => x.Status).HasMaxLength(15);
        version.Property(x => x.Failure).HasMaxLength(500);
        version.HasIndex(x => new { x.Status, x.Id });
        version.HasOne<Rider>().WithMany().HasForeignKey(x => x.RequestedBy);

        var deployment = model.Entity<RecommendationDeployment>();
        deployment.Property(x => x.Id).ValueGeneratedNever();
        deployment.HasData(new { Id = 1 });

        foreach (var foreignKey in model.Model.GetEntityTypes().SelectMany(x => x.GetForeignKeys()))
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
