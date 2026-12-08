using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(80)] string DisplayName,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public record LoginRequest(
    [Required, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);

public record UpdateProfileRequest(
    [Required, StringLength(80)] string DisplayName,
    [StringLength(80)] string? MotorcycleType,
    [StringLength(500)] string? Interests);

public record ChangePasswordRequest(
    [Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword,
    [Required, StringLength(128)] string ConfirmPassword);

public record RequestPasswordRecovery(
    [Required, EmailAddress, StringLength(254)] string Email);

public record ResetPasswordRequest(
    [Required, RegularExpression("^[a-fA-F0-9]{64}$", ErrorMessage = "Enter the 64-character code from the recovery email.")]
    string Code,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword,
    [Required, StringLength(128)] string ConfirmPassword);

public record CategoryRequest(
    [EnumDataType(typeof(CategoryKind))] CategoryKind Kind,
    [Required, StringLength(80)] string Name,
    bool IsActive = true);
