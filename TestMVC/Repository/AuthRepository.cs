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
                            res.ThemeMode = reader.FieldCount > 4 && !reader.IsDBNull(4) ? reader.GetString(4) : "dark";
                            res.ColorTheme = reader.FieldCount > 5 && !reader.IsDBNull(5) ? reader.GetString(5) : "indigo";
                            res.StoreName = reader.FieldCount > 6 && !reader.IsDBNull(6) ? reader.GetString(6) : "SmartCell Mobile Store";
                            res.CompactMode = reader.FieldCount > 7 && !reader.IsDBNull(7) && reader.GetBoolean(7);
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

        private static async Task<string?> GetUserPasswordHashAsync(SqlConnection connection, int userId)
        {
            using var cmd = new SqlCommand("dbo.sp_GetUserPasswordById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync() && !reader.IsDBNull(2))
            {
                return reader.GetString(2);
            }

            return null;
        }

        public async Task<Tuple<ChangePasswordRes, int, string>> VerifyOldPasswordAsync(int userId, string oldPassword)
        {
            string strDBError = string.Empty;
            var res = new ChangePasswordRes { Success = false };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();
                    string? storedHash = await GetUserPasswordHashAsync(connection, userId);

                    if (string.IsNullOrEmpty(storedHash))
                    {
                        res.Message = "User account not found.";
                        return new Tuple<ChangePasswordRes, int, string>(res, 0, strDBError);
                    }

                    if (!PasswordSecurity.VerifyPassword(oldPassword, storedHash))
                    {
                        res.Message = "Current password is incorrect.";
                        return new Tuple<ChangePasswordRes, int, string>(res, 0, strDBError);
                    }

                    res.Success = true;
                    res.Message = "Current password verified.";
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error while verifying current password.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<ChangePasswordRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<ChangePasswordRes, int, string>> ChangePasswordAsync(int userId, ChangePasswordReq model)
        {
            string strDBError = string.Empty;
            var res = new ChangePasswordRes { Success = false };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();
                    string? storedHash = await GetUserPasswordHashAsync(connection, userId);

                    if (string.IsNullOrEmpty(storedHash))
                    {
                        res.Message = "User account not found.";
                        return new Tuple<ChangePasswordRes, int, string>(res, 0, strDBError);
                    }

                    if (!PasswordSecurity.VerifyPassword(model.OldPassword, storedHash))
                    {
                        res.Message = "Current password is incorrect.";
                        return new Tuple<ChangePasswordRes, int, string>(res, 0, strDBError);
                    }

                    if (PasswordSecurity.VerifyPassword(model.NewPassword, storedHash))
                    {
                        res.Message = "New password must be different from your current password.";
                        return new Tuple<ChangePasswordRes, int, string>(res, 0, strDBError);
                    }

                    string newHash = PasswordSecurity.HashPassword(model.NewPassword);

                    using var updateCmd = new SqlCommand("dbo.sp_ChangeUserPassword", connection);
                    updateCmd.CommandType = CommandType.StoredProcedure;
                    updateCmd.Parameters.AddWithValue("@UserId", userId);
                    updateCmd.Parameters.AddWithValue("@NewPasswordHash", newHash);

                    using var reader = await updateCmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        res.Success = !reader.IsDBNull(0) && reader.GetBoolean(0);
                        res.Message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                    }
                    else
                    {
                        res.Message = "Unable to update password.";
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error while updating password.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<ChangePasswordRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<UpdateThemeRes, int, string>> UpdateThemeAsync(int userId, UpdateThemeReq model)
        {
            string strDBError = string.Empty;
            var res = new UpdateThemeRes
            {
                Success = false,
                ThemeMode = model.ThemeMode,
                ColorTheme = model.ColorTheme
            };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();
                    using var cmd = new SqlCommand("dbo.sp_UpdateUserTheme", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@ThemeMode", model.ThemeMode ?? "dark");
                    cmd.Parameters.AddWithValue("@ColorTheme", model.ColorTheme ?? "indigo");

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        res.Success = !reader.IsDBNull(0) && reader.GetBoolean(0);
                        res.ThemeMode = reader.IsDBNull(1) ? "dark" : reader.GetString(1);
                        res.ColorTheme = reader.IsDBNull(2) ? "indigo" : reader.GetString(2);
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<UpdateThemeRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<UserSettingsRes?, int, string>> GetUserSettingsAsync(int userId)
        {
            string strDBError = string.Empty;
            UserSettingsRes? res = null;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();
                    using var cmd = new SqlCommand("dbo.sp_GetUserProfileSettings", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@UserId", userId);

                    using var reader = await cmd.ExecuteReaderAsync();
                    res = reader.DataReaderMapToSingle<UserSettingsRes>();
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                }
            }

            return new Tuple<UserSettingsRes?, int, string>(res, res != null ? 1 : 0, strDBError);
        }

        public async Task<Tuple<UpdateProfileRes, int, string>> UpdateUserProfileAsync(int userId, UpdateProfileReq model)
        {
            string strDBError = string.Empty;
            var res = new UpdateProfileRes
            {
                Success = false,
                Username = (model.Username ?? string.Empty).Trim(),
                Email = (model.Email ?? string.Empty).Trim().ToLowerInvariant(),
                MobileNumber = (model.MobileNumber ?? string.Empty).Trim()
            };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();
                    using var cmd = new SqlCommand("dbo.sp_UpdateUserProfile", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@Username", res.Username);
                    cmd.Parameters.AddWithValue("@Email", res.Email);
                    cmd.Parameters.AddWithValue("@MobileNumber", res.MobileNumber);

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        res.Success = !reader.IsDBNull(0) && reader.GetBoolean(0);
                        res.Message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                    }
                    else
                    {
                        res.Message = "Unable to update profile.";
                    }
                }
                catch (SqlException sqlEx) when (sqlEx.Number == 2601 || sqlEx.Number == 2627)
                {
                    res.Success = false;
                    res.Message = sqlEx.Message.Contains("Email", StringComparison.OrdinalIgnoreCase)
                        ? "Email address is already registered to another account."
                        : "Username is already taken by another account.";
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Message = "Database error while updating profile.";
                }
            }

            return new Tuple<UpdateProfileRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<UpdateStorePreferencesRes, int, string>> UpdateStorePreferencesAsync(int userId, UpdateStorePreferencesReq model)
        {
            string strDBError = string.Empty;
            var res = new UpdateStorePreferencesRes
            {
                Success = false,
                StoreName = string.IsNullOrWhiteSpace(model.StoreName) ? "SmartCell Mobile Store" : model.StoreName.Trim(),
                CompactMode = model.CompactMode
            };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();
                    using var cmd = new SqlCommand("dbo.sp_UpdateStorePreferences", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@StoreName", res.StoreName);
                    cmd.Parameters.AddWithValue("@StorePhone", (model.StorePhone ?? string.Empty).Trim());
                    cmd.Parameters.AddWithValue("@StoreAddress", (model.StoreAddress ?? string.Empty).Trim());
                    cmd.Parameters.AddWithValue("@StoreGSTIN", (model.StoreGSTIN ?? string.Empty).Trim());
                    cmd.Parameters.AddWithValue("@DefaultWarrantyDays", model.DefaultWarrantyDays);
                    cmd.Parameters.AddWithValue("@CompactMode", model.CompactMode);

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        res.Success = !reader.IsDBNull(0) && reader.GetBoolean(0);
                        res.Message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                    }
                    else
                    {
                        res.Message = "Unable to update store preferences.";
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Message = "Database error while updating store preferences.";
                }
            }

            return new Tuple<UpdateStorePreferencesRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }
    }
}
