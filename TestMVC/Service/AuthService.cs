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
    }
}
