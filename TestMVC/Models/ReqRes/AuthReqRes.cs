using System;
using System.ComponentModel.DataAnnotations;

namespace TestMVC.Models.ReqRes
{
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
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters long.")]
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
        [StringLength(100, MinimumLength = 6, ErrorMessage = "New password must be at least 6 characters long.")]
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
}
