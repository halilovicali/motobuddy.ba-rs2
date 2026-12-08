using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public record RideRequest(
    [Range(1, int.MaxValue)] int RouteId,
    [Required, StringLength(100)] string Title,
    DateTimeOffset StartsAt,
    [Required, StringLength(200)] string MeetingPlace,
    [EnumDataType(typeof(RidePace))] RidePace Pace,
    [Range(1, 100)] int Capacity,
    [EnumDataType(typeof(RideApproval))] RideApproval Approval);

public record ParticipationDecisionRequest([property: System.Text.Json.Serialization.JsonRequired] bool Accept, [StringLength(500)] string? Reason = null);
