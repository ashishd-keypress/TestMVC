using System;
using System.ComponentModel.DataAnnotations;
using Utility;

namespace TestMVC.Models.ReqRes
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class StrongPasswordAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            string? pwd = value as string;
            if (string.IsNullOrEmpty(pwd))
            {
                return ValidationResult.Success; // Let [Required] handle empty values
            }

            var check = PasswordSecurity.ValidatePasswordStrength(pwd);
            return check.IsValid
                ? ValidationResult.Success
                : new ValidationResult(check.ErrorMessage, string.IsNullOrEmpty(validationContext.MemberName) ? null : new[] { validationContext.MemberName });
        }
    }
    public class LoginReq
    {
        [Required(ErrorMessage = "Username is required.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        public string Password { get; set; } = string.Empty;

        public string? ValidationCode { get; set; }

        public string? ExpectedValidationCode { get; set; }
    }

    public class LoginRes
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string MobileNumber { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Token { get; set; }
        public string ThemeMode { get; set; } = "dark";
        public string ColorTheme { get; set; } = "indigo";
        public string StoreName { get; set; } = "SmartCell Mobile Store";
        public bool CompactMode { get; set; }
    }

    public class RegisterReq
    {
        [Required(ErrorMessage = "Username is required.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 100 characters.")]
        [RegularExpression(@"^[a-zA-Z0-9_.\-@]+$", ErrorMessage = "Username can only contain letters, numbers, and _ . - @ without spaces.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email address cannot exceed 150 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mobile number is required.")]
        [RegularExpression(@"^[0-9]{10,15}$", ErrorMessage = "Please enter a valid 10 to 15 digit mobile number.")]
        [StringLength(20)]
        public string MobileNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [StrongPassword]
        [MaxLength(100, ErrorMessage = "Password cannot exceed 100 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm password is required.")]
        [Compare("Password", ErrorMessage = "Password and confirm password do not match.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        public string? ValidationCode { get; set; }

        public string? ExpectedValidationCode { get; set; }
    }

    public class RegisterRes
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string MobileNumber { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class VerifyOldPasswordReq
    {
        [Required(ErrorMessage = "Current password is required.")]
        public string OldPassword { get; set; } = string.Empty;
    }

    public class ChangePasswordReq
    {
        [Required(ErrorMessage = "Current password is required.")]
        [DataType(DataType.Password)]
        public string OldPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required.")]
        [StrongPassword]
        [MaxLength(100, ErrorMessage = "New password cannot exceed 100 characters.")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm new password is required.")]
        [Compare("NewPassword", ErrorMessage = "New password and confirm password do not match.")]
        [DataType(DataType.Password)]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public class ChangePasswordRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class UpdateThemeReq
    {
        public string ThemeMode { get; set; } = "dark";
        public string ColorTheme { get; set; } = "indigo";
    }

    public class UpdateThemeRes
    {
        public bool Success { get; set; }
        public string ThemeMode { get; set; } = "dark";
        public string ColorTheme { get; set; } = "indigo";
    }

    public class UserSettingsRes
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string MobileNumber { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public DateTime? LastLoginDate { get; set; }
        public string ThemeMode { get; set; } = "dark";
        public string ColorTheme { get; set; } = "indigo";
        public string StoreName { get; set; } = "SmartCell Mobile Store";
        public string StorePhone { get; set; } = "+91 98765 43210";
        public string StoreAddress { get; set; } = "Cell City Plaza, Ground Floor, Station Road";
        public string StoreGSTIN { get; set; } = "24AAACS1234F1Z5";
        public int DefaultWarrantyDays { get; set; } = 365;
        public bool CompactMode { get; set; }
        public bool IsEmailVerified { get; set; }
        public DateTime? EmailVerifiedAt { get; set; }
        public string SmtpHost { get; set; } = string.Empty;
        public int SmtpPort { get; set; } = 587;
        public bool SmtpEnableSsl { get; set; } = true;
        public string SmtpSenderName { get; set; } = "TestMVC Store Manager";
        public string SmtpSenderEmail { get; set; } = string.Empty;
        public string SmtpUsername { get; set; } = string.Empty;
        public bool HasSmtpPassword { get; set; }
    }

    public class UpdateProfileReq
    {
        [Required(ErrorMessage = "Username is required.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 100 characters.")]
        [RegularExpression(@"^[a-zA-Z0-9_.\-@]+$", ErrorMessage = "Username can only contain letters, numbers, and _ . - @ without spaces.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email address cannot exceed 150 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mobile number is required.")]
        [RegularExpression(@"^[0-9]{10,15}$", ErrorMessage = "Please enter a valid 10 to 15 digit mobile number.")]
        [StringLength(20)]
        public string MobileNumber { get; set; } = string.Empty;
    }

    public class UpdateProfileRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string MobileNumber { get; set; } = string.Empty;
        public bool IsEmailVerified { get; set; }
    }

    public class UpdateStorePreferencesReq
    {
        [Required(ErrorMessage = "Store / Business Name is required.")]
        [StringLength(150, ErrorMessage = "Store name cannot exceed 150 characters.")]
        public string StoreName { get; set; } = "SmartCell Mobile Store";

        [StringLength(40)]
        public string StorePhone { get; set; } = "+91 98765 43210";

        [StringLength(300)]
        public string StoreAddress { get; set; } = string.Empty;

        [StringLength(50)]
        public string StoreGSTIN { get; set; } = string.Empty;

        [Range(0, 3650, ErrorMessage = "Default warranty days must be between 0 and 3650.")]
        public int DefaultWarrantyDays { get; set; } = 365;

        public bool CompactMode { get; set; }
    }

    public class UpdateStorePreferencesRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string StoreName { get; set; } = "SmartCell Mobile Store";
        public bool CompactMode { get; set; }
    }

    public class SendEmailOtpReq
    {
        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email address cannot exceed 150 characters.")]
        public string Email { get; set; } = string.Empty;
    }

    public class SendEmailOtpRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsEmailVerified { get; set; }
        public int ExpiresInSeconds { get; set; } = 600;
        public string DeliveryMode { get; set; } = "smtp";
        public bool SmtpNotConfigured { get; set; }
        public string? DevOtpHint { get; set; }
    }

    public class VerifyEmailOtpReq
    {
        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "OTP code is required.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be a 6-digit numeric code.")]
        public string Otp { get; set; } = string.Empty;
    }

    public class VerifyEmailOtpRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsEmailVerified { get; set; }
    }

    public class UpdateSmtpSettingsReq
    {
        [Required(ErrorMessage = "SMTP Host is required (e.g. smtp.gmail.com).")]
        [StringLength(150)]
        public string SmtpHost { get; set; } = string.Empty;

        [Range(1, 65535, ErrorMessage = "Port must be between 1 and 65535.")]
        public int SmtpPort { get; set; } = 587;

        public bool SmtpEnableSsl { get; set; } = true;

        [StringLength(150)]
        public string SmtpSenderName { get; set; } = "TestMVC Store Manager";

        [Required(ErrorMessage = "Sender Email is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid Sender Email address.")]
        [StringLength(150)]
        public string SmtpSenderEmail { get; set; } = string.Empty;

        [StringLength(150)]
        public string SmtpUsername { get; set; } = string.Empty;

        [StringLength(300)]
        public string? SmtpPassword { get; set; }
    }

    public class UpdateSmtpSettingsRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool HasSmtpPassword { get; set; }
    }

    public class SendResetPasswordOtpReq
    {
        [Required(ErrorMessage = "Registered email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email address cannot exceed 150 characters.")]
        public string Email { get; set; } = string.Empty;
    }

    public class SendResetPasswordOtpRes
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public int UserId { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int ExpiresInSeconds { get; set; } = 600;
        public bool SmtpNotConfigured { get; set; }
    }

    public class ResetPasswordReq
    {
        [Required(ErrorMessage = "Registered email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email address cannot exceed 150 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Verification OTP code is required.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be a 6-digit numeric code.")]
        public string Otp { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required.")]
        [StrongPassword]
        [MaxLength(100, ErrorMessage = "Password cannot exceed 100 characters.")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm new password is required.")]
        [Compare("NewPassword", ErrorMessage = "New password and confirm password do not match.")]
        [DataType(DataType.Password)]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public class ResetPasswordRes
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class SendTestEmailReq
    {
        [Required(ErrorMessage = "Recipient email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid recipient email address.")]
        public string ToEmail { get; set; } = string.Empty;
    }
}
