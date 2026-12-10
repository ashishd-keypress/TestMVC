using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;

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
    }
}
