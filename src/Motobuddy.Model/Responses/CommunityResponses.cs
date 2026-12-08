namespace Motobuddy.Model.Responses;

public record CommunityRider(int Id, string DisplayName, string? MotorcycleType, string? Interests, bool IsFollowing, bool HasPhoto);
public record BlockedRider(int Id, string DisplayName);
public record FeedEntry(string Kind, int Id, string Title, int RiderId, string RiderName, DateTime CreatedAt);
public record CommunityFeed(IReadOnlyList<FeedEntry> NewRoutes, IReadOnlyList<FeedEntry> UpcomingRides,
    IReadOnlyList<FeedEntry> Following);
public record CommentResponse(int Id, int RiderId, string RiderName, string Text, DateTime CreatedAt);
public record DiscussionResponse(int Reactions, bool HasReacted, PageResult<CommentResponse> Comments);
public record MessageResponse(int Id, int SenderId, string SenderName, string Text, DateTime CreatedAt);
public record ConversationResponse(int RiderId, string RiderName, DateTime LastMessageAt);
