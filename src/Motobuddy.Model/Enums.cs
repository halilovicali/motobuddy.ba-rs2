namespace Motobuddy.Model;

public enum UserRole { Rider = 1, Administrator }
public enum CategoryKind { RidingStyle = 1, Surface, Difficulty, Region, SupportTopic }
public enum RouteVisibility { Private = 1, Public }
public enum RidePace { Relaxed = 1, Moderate, Brisk }
public enum RideApproval { Open = 1, Manual }
public enum RideStatus { Scheduled = 1, Cancelled, Completed }
public enum ParticipationStatus { Pending = 1, Accepted, Declined, Withdrawn, Removed }
