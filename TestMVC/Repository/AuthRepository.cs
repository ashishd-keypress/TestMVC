using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using System;
using System.Data;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Repository
{
    public class AuthRepository : IAuthRepository
    {
        private readonly string _connectionString;

        public AuthRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection is missing in appsettings.json");

            DbInitializer.EnsureDatabaseSetup(_connectionString);
        }

        public async Task EnsureUserTableCreatedAsync()
        {
            DbInitializer.EnsureDatabaseSetup(_connectionString);
            await Task.CompletedTask;
        }

        public async Task<Tuple<LoginRes, int, string>> ValidateLoginAsync(LoginReq model)
        {
            string strDBError = string.Empty;
            var res = new LoginRes
            {
                Username = model.Username,
                Success = false
            };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    string? storedPassword = null;
                    int userId = 0;
                    string mobile = string.Empty;

                    using (var cmd = new SqlCommand("dbo.sp_GetUserForLogin", connection))
                    {
                        cmd.CommandType = CommandType.StoredProcedure;
                        cmd.Parameters.AddWithValue("@Username", model.Username.Trim());

                        using var reader = await cmd.ExecuteReaderAsync();
                        if (await reader.ReadAsync())
                        {
                            userId = reader.GetInt32(0);
                            res.Username = reader.GetString(1);
                            storedPassword = reader.GetString(2);
                            mobile = reader.GetString(3);
                        }
                    }

                    if (userId == 0 || string.IsNullOrEmpty(storedPassword))
                    {
                        res.Success = false;
                        res.Message = "Invalid username or password.";
                        return new Tuple<LoginRes, int, string>(res, 0, strDBError);
                    }

                    // Secure BCrypt password verification
                    bool isValidPassword = PasswordSecurity.VerifyPassword(model.Password, storedPassword);
                    if (!isValidPassword)
                    {
                        res.Success = false;
                        res.Message = "Invalid username or password.";
                        return new Tuple<LoginRes, int, string>(res, 0, strDBError);
                    }

                    res.UserId = userId;
                    res.MobileNumber = mobile;

                    // Update last login timestamp via Stored Procedure
                    using (var updateCmd = new SqlCommand("dbo.sp_UpdateUserLastLogin", connection))
                    {
                        updateCmd.CommandType = CommandType.StoredProcedure;
                        updateCmd.Parameters.AddWithValue("@UserId", userId);
                        await updateCmd.ExecuteNonQueryAsync();
                    }

                    res.Success = true;
                    res.Message = "Login successful!";
                    res.Token = Guid.NewGuid().ToString("N");
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error during login validation.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<LoginRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<RegisterRes, int, string>> RegisterUserAsync(RegisterReq model)
        {
            string strDBError = string.Empty;
            var res = new RegisterRes
            {
                Username = (model.Username ?? string.Empty).Trim(),
                Email = (model.Email ?? string.Empty).Trim().ToLowerInvariant(),
                MobileNumber = (model.MobileNumber ?? string.Empty).Trim(),
                Success = false
            };

            string hashedPassword = PasswordSecurity.HashPassword(model.Password);

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_RegisterUser", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@Username", res.Username);
                    cmd.Parameters.AddWithValue("@Email", res.Email);
                    cmd.Parameters.AddWithValue("@UserPassword", hashedPassword);
                    cmd.Parameters.AddWithValue("@MobileNumber", res.MobileNumber);

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        res.UserId = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                        res.Success = !reader.IsDBNull(1) && reader.GetBoolean(1);
                        res.Message = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
                    }
                    else
                    {
                        res.Success = false;
                        res.Message = "Unable to complete user registration.";
                    }
                }
                catch (SqlException sqlEx) when (sqlEx.Number == 2601 || sqlEx.Number == 2627)
                {
                    res.Success = false;
                    res.Message = sqlEx.Message.Contains("Email", StringComparison.OrdinalIgnoreCase)
                        ? "Email address is already registered. Please use a different email address."
                        : "Username is already taken. Please choose a different username.";
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error during user registration.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<RegisterRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }
    }
}
