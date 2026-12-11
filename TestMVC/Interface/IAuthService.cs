using System;
using System.Threading.Tasks;
using TestMVC.Models.ReqRes;

namespace TestMVC.Interface
{
    public interface IAuthService
    {
        Task<Tuple<LoginRes, int, string>> LoginAsync(LoginReq model);
        Task<Tuple<RegisterRes, int, string>> RegisterAsync(RegisterReq model);
        Task<Tuple<ChangePasswordRes, int, string>> VerifyOldPasswordAsync(int userId, string oldPassword);
        Task<Tuple<ChangePasswordRes, int, string>> ChangePasswordAsync(int userId, ChangePasswordReq model);
        Task<Tuple<UpdateThemeRes, int, string>> UpdateThemeAsync(int userId, UpdateThemeReq model);
        Task<Tuple<UserSettingsRes?, int, string>> GetUserSettingsAsync(int userId);
        Task<Tuple<UpdateProfileRes, int, string>> UpdateUserProfileAsync(int userId, UpdateProfileReq model);
        Task<Tuple<UpdateStorePreferencesRes, int, string>> UpdateStorePreferencesAsync(int userId, UpdateStorePreferencesReq model);
        Task<Tuple<SendEmailOtpRes, int, string>> GenerateEmailVerificationOtpAsync(int userId, string targetEmail, IEmailSender emailSender);
        Task<Tuple<VerifyEmailOtpRes, int, string>> VerifyEmailOtpAsync(int userId, VerifyEmailOtpReq model);
        Task<Tuple<UpdateSmtpSettingsRes, int, string>> UpdateUserSmtpSettingsAsync(int userId, UpdateSmtpSettingsReq model);
        Task<Tuple<SendResetPasswordOtpRes, int, string>> GeneratePasswordResetOtpAsync(string email, IEmailSender emailSender);
        Task<Tuple<ResetPasswordRes, int, string>> ResetPasswordAsync(ResetPasswordReq model);
    }
}
