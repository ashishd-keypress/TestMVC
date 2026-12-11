using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Service
{
    public class AuthService : IAuthService
    {
        private readonly IAuthRepository _authRepository;

        public AuthService(IAuthRepository authRepository)
        {
            _authRepository = authRepository;
        }

        public async Task<Tuple<LoginRes, int, string>> LoginAsync(LoginReq model)
        {
            if (string.IsNullOrWhiteSpace(model.Username) || string.IsNullOrWhiteSpace(model.Password))
            {
                var errRes = new LoginRes
                {
                    Success = false,
                    Message = "Username and password are required."
                };
                return new Tuple<LoginRes, int, string>(errRes, 0, string.Empty);
            }

            return await _authRepository.ValidateLoginAsync(model);
        }

        public async Task<Tuple<RegisterRes, int, string>> RegisterAsync(RegisterReq model)
        {
            var strength = PasswordSecurity.ValidatePasswordStrength(model.Password);
            if (!strength.IsValid)
            {
                return new Tuple<RegisterRes, int, string>(
                    new RegisterRes { Success = false, Message = strength.ErrorMessage },
                    0, string.Empty);
            }

            var validationErrors = new List<ValidationResult>();
            var context = new ValidationContext(model);
            if (!Validator.TryValidateObject(model, context, validationErrors, validateAllProperties: true))
            {
                var errRes = new RegisterRes
                {
                    Success = false,
                    Message = validationErrors[0].ErrorMessage ?? "Please provide valid registration details."
                };
                return new Tuple<RegisterRes, int, string>(errRes, 0, string.Empty);
            }

            return await _authRepository.RegisterUserAsync(model);
        }

        public async Task<Tuple<ChangePasswordRes, int, string>> VerifyOldPasswordAsync(int userId, string oldPassword)
        {
            if (userId <= 0)
            {
                return new Tuple<ChangePasswordRes, int, string>(
                    new ChangePasswordRes { Success = false, Message = "Please log in again to verify your password." },
                    0, string.Empty);
            }

            if (string.IsNullOrWhiteSpace(oldPassword))
            {
                return new Tuple<ChangePasswordRes, int, string>(
                    new ChangePasswordRes { Success = false, Message = "Current password is required." },
                    0, string.Empty);
            }

            return await _authRepository.VerifyOldPasswordAsync(userId, oldPassword);
        }

        public async Task<Tuple<ChangePasswordRes, int, string>> ChangePasswordAsync(int userId, ChangePasswordReq model)
        {
            if (userId <= 0)
            {
                return new Tuple<ChangePasswordRes, int, string>(
                    new ChangePasswordRes { Success = false, Message = "Please log in again to change your password." },
                    0, string.Empty);
            }

            var strength = PasswordSecurity.ValidatePasswordStrength(model.NewPassword);
            if (!strength.IsValid)
            {
                return new Tuple<ChangePasswordRes, int, string>(
                    new ChangePasswordRes { Success = false, Message = strength.ErrorMessage },
                    0, string.Empty);
            }

            var validationErrors = new List<ValidationResult>();
            var context = new ValidationContext(model);
            if (!Validator.TryValidateObject(model, context, validationErrors, validateAllProperties: true))
            {
                return new Tuple<ChangePasswordRes, int, string>(
                    new ChangePasswordRes
                    {
                        Success = false,
                        Message = validationErrors[0].ErrorMessage ?? "Please provide valid password details."
                    },
                    0, string.Empty);
            }

            return await _authRepository.ChangePasswordAsync(userId, model);
        }

        public async Task<Tuple<UpdateThemeRes, int, string>> UpdateThemeAsync(int userId, UpdateThemeReq model)
        {
            if (userId <= 0)
            {
                return new Tuple<UpdateThemeRes, int, string>(
                    new UpdateThemeRes { Success = false }, 0, string.Empty);
            }

            return await _authRepository.UpdateThemeAsync(userId, model);
        }

        public async Task<Tuple<UserSettingsRes?, int, string>> GetUserSettingsAsync(int userId)
        {
            if (userId <= 0)
            {
                return new Tuple<UserSettingsRes?, int, string>(null, 0, string.Empty);
            }

            return await _authRepository.GetUserSettingsAsync(userId);
        }

        public async Task<Tuple<UpdateProfileRes, int, string>> UpdateUserProfileAsync(int userId, UpdateProfileReq model)
        {
            if (userId <= 0)
            {
                return new Tuple<UpdateProfileRes, int, string>(
                    new UpdateProfileRes { Success = false, Message = "Please sign in again." }, 0, string.Empty);
            }

            var validationErrors = new List<ValidationResult>();
            var context = new ValidationContext(model);
            if (!Validator.TryValidateObject(model, context, validationErrors, validateAllProperties: true))
            {
                return new Tuple<UpdateProfileRes, int, string>(
                    new UpdateProfileRes { Success = false, Message = validationErrors[0].ErrorMessage ?? "Invalid profile details." },
                    0, string.Empty);
            }

            return await _authRepository.UpdateUserProfileAsync(userId, model);
        }

        public async Task<Tuple<UpdateStorePreferencesRes, int, string>> UpdateStorePreferencesAsync(int userId, UpdateStorePreferencesReq model)
        {
            if (userId <= 0)
            {
                return new Tuple<UpdateStorePreferencesRes, int, string>(
                    new UpdateStorePreferencesRes { Success = false, Message = "Please sign in again." }, 0, string.Empty);
            }

            var validationErrors = new List<ValidationResult>();
            var context = new ValidationContext(model);
            if (!Validator.TryValidateObject(model, context, validationErrors, validateAllProperties: true))
            {
                return new Tuple<UpdateStorePreferencesRes, int, string>(
                    new UpdateStorePreferencesRes { Success = false, Message = validationErrors[0].ErrorMessage ?? "Invalid store preference details." },
                    0, string.Empty);
            }

            return await _authRepository.UpdateStorePreferencesAsync(userId, model);
        }

        public async Task<Tuple<SendEmailOtpRes, int, string>> GenerateEmailVerificationOtpAsync(
            int userId,
            string targetEmail,
            IEmailSender emailSender)
        {
            if (userId <= 0)
            {
                return new Tuple<SendEmailOtpRes, int, string>(
                    new SendEmailOtpRes { Success = false, Message = "Please sign in again." }, 0, string.Empty);
            }

            var req = new SendEmailOtpReq { Email = (targetEmail ?? string.Empty).Trim().ToLowerInvariant() };
            var validationErrors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(req, new ValidationContext(req), validationErrors, validateAllProperties: true))
            {
                return new Tuple<SendEmailOtpRes, int, string>(
                    new SendEmailOtpRes { Success = false, Message = validationErrors[0].ErrorMessage ?? "Invalid email address." },
                    0, string.Empty);
            }

            const int expiryMinutes = 10;
            string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            string otpHash = PasswordSecurity.ComputeSha256Hex($"{userId}:{req.Email}:{otp}");
            DateTime expiresAtUtc = DateTime.UtcNow.AddMinutes(expiryMinutes);

            var (saveRes, code, dbErr) = await _authRepository.SaveEmailVerificationOtpAsync(userId, req.Email, otpHash, expiresAtUtc);
            if (!string.IsNullOrEmpty(dbErr) || !saveRes.Success)
            {
                return new Tuple<SendEmailOtpRes, int, string>(saveRes, code, dbErr);
            }

            var delivery = await emailSender.SendVerificationOtpAsync(userId, req.Email, otp, expiryMinutes);
            if (!delivery.Sent)
            {
                await _authRepository.ClearFailedEmailOtpAsync(userId);
                saveRes.Success = false;
                saveRes.DeliveryMode = delivery.DeliveryMode;
                saveRes.SmtpNotConfigured = delivery.IsConfigurationMissing;
                saveRes.Message = delivery.ErrorMessage ?? "Failed to send verification OTP email.";
                return new Tuple<SendEmailOtpRes, int, string>(saveRes, 0, string.Empty);
            }

            saveRes.DeliveryMode = delivery.DeliveryMode;
            saveRes.ExpiresInSeconds = expiryMinutes * 60;
            saveRes.Message = $"Verification OTP sent successfully to {req.Email}. Check your inbox (or Spam folder).";
            return new Tuple<SendEmailOtpRes, int, string>(saveRes, 1, string.Empty);
        }

        public async Task<Tuple<VerifyEmailOtpRes, int, string>> VerifyEmailOtpAsync(int userId, VerifyEmailOtpReq model)
        {
            if (userId <= 0)
            {
                return new Tuple<VerifyEmailOtpRes, int, string>(
                    new VerifyEmailOtpRes { Success = false, Message = "Please sign in again." }, 0, string.Empty);
            }

            model.Email = (model.Email ?? string.Empty).Trim().ToLowerInvariant();
            model.Otp = (model.Otp ?? string.Empty).Trim();

            var validationErrors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(model, new ValidationContext(model), validationErrors, validateAllProperties: true))
            {
                return new Tuple<VerifyEmailOtpRes, int, string>(
                    new VerifyEmailOtpRes { Success = false, Email = model.Email, Message = validationErrors[0].ErrorMessage ?? "Please enter a valid 6-digit OTP." },
                    0, string.Empty);
            }

            string otpHash = PasswordSecurity.ComputeSha256Hex($"{userId}:{model.Email}:{model.Otp}");
            return await _authRepository.VerifyEmailOtpAsync(userId, model.Email, otpHash);
        }

        public async Task<Tuple<UpdateSmtpSettingsRes, int, string>> UpdateUserSmtpSettingsAsync(int userId, UpdateSmtpSettingsReq model)
        {
            if (userId <= 0)
            {
                return new Tuple<UpdateSmtpSettingsRes, int, string>(
                    new UpdateSmtpSettingsRes { Success = false, Message = "Please sign in again." }, 0, string.Empty);
            }

            var validationErrors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(model, new ValidationContext(model), validationErrors, validateAllProperties: true))
            {
                return new Tuple<UpdateSmtpSettingsRes, int, string>(
                    new UpdateSmtpSettingsRes { Success = false, Message = validationErrors[0].ErrorMessage ?? "Invalid SMTP configuration." },
                    0, string.Empty);
            }

            return await _authRepository.UpdateUserSmtpSettingsAsync(userId, model);
        }

        public async Task<Tuple<SendResetPasswordOtpRes, int, string>> GeneratePasswordResetOtpAsync(string email, IEmailSender emailSender)
        {
            var req = new SendResetPasswordOtpReq { Email = (email ?? string.Empty).Trim().ToLowerInvariant() };
            var validationErrors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(req, new ValidationContext(req), validationErrors, validateAllProperties: true))
            {
                return new Tuple<SendResetPasswordOtpRes, int, string>(
                    new SendResetPasswordOtpRes { Success = false, Email = req.Email, Message = validationErrors[0].ErrorMessage ?? "Please enter a valid email address." },
                    0, string.Empty);
            }

            const int expiryMinutes = 10;
            string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            string otpHash = PasswordSecurity.ComputeSha256Hex($"pwdreset:{req.Email}:{otp}");
            DateTime expiresAtUtc = DateTime.UtcNow.AddMinutes(expiryMinutes);

            var (saveRes, code, dbErr) = await _authRepository.SavePasswordResetOtpAsync(req.Email, otpHash, expiresAtUtc);
            if (!string.IsNullOrEmpty(dbErr) || !saveRes.Success)
            {
                return new Tuple<SendResetPasswordOtpRes, int, string>(saveRes, code, dbErr);
            }

            string subject = $"Password Reset OTP: {otp}";
            string htmlBody = $@"
                <div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 540px; margin: 0 auto; padding: 24px; border: 1px solid #e2e8f0; border-radius: 12px; background: #ffffff;"">
                    <h2 style=""color: #4f46e5; margin-top: 0; margin-bottom: 10px;"">Password Reset Request</h2>
                    <p style=""color: #334155; font-size: 14px; line-height: 1.5;"">Use the one-time reset code below to reset your TestMVC Store Manager password:</p>
                    <div style=""font-size: 30px; font-weight: 800; letter-spacing: 6px; padding: 16px 20px; background: #eef2ff; color: #312e81; border: 1px solid #c7d2fe; border-radius: 10px; text-align: center; margin: 20px 0;"">
                        {System.Net.WebUtility.HtmlEncode(otp)}
                    </div>
                    <p style=""color: #64748b; font-size: 13px; margin-bottom: 0;"">This OTP expires in <strong>{expiryMinutes} minutes</strong>. If you did not request a password reset, you can safely ignore this message.</p>
                </div>";

            var delivery = await emailSender.SendEmailAsync(saveRes.UserId > 0 ? saveRes.UserId : null, req.Email, subject, htmlBody);
            if (!delivery.Sent)
            {
                await _authRepository.ClearFailedPasswordResetOtpAsync(req.Email);
                saveRes.Success = false;
                saveRes.SmtpNotConfigured = delivery.IsConfigurationMissing;
                saveRes.Message = delivery.ErrorMessage ?? "Failed to send password reset OTP email.";
                return new Tuple<SendResetPasswordOtpRes, int, string>(saveRes, 0, string.Empty);
            }

            saveRes.ExpiresInSeconds = expiryMinutes * 60;
            saveRes.Message = $"Password reset OTP sent to {req.Email}. Check your inbox (or Spam folder).";
            return new Tuple<SendResetPasswordOtpRes, int, string>(saveRes, 1, string.Empty);
        }

        public async Task<Tuple<ResetPasswordRes, int, string>> ResetPasswordAsync(ResetPasswordReq model)
        {
            model.Email = (model.Email ?? string.Empty).Trim().ToLowerInvariant();
            model.Otp = (model.Otp ?? string.Empty).Trim();

            var strength = PasswordSecurity.ValidatePasswordStrength(model.NewPassword);
            if (!strength.IsValid)
            {
                return new Tuple<ResetPasswordRes, int, string>(
                    new ResetPasswordRes { Success = false, Message = strength.ErrorMessage },
                    0, string.Empty);
            }

            var validationErrors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(model, new ValidationContext(model), validationErrors, validateAllProperties: true))
            {
                return new Tuple<ResetPasswordRes, int, string>(
                    new ResetPasswordRes { Success = false, Message = validationErrors[0].ErrorMessage ?? "Please enter valid reset password details." },
                    0, string.Empty);
            }

            string otpHash = PasswordSecurity.ComputeSha256Hex($"pwdreset:{model.Email}:{model.Otp}");
            return await _authRepository.ResetPasswordByOtpAsync(model.Email, otpHash, model.NewPassword);
        }
    }
}
