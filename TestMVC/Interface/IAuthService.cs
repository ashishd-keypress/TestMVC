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
    }
}
