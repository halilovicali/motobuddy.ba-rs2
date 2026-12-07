using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(80)] string DisplayName,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);

public record UpdateProfileRequest(
    [Required, StringLength(80)] string DisplayName,
    [StringLength(80)] string? MotorcycleType,
    [StringLength(500)] string? Interests);

public record CategoryRequest(
    [EnumDataType(typeof(CategoryKind))] CategoryKind Kind,
    [Required, StringLength(60)] string Name,
    bool IsActive = true);
