using System.Security.Cryptography;
using System.Text;

namespace Utility
{
    public sealed class PasswordValidationResult
    {
        public bool IsValid { get; init; }
        public string ErrorMessage { get; init; } = string.Empty;
        public bool IsCommonOrWeak { get; init; }
        public bool HasMinLength { get; init; }
        public bool HasUppercase { get; init; }
        public bool HasLowercase { get; init; }
        public bool HasDigit { get; init; }
        public bool HasSpecialChar { get; init; }
    }

    public static class PasswordSecurity
    {
        // Work factor 12 produces standard $2a$12$... hashes with 4,096 key derivation rounds
        private const int WorkFactor = 12;
        public const int MinimumPasswordLength = 8;

        private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
        {
            "123456", "1234567", "12345678", "123456789", "1234567890", "0123456789",
            "987654321", "9876543210", "111111", "11111111", "000000", "00000000",
            "123123", "12341234", "654321", "password", "password1", "password123",
            "password@1", "password@123", "passw0rd", "p@ssword", "p@ssw0rd", "p@ss1234",
            "qwerty", "qwerty123", "qwertyuiop", "qwerty@1", "qwerty@123", "qwert@123",
            "asdfghjkl", "zxcvbnm1", "admin", "admin123", "admin@123", "admin#123",
            "admin@1234", "administrator", "welcome", "welcome1", "welcome123",
            "welcome@1", "welcome@123", "letmein", "iloveyou", "abc123", "abc12345",
            "abcd1234", "a1b2c3d4", "monkey", "dragon", "sunshine", "princess",
            "football", "baseball", "shadow", "master", "pass@123", "user@123",
            "guest@123", "demo@123"
        };

        /// <summary>
        /// Validates password against minimum length (8), uppercase, lowercase, digit, special character,
        /// and common/easily-guessable password rules.
        /// </summary>
        public static PasswordValidationResult ValidatePasswordStrength(string? password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return new PasswordValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "Password is required."
                };
            }

            string trimmed = password.Trim();
            bool hasMinLen = password.Length >= MinimumPasswordLength;
            bool hasUpper = password.Any(char.IsUpper);
            bool hasLower = password.Any(char.IsLower);
            bool hasDigit = password.Any(char.IsDigit);
            bool hasSpecial = password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));

            bool isRepeatedSingleChar = trimmed.Length >= 4 && trimmed.Distinct().Count() == 1;
            if (CommonPasswords.Contains(trimmed) || isRepeatedSingleChar)
            {
                return new PasswordValidationResult
                {
                    IsValid = false,
                    IsCommonOrWeak = true,
                    HasMinLength = hasMinLen,
                    HasUppercase = hasUpper,
                    HasLowercase = hasLower,
                    HasDigit = hasDigit,
                    HasSpecialChar = hasSpecial,
                    ErrorMessage = "This password is too common or weak. Please choose a stronger password."
                };
            }

            if (password.Length > 100)
            {
                return new PasswordValidationResult
                {
                    IsValid = false,
                    HasMinLength = hasMinLen,
                    HasUppercase = hasUpper,
                    HasLowercase = hasLower,
                    HasDigit = hasDigit,
                    HasSpecialChar = hasSpecial,
                    ErrorMessage = "Password cannot exceed 100 characters."
                };
            }

            var missing = new List<string>();
            if (!hasMinLen) missing.Add("minimum 8 characters");
            if (!hasUpper) missing.Add("an uppercase letter (A-Z)");
            if (!hasLower) missing.Add("a lowercase letter (a-z)");
            if (!hasDigit) missing.Add("a numeric digit (0-9)");
            if (!hasSpecial) missing.Add("a special character (e.g., @, #, $, %, &)");

            if (missing.Count > 0)
            {
                return new PasswordValidationResult
                {
                    IsValid = false,
                    HasMinLength = hasMinLen,
                    HasUppercase = hasUpper,
                    HasLowercase = hasLower,
                    HasDigit = hasDigit,
                    HasSpecialChar = hasSpecial,
                    ErrorMessage = $"Password must include: {string.Join(", ", missing)}."
                };
            }

            return new PasswordValidationResult
            {
                IsValid = true,
                HasMinLength = true,
                HasUppercase = true,
                HasLowercase = true,
                HasDigit = true,
                HasSpecialChar = true
            };
        }

        /// <summary>
        /// Hashes a plain-text password using BCrypt with workFactor 12.
        /// Resulting hash format: $2a$12$... (includes algorithm, cost, salt, and hash in 60 chars).
        /// </summary>
        public static string HashPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new ArgumentException("Password cannot be empty.", nameof(password));
            }

            return BCrypt.Net.BCrypt.HashPassword(password, workFactor: WorkFactor);
        }

        /// <summary>
        /// Verifies a plain-text password against a stored BCrypt hash.
        /// </summary>
        public static bool VerifyPassword(string password, string storedHash)
        {
            if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(storedHash))
            {
                return false;
            }

            try
            {
                return BCrypt.Net.BCrypt.Verify(password, storedHash);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Computes lowercase SHA-256 hex digest for OTP binding without storing plaintext codes in the database.
        /// </summary>
        public static string ComputeSha256Hex(string input)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
