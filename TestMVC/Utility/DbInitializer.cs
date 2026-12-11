using Microsoft.Data.SqlClient;
using System;

namespace Utility
{
    public static class DbInitializer
    {
        private static bool _initialized = false;
        private static readonly object _lock = new object();

        /// <summary>
        /// Verifies the configured SQL Server connection string and falls back to common local
        /// SQL Server instances (.\SQLEXPRESS, ., (localdb)\MSSQLLocalDB) only if the configured
        /// server is unreachable.
        /// </summary>
        public static string ResolveConnectionString(string? configuredConnectionString)
        {
            if (string.IsNullOrWhiteSpace(configuredConnectionString))
            {
                return string.Empty;
            }

            if (CanOpenConnection(configuredConnectionString))
            {
                return configuredConnectionString;
            }

            try
            {
                var baseBuilder = new SqlConnectionStringBuilder(configuredConnectionString);
                string[] candidateServers = { @".\SQLEXPRESS", ".", @"(localdb)\MSSQLLocalDB" };

                foreach (var server in candidateServers)
                {
                    if (string.Equals(baseBuilder.DataSource, server, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var candidateBuilder = new SqlConnectionStringBuilder(configuredConnectionString)
                    {
                        DataSource = server
                    };

                    if (CanOpenConnection(candidateBuilder.ConnectionString))
                    {
                        return candidateBuilder.ConnectionString;
                    }
                }
            }
            catch
            {
                // Return the original connection string if parsing fails
            }

            return configuredConnectionString;
        }

        private static bool CanOpenConnection(string connectionString)
        {
            try
            {
                var probeBuilder = new SqlConnectionStringBuilder(connectionString)
                {
                    ConnectTimeout = 3
                };
                using var conn = new SqlConnection(probeBuilder.ConnectionString);
                conn.Open();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void EnsureDatabaseSetup(string connectionString)
        {
            if (_initialized) return;

            lock (_lock)
            {
                if (_initialized) return;

                try
                {
                    using var connection = new SqlConnection(connectionString);
                    connection.Open();

                    // 1. Ensure Users table exists (WITHOUT IsApproved, with UserPassword)
                    using (var cmd = new SqlCommand(@"
                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
                        BEGIN
                            CREATE TABLE dbo.Users (
                                UserId INT IDENTITY(1,1) PRIMARY KEY,
                                Username NVARCHAR(100) NOT NULL UNIQUE,
                                UserPassword NVARCHAR(255) NOT NULL,
                                MobileNumber NVARCHAR(20) NOT NULL,
                                IsDelete BIT NOT NULL DEFAULT 0,
                                CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
                                LastLoginDate DATETIME NULL
                            );
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 2. Drop IsApproved column and its default constraint if it exists (completely remove User Approvals from DB)
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'IsApproved')
                        BEGIN
                            DECLARE @constraintName NVARCHAR(200);
                            SELECT @constraintName = d.name
                            FROM sys.default_constraints d
                            JOIN sys.columns c ON d.parent_column_id = c.column_id AND d.parent_object_id = c.object_id
                            WHERE d.parent_object_id = OBJECT_ID('dbo.Users') AND c.name = 'IsApproved';

                            IF @constraintName IS NOT NULL
                            BEGIN
                                EXEC('ALTER TABLE dbo.Users DROP CONSTRAINT ' + @constraintName);
                            END

                            ALTER TABLE dbo.Users DROP COLUMN IsApproved;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 2b. Migrate to single UserPassword column and remove legacy PasswordHash / PasswordSalt
                    using (var cmd = new SqlCommand(@"
                        -- Ensure UserPassword column exists
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'UserPassword')
                        BEGIN
                            ALTER TABLE dbo.Users ADD UserPassword NVARCHAR(255) NULL;
                        END

                        -- Migrate existing BCrypt password hashes from PasswordHash if present
                        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'PasswordHash')
                        BEGIN
                            EXEC('UPDATE dbo.Users SET UserPassword = PasswordHash WHERE (UserPassword IS NULL OR UserPassword = '''') AND (PasswordHash LIKE ''$2a$%'' OR PasswordHash LIKE ''$2b$%'' OR PasswordHash LIKE ''$2y$%'')');
                        END

                        -- Drop legacy PasswordHash column and any default constraint
                        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'PasswordHash')
                        BEGIN
                            DECLARE @hashConstraint NVARCHAR(200);
                            SELECT @hashConstraint = d.name
                            FROM sys.default_constraints d
                            JOIN sys.columns c ON d.parent_column_id = c.column_id AND d.parent_object_id = c.object_id
                            WHERE d.parent_object_id = OBJECT_ID('dbo.Users') AND c.name = 'PasswordHash';

                            IF @hashConstraint IS NOT NULL
                            BEGIN
                                EXEC('ALTER TABLE dbo.Users DROP CONSTRAINT ' + @hashConstraint);
                            END

                            ALTER TABLE dbo.Users DROP COLUMN PasswordHash;
                        END

                        -- Drop legacy PasswordSalt column and any default constraint
                        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'PasswordSalt')
                        BEGIN
                            DECLARE @saltConstraint NVARCHAR(200);
                            SELECT @saltConstraint = d.name
                            FROM sys.default_constraints d
                            JOIN sys.columns c ON d.parent_column_id = c.column_id AND d.parent_object_id = c.object_id
                            WHERE d.parent_object_id = OBJECT_ID('dbo.Users') AND c.name = 'PasswordSalt';

                            IF @saltConstraint IS NOT NULL
                            BEGIN
                                EXEC('ALTER TABLE dbo.Users DROP CONSTRAINT ' + @saltConstraint);
                            END

                            ALTER TABLE dbo.Users DROP COLUMN PasswordSalt;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 3. Seed / Ensure Admin User: Ashish@123 with Password: xyz@123 using BCrypt (without overwriting existing passwords)
                    string adminPasswordHash = PasswordSecurity.HashPassword("xyz@123");

                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT 1 FROM dbo.Users WHERE LOWER(Username) = 'ashish@123')
                        BEGIN
                            UPDATE dbo.Users 
                            SET UserPassword = CASE WHEN UserPassword IS NULL OR LTRIM(RTRIM(UserPassword)) = '' THEN @UserPassword ELSE UserPassword END,
                                IsDelete = 0
                            WHERE LOWER(Username) = 'ashish@123';
                        END
                        ELSE IF NOT EXISTS (SELECT 1 FROM dbo.Users)
                        BEGIN
                            INSERT INTO dbo.Users (Username, UserPassword, MobileNumber, IsDelete, CreatedDate)
                            VALUES ('Ashish@123', @UserPassword, '9876543210', 0, GETDATE());
                        END;

                        -- Ensure any remaining NULL values are initialized and enforce NOT NULL
                        UPDATE dbo.Users SET UserPassword = @UserPassword WHERE UserPassword IS NULL;
                        ALTER TABLE dbo.Users ALTER COLUMN UserPassword NVARCHAR(255) NOT NULL;", connection))
                    {
                        cmd.Parameters.AddWithValue("@UserPassword", adminPasswordHash);
                        cmd.ExecuteNonQuery();
                    }

                    // 3b. Ensure Users.Email column and unique filtered index exist for registration
                    using (var cmd = new SqlCommand(@"
                        SET ANSI_NULLS ON;
                        SET ANSI_PADDING ON;
                        SET ANSI_WARNINGS ON;
                        SET CONCAT_NULL_YIELDS_NULL ON;
                        SET QUOTED_IDENTIFIER ON;
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'Email')
                        BEGIN
                            ALTER TABLE dbo.Users ADD Email NVARCHAR(150) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'UQ_Users_Email')
                        BEGIN
                            EXEC('CREATE UNIQUE NONCLUSTERED INDEX UQ_Users_Email ON dbo.Users (Email) WHERE Email IS NOT NULL AND IsDelete = 0;');
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'ThemeMode')
                        BEGIN
                            ALTER TABLE dbo.Users ADD ThemeMode NVARCHAR(20) NOT NULL CONSTRAINT DF_Users_ThemeMode DEFAULT N'dark';
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'ColorTheme')
                        BEGIN
                            ALTER TABLE dbo.Users ADD ColorTheme NVARCHAR(30) NOT NULL CONSTRAINT DF_Users_ColorTheme DEFAULT N'indigo';
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'StoreName')
                        BEGIN
                            ALTER TABLE dbo.Users ADD StoreName NVARCHAR(150) NOT NULL CONSTRAINT DF_Users_StoreName DEFAULT N'SmartCell Mobile Store';
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'StorePhone')
                        BEGIN
                            ALTER TABLE dbo.Users ADD StorePhone NVARCHAR(40) NOT NULL CONSTRAINT DF_Users_StorePhone DEFAULT N'+91 98765 43210';
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'StoreAddress')
                        BEGIN
                            ALTER TABLE dbo.Users ADD StoreAddress NVARCHAR(300) NOT NULL CONSTRAINT DF_Users_StoreAddress DEFAULT N'Cell City Plaza, Ground Floor, Station Road';
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'StoreGSTIN')
                        BEGIN
                            ALTER TABLE dbo.Users ADD StoreGSTIN NVARCHAR(50) NOT NULL CONSTRAINT DF_Users_StoreGSTIN DEFAULT N'24AAACS1234F1Z5';
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'DefaultWarrantyDays')
                        BEGIN
                            ALTER TABLE dbo.Users ADD DefaultWarrantyDays INT NOT NULL CONSTRAINT DF_Users_WarrantyDays DEFAULT 365;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'CompactMode')
                        BEGIN
                            ALTER TABLE dbo.Users ADD CompactMode BIT NOT NULL CONSTRAINT DF_Users_CompactMode DEFAULT 0;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'IsEmailVerified')
                        BEGIN
                            ALTER TABLE dbo.Users ADD IsEmailVerified BIT NOT NULL CONSTRAINT DF_Users_IsEmailVerified DEFAULT 0;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'EmailVerifiedAt')
                        BEGIN
                            ALTER TABLE dbo.Users ADD EmailVerifiedAt DATETIME2 NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'EmailOtpHash')
                        BEGIN
                            ALTER TABLE dbo.Users ADD EmailOtpHash NVARCHAR(128) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'EmailOtpTarget')
                        BEGIN
                            ALTER TABLE dbo.Users ADD EmailOtpTarget NVARCHAR(150) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'EmailOtpExpiresAt')
                        BEGIN
                            ALTER TABLE dbo.Users ADD EmailOtpExpiresAt DATETIME2 NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'EmailOtpAttempts')
                        BEGIN
                            ALTER TABLE dbo.Users ADD EmailOtpAttempts INT NOT NULL CONSTRAINT DF_Users_EmailOtpAttempts DEFAULT 0;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpHost')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpHost NVARCHAR(150) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpPort')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpPort INT NOT NULL CONSTRAINT DF_Users_SmtpPort DEFAULT 587;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpEnableSsl')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpEnableSsl BIT NOT NULL CONSTRAINT DF_Users_SmtpEnableSsl DEFAULT 1;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpSenderName')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpSenderName NVARCHAR(150) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpSenderEmail')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpSenderEmail NVARCHAR(150) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpUsername')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpUsername NVARCHAR(150) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SmtpPassword')
                        BEGIN
                            ALTER TABLE dbo.Users ADD SmtpPassword NVARCHAR(300) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'PasswordResetOtpHash')
                        BEGIN
                            ALTER TABLE dbo.Users ADD PasswordResetOtpHash NVARCHAR(128) NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'PasswordResetOtpExpiresAt')
                        BEGIN
                            ALTER TABLE dbo.Users ADD PasswordResetOtpExpiresAt DATETIME2 NULL;
                        END;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'PasswordResetOtpAttempts')
                        BEGIN
                            ALTER TABLE dbo.Users ADD PasswordResetOtpAttempts INT NOT NULL CONSTRAINT DF_Users_PasswordResetOtpAttempts DEFAULT 0;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 3c. Ensure Auth Stored Procedures exist and support both Username/Email login, Registration & User Theme
                    using (var cmd = new SqlCommand("SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetUserForLogin
                            @Username NVARCHAR(150)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanInput NVARCHAR(150) = LTRIM(RTRIM(@Username));

                            SELECT TOP 1 UserId, Username, UserPassword, MobileNumber,
                                   ISNULL(ThemeMode, N'dark') AS ThemeMode,
                                   ISNULL(ColorTheme, N'indigo') AS ColorTheme,
                                   ISNULL(StoreName, N'SmartCell Mobile Store') AS StoreName,
                                   ISNULL(CompactMode, 0) AS CompactMode
                            FROM dbo.Users
                            WHERE IsDelete = 0
                              AND (
                                  LOWER(Username) = LOWER(@CleanInput)
                                  OR (Email IS NOT NULL AND LOWER(Email) = LOWER(@CleanInput))
                              );
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_RegisterUser
                            @Username NVARCHAR(100),
                            @Email NVARCHAR(150),
                            @UserPassword NVARCHAR(255),
                            @MobileNumber NVARCHAR(20)
                        AS
                        BEGIN
                            SET NOCOUNT ON;

                            DECLARE @CleanUsername NVARCHAR(100) = LTRIM(RTRIM(ISNULL(@Username, N'')));
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@Email, N''))));
                            DECLARE @CleanMobile NVARCHAR(20) = LTRIM(RTRIM(ISNULL(@MobileNumber, N'')));

                            IF @CleanUsername = N'' OR @CleanEmail = N'' OR ISNULL(@UserPassword, N'') = N'' OR @CleanMobile = N''
                            BEGIN
                                SELECT CAST(0 AS INT) AS UserId,
                                       CAST(0 AS BIT) AS Success,
                                       N'Username, email, mobile number, and password are required.' AS Message;
                                RETURN;
                            END

                            IF EXISTS (SELECT 1 FROM dbo.Users WHERE LOWER(Username) = LOWER(@CleanUsername))
                            BEGIN
                                SELECT CAST(0 AS INT) AS UserId,
                                       CAST(0 AS BIT) AS Success,
                                       N'Username is already taken. Please choose a different username.' AS Message;
                                RETURN;
                            END

                            IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email IS NOT NULL AND LOWER(Email) = @CleanEmail AND IsDelete = 0)
                            BEGIN
                                SELECT CAST(0 AS INT) AS UserId,
                                       CAST(0 AS BIT) AS Success,
                                       N'Email address is already registered. Please use a different email address.' AS Message;
                                RETURN;
                            END

                            INSERT INTO dbo.Users (Username, Email, UserPassword, MobileNumber, IsDelete, CreatedDate)
                            VALUES (@CleanUsername, @CleanEmail, @UserPassword, @CleanMobile, 0, GETDATE());

                            DECLARE @NewUserId INT = CAST(SCOPE_IDENTITY() AS INT);

                            IF @NewUserId > 0 AND OBJECT_ID('dbo.sp_EnsureUserPaymentMethods', 'P') IS NOT NULL
                            BEGIN
                                EXEC dbo.sp_EnsureUserPaymentMethods @UserId = @NewUserId;
                            END

                            IF @NewUserId > 0 AND OBJECT_ID('dbo.sp_EnsureUserExpenseCategories', 'P') IS NOT NULL
                            BEGIN
                                EXEC dbo.sp_EnsureUserExpenseCategories @UserId = @NewUserId;
                            END

                            SELECT @NewUserId AS UserId,
                                   CAST(1 AS BIT) AS Success,
                                   N'Registration successful! You can now sign in with your credentials.' AS Message;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_UpdateUserLastLogin
                            @UserId INT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            UPDATE dbo.Users
                            SET LastLoginDate = GETDATE()
                            WHERE UserId = @UserId;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetUserPasswordById
                            @UserId INT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT TOP 1 UserId, Username, UserPassword
                            FROM dbo.Users
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_ChangeUserPassword
                            @UserId INT,
                            @NewPasswordHash NVARCHAR(255)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @UserId IS NULL OR @UserId <= 0 OR ISNULL(@NewPasswordHash, N'') = N''
                               OR NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'User account not found.' AS Message;
                                RETURN;
                            END

                            UPDATE dbo.Users
                            SET UserPassword = @NewPasswordHash
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0;

                            SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success,
                                   CASE WHEN @@ROWCOUNT > 0 THEN N'Password updated successfully.' ELSE N'Unable to update password.' END AS Message;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_UpdateUserTheme
                            @UserId INT,
                            @ThemeMode NVARCHAR(20),
                            @ColorTheme NVARCHAR(30)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanMode NVARCHAR(20) = CASE WHEN LOWER(LTRIM(RTRIM(ISNULL(@ThemeMode, N'dark')))) = N'light' THEN N'light' ELSE N'dark' END;
                            DECLARE @CleanPalette NVARCHAR(30) = LOWER(LTRIM(RTRIM(ISNULL(@ColorTheme, N'indigo'))));
                            IF @CleanPalette NOT IN (N'indigo', N'emerald', N'violet', N'amber', N'rose', N'cyan', N'teal', N'slate')
                                SET @CleanPalette = N'indigo';

                            UPDATE dbo.Users
                            SET ThemeMode = @CleanMode,
                                ColorTheme = @CleanPalette
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0;

                            SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success,
                                   @CleanMode AS ThemeMode,
                                   @CleanPalette AS ColorTheme;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetUserProfileSettings
                            @UserId INT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT TOP 1
                                UserId,
                                Username,
                                ISNULL(Email, N'') AS Email,
                                MobileNumber,
                                CreatedDate,
                                LastLoginDate,
                                ISNULL(ThemeMode, N'dark') AS ThemeMode,
                                ISNULL(ColorTheme, N'indigo') AS ColorTheme,
                                ISNULL(StoreName, N'SmartCell Mobile Store') AS StoreName,
                                ISNULL(StorePhone, N'+91 98765 43210') AS StorePhone,
                                ISNULL(StoreAddress, N'Cell City Plaza, Ground Floor, Station Road') AS StoreAddress,
                                ISNULL(StoreGSTIN, N'24AAACS1234F1Z5') AS StoreGSTIN,
                                ISNULL(DefaultWarrantyDays, 365) AS DefaultWarrantyDays,
                                ISNULL(CompactMode, 0) AS CompactMode,
                                ISNULL(IsEmailVerified, 0) AS IsEmailVerified,
                                EmailVerifiedAt,
                                ISNULL(SmtpHost, N'') AS SmtpHost,
                                ISNULL(SmtpPort, 587) AS SmtpPort,
                                ISNULL(SmtpEnableSsl, 1) AS SmtpEnableSsl,
                                ISNULL(SmtpSenderName, N'TestMVC Store Manager') AS SmtpSenderName,
                                ISNULL(SmtpSenderEmail, N'') AS SmtpSenderEmail,
                                ISNULL(SmtpUsername, N'') AS SmtpUsername,
                                CAST(CASE WHEN ISNULL(SmtpPassword, N'') <> N'' THEN 1 ELSE 0 END AS BIT) AS HasSmtpPassword
                            FROM dbo.Users
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_UpdateUserProfile
                            @UserId INT,
                            @Username NVARCHAR(100),
                            @Email NVARCHAR(150),
                            @MobileNumber NVARCHAR(20)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanUsername NVARCHAR(100) = LTRIM(RTRIM(ISNULL(@Username, N'')));
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@Email, N''))));
                            DECLARE @CleanMobile NVARCHAR(20) = LTRIM(RTRIM(ISNULL(@MobileNumber, N'')));

                            IF @CleanUsername = N'' OR @CleanEmail = N'' OR @CleanMobile = N''
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Username, email, and mobile number are required.' AS Message, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF EXISTS (SELECT 1 FROM dbo.Users WHERE LOWER(Username) = LOWER(@CleanUsername) AND UserId <> @UserId)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Username is already taken by another account.' AS Message, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email IS NOT NULL AND LOWER(Email) = @CleanEmail AND UserId <> @UserId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Email address is already registered to another account.' AS Message, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            DECLARE @CurrentEmail NVARCHAR(150) = N'';
                            DECLARE @CurrentVerified BIT = 0;
                            SELECT @CurrentEmail = LOWER(LTRIM(RTRIM(ISNULL(Email, N'')))),
                                   @CurrentVerified = ISNULL(IsEmailVerified, 0)
                            FROM dbo.Users
                            WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;

                            DECLARE @EmailChanged BIT = CASE WHEN @CurrentEmail <> @CleanEmail THEN 1 ELSE 0 END;
                            DECLARE @NewVerified BIT = CASE WHEN @EmailChanged = 1 THEN 0 ELSE @CurrentVerified END;

                            UPDATE dbo.Users
                            SET Username = @CleanUsername,
                                Email = @CleanEmail,
                                MobileNumber = @CleanMobile,
                                IsEmailVerified = @NewVerified,
                                EmailVerifiedAt = CASE WHEN @EmailChanged = 1 THEN NULL ELSE EmailVerifiedAt END,
                                EmailOtpHash = CASE WHEN @EmailChanged = 1 THEN NULL ELSE EmailOtpHash END,
                                EmailOtpTarget = CASE WHEN @EmailChanged = 1 THEN NULL ELSE EmailOtpTarget END,
                                EmailOtpExpiresAt = CASE WHEN @EmailChanged = 1 THEN NULL ELSE EmailOtpExpiresAt END,
                                EmailOtpAttempts = CASE WHEN @EmailChanged = 1 THEN 0 ELSE EmailOtpAttempts END
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0;

                            DECLARE @Affected INT = @@ROWCOUNT;
                            SELECT CAST(CASE WHEN @Affected > 0 THEN 1 ELSE 0 END AS BIT) AS Success,
                                   CASE
                                       WHEN @Affected = 0 THEN N'Account not found.'
                                       WHEN @EmailChanged = 1 THEN N'Profile updated! Your email address changed and must be verified.'
                                       ELSE N'Profile updated successfully.'
                                   END AS Message,
                                   @NewVerified AS IsEmailVerified;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveEmailVerificationOtp
                            @UserId INT,
                            @TargetEmail NVARCHAR(150),
                            @OtpHash NVARCHAR(128),
                            @ExpiresAt DATETIME2
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@TargetEmail, N''))));

                            IF @CleanEmail = N'' OR ISNULL(@OtpHash, N'') = N''
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'A valid email address is required.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email IS NOT NULL AND LOWER(Email) = @CleanEmail AND UserId <> @UserId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Email address is already registered to another account.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            DECLARE @OldEmail NVARCHAR(150) = N'';
                            SELECT @OldEmail = LOWER(LTRIM(RTRIM(ISNULL(Email, N''))))
                            FROM dbo.Users
                            WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;

                            IF @OldEmail <> @CleanEmail
                            BEGIN
                                UPDATE dbo.Users
                                SET Email = @CleanEmail,
                                    IsEmailVerified = 0,
                                    EmailVerifiedAt = NULL,
                                    EmailOtpHash = @OtpHash,
                                    EmailOtpTarget = @CleanEmail,
                                    EmailOtpExpiresAt = @ExpiresAt,
                                    EmailOtpAttempts = 0
                                WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;
                            END
                            ELSE
                            BEGIN
                                UPDATE dbo.Users
                                SET EmailOtpHash = @OtpHash,
                                    EmailOtpTarget = @CleanEmail,
                                    EmailOtpExpiresAt = @ExpiresAt,
                                    EmailOtpAttempts = 0
                                WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;
                            END

                            IF @@ROWCOUNT = 0
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Account not found.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            SELECT CAST(1 AS BIT) AS Success,
                                   N'Verification OTP generated and queued for delivery.' AS Message,
                                   @CleanEmail AS Email,
                                   (SELECT ISNULL(IsEmailVerified, 0) FROM dbo.Users WHERE UserId = @UserId) AS IsEmailVerified;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_VerifyEmailOtp
                            @UserId INT,
                            @TargetEmail NVARCHAR(150),
                            @OtpHash NVARCHAR(128)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@TargetEmail, N''))));
                            DECLARE @StoredHash NVARCHAR(128);
                            DECLARE @StoredTarget NVARCHAR(150);
                            DECLARE @ExpiresAt DATETIME2;
                            DECLARE @Attempts INT;

                            SELECT @StoredHash = EmailOtpHash,
                                   @StoredTarget = LOWER(LTRIM(RTRIM(ISNULL(EmailOtpTarget, N'')))),
                                   @ExpiresAt = EmailOtpExpiresAt,
                                   @Attempts = ISNULL(EmailOtpAttempts, 0)
                            FROM dbo.Users
                            WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;

                            IF @StoredHash IS NULL OR @ExpiresAt IS NULL
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'No active verification OTP found. Please click Verify Email to request a new code.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF @StoredTarget <> @CleanEmail
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Email address changed after OTP was sent. Please request a new OTP for this email.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF @Attempts >= 5
                            BEGIN
                                UPDATE dbo.Users
                                SET EmailOtpHash = NULL, EmailOtpTarget = NULL, EmailOtpExpiresAt = NULL, EmailOtpAttempts = 0
                                WHERE UserId = @UserId;

                                SELECT CAST(0 AS BIT) AS Success, N'Maximum verification attempts reached. Please click Resend OTP for a new code.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF SYSUTCDATETIME() > @ExpiresAt
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Your OTP has expired. Please click Resend OTP to receive a new code.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            IF @StoredHash <> @OtpHash
                            BEGIN
                                UPDATE dbo.Users
                                SET EmailOtpAttempts = ISNULL(EmailOtpAttempts, 0) + 1
                                WHERE UserId = @UserId;

                                SELECT CAST(0 AS BIT) AS Success, N'Invalid OTP code. Please check your email and try again.' AS Message, @CleanEmail AS Email, CAST(0 AS BIT) AS IsEmailVerified;
                                RETURN;
                            END

                            UPDATE dbo.Users
                            SET Email = @CleanEmail,
                                IsEmailVerified = 1,
                                EmailVerifiedAt = SYSUTCDATETIME(),
                                EmailOtpHash = NULL,
                                EmailOtpTarget = NULL,
                                EmailOtpExpiresAt = NULL,
                                EmailOtpAttempts = 0
                            WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;

                            SELECT CAST(1 AS BIT) AS Success,
                                   N'Email address verified successfully!' AS Message,
                                   @CleanEmail AS Email,
                                   CAST(1 AS BIT) AS IsEmailVerified;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_ClearFailedEmailOtp
                            @UserId INT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            UPDATE dbo.Users
                            SET EmailOtpHash = NULL,
                                EmailOtpTarget = NULL,
                                EmailOtpExpiresAt = NULL,
                                EmailOtpAttempts = 0
                            WHERE UserId = @UserId;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetUserSmtpSettings
                            @UserId INT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT TOP 1
                                ISNULL(SmtpHost, N'') AS SmtpHost,
                                ISNULL(SmtpPort, 587) AS SmtpPort,
                                ISNULL(SmtpEnableSsl, 1) AS SmtpEnableSsl,
                                ISNULL(SmtpSenderName, N'TestMVC Store Manager') AS SmtpSenderName,
                                ISNULL(SmtpSenderEmail, N'') AS SmtpSenderEmail,
                                ISNULL(SmtpUsername, N'') AS SmtpUsername,
                                ISNULL(SmtpPassword, N'') AS SmtpPassword
                            FROM dbo.Users
                            WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_UpdateUserSmtpSettings
                            @UserId INT,
                            @SmtpHost NVARCHAR(150),
                            @SmtpPort INT,
                            @SmtpEnableSsl BIT,
                            @SmtpSenderName NVARCHAR(150),
                            @SmtpSenderEmail NVARCHAR(150),
                            @SmtpUsername NVARCHAR(150),
                            @SmtpPassword NVARCHAR(300)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanHost NVARCHAR(150) = LTRIM(RTRIM(ISNULL(@SmtpHost, N'')));
                            DECLARE @CleanSenderName NVARCHAR(150) = CASE WHEN LTRIM(RTRIM(ISNULL(@SmtpSenderName, N''))) = N'' THEN N'TestMVC Store Manager' ELSE LTRIM(RTRIM(@SmtpSenderName)) END;
                            DECLARE @CleanSenderEmail NVARCHAR(150) = LTRIM(RTRIM(ISNULL(@SmtpSenderEmail, N'')));
                            DECLARE @CleanUser NVARCHAR(150) = LTRIM(RTRIM(ISNULL(@SmtpUsername, N'')));
                            IF @CleanSenderEmail = N'' AND CHARINDEX(N'@', @CleanUser) > 0
                                SET @CleanSenderEmail = @CleanUser;

                            DECLARE @ValidPort INT = CASE WHEN ISNULL(@SmtpPort, 587) <= 0 OR @SmtpPort > 65535 THEN 587 ELSE @SmtpPort END;
                            DECLARE @CleanPass NVARCHAR(300) = LTRIM(RTRIM(ISNULL(@SmtpPassword, N'')));

                            UPDATE dbo.Users
                            SET SmtpHost = @CleanHost,
                                SmtpPort = @ValidPort,
                                SmtpEnableSsl = ISNULL(@SmtpEnableSsl, 1),
                                SmtpSenderName = @CleanSenderName,
                                SmtpSenderEmail = @CleanSenderEmail,
                                SmtpUsername = @CleanUser,
                                SmtpPassword = CASE WHEN @CleanPass <> N'' THEN @CleanPass ELSE SmtpPassword END
                            WHERE UserId = @UserId AND ISNULL(IsDelete, 0) = 0;

                            SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success,
                                   CASE WHEN @@ROWCOUNT > 0 THEN N'SMTP email settings saved successfully.' ELSE N'Account not found.' END AS Message,
                                   CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @UserId AND ISNULL(SmtpPassword, N'') <> N'') THEN 1 ELSE 0 END AS BIT) AS HasSmtpPassword;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SavePasswordResetOtp
                            @Email NVARCHAR(150),
                            @OtpHash NVARCHAR(128),
                            @ExpiresAtUtc DATETIME2
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@Email, N''))));
                            DECLARE @TargetUserId INT;

                            SELECT TOP 1 @TargetUserId = UserId
                            FROM dbo.Users
                            WHERE LOWER(LTRIM(RTRIM(ISNULL(Email, N'')))) = @CleanEmail
                              AND ISNULL(IsDelete, 0) = 0
                            ORDER BY UserId DESC;

                            IF @TargetUserId IS NULL OR @TargetUserId <= 0
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success,
                                       N'No active account is registered with that email address.' AS Message,
                                       0 AS UserId,
                                       @CleanEmail AS Email;
                                RETURN;
                            END

                            UPDATE dbo.Users
                            SET PasswordResetOtpHash = @OtpHash,
                                PasswordResetOtpExpiresAt = @ExpiresAtUtc,
                                PasswordResetOtpAttempts = 0
                            WHERE UserId = @TargetUserId;

                            SELECT CAST(1 AS BIT) AS Success,
                                   N'Password reset OTP generated.' AS Message,
                                   @TargetUserId AS UserId,
                                   @CleanEmail AS Email;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_ClearFailedPasswordResetOtp
                            @Email NVARCHAR(150)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@Email, N''))));
                            UPDATE dbo.Users
                            SET PasswordResetOtpHash = NULL,
                                PasswordResetOtpExpiresAt = NULL,
                                PasswordResetOtpAttempts = 0
                            WHERE LOWER(LTRIM(RTRIM(ISNULL(Email, N'')))) = @CleanEmail
                              AND ISNULL(IsDelete, 0) = 0;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_VerifyPasswordResetOtp
                            @Email NVARCHAR(150),
                            @OtpHash NVARCHAR(128)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanEmail NVARCHAR(150) = LOWER(LTRIM(RTRIM(ISNULL(@Email, N''))));
                            DECLARE @UserId INT, @StoredHash NVARCHAR(128), @ExpiresAt DATETIME2, @Attempts INT, @CurrentPassword NVARCHAR(255);

                            SELECT TOP 1
                                   @UserId = UserId,
                                   @StoredHash = PasswordResetOtpHash,
                                   @ExpiresAt = PasswordResetOtpExpiresAt,
                                   @Attempts = ISNULL(PasswordResetOtpAttempts, 0),
                                   @CurrentPassword = UserPassword
                            FROM dbo.Users
                            WHERE LOWER(LTRIM(RTRIM(ISNULL(Email, N'')))) = @CleanEmail
                              AND ISNULL(IsDelete, 0) = 0
                            ORDER BY UserId DESC;

                            IF @UserId IS NULL OR @StoredHash IS NULL OR @ExpiresAt IS NULL
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success,
                                       N'No active password reset OTP found. Please request a reset code first.' AS Message,
                                       0 AS UserId,
                                       N'' AS CurrentPasswordHash;
                                RETURN;
                            END

                            IF @Attempts >= 5
                            BEGIN
                                UPDATE dbo.Users
                                SET PasswordResetOtpHash = NULL, PasswordResetOtpExpiresAt = NULL, PasswordResetOtpAttempts = 0
                                WHERE UserId = @UserId;

                                SELECT CAST(0 AS BIT) AS Success,
                                       N'Maximum OTP attempts reached. Please request a new reset OTP.' AS Message,
                                       0 AS UserId,
                                       N'' AS CurrentPasswordHash;
                                RETURN;
                            END

                            IF SYSUTCDATETIME() > @ExpiresAt
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success,
                                       N'Your reset OTP has expired. Please request a new code.' AS Message,
                                       0 AS UserId,
                                       N'' AS CurrentPasswordHash;
                                RETURN;
                            END

                            IF @StoredHash <> @OtpHash
                            BEGIN
                                UPDATE dbo.Users
                                SET PasswordResetOtpAttempts = ISNULL(PasswordResetOtpAttempts, 0) + 1
                                WHERE UserId = @UserId;

                                SELECT CAST(0 AS BIT) AS Success,
                                       N'Invalid reset OTP code. Please check your email and try again.' AS Message,
                                       0 AS UserId,
                                       N'' AS CurrentPasswordHash;
                                RETURN;
                            END

                            SELECT CAST(1 AS BIT) AS Success,
                                   N'OTP verified.' AS Message,
                                   @UserId AS UserId,
                                   ISNULL(@CurrentPassword, N'') AS CurrentPasswordHash;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_CompletePasswordReset
                            @UserId INT,
                            @OtpHash NVARCHAR(128),
                            @NewPasswordHash NVARCHAR(255)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            UPDATE dbo.Users
                            SET UserPassword = @NewPasswordHash,
                                PasswordResetOtpHash = NULL,
                                PasswordResetOtpExpiresAt = NULL,
                                PasswordResetOtpAttempts = 0
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0
                              AND PasswordResetOtpHash = @OtpHash
                              AND PasswordResetOtpExpiresAt >= SYSUTCDATETIME();

                            SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success,
                                   CASE WHEN @@ROWCOUNT > 0 THEN N'Your password has been reset successfully. You can now sign in with your new password.' ELSE N'OTP expired or already used. Please request a new reset code.' END AS Message;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_UpdateStorePreferences
                            @UserId INT,
                            @StoreName NVARCHAR(150),
                            @StorePhone NVARCHAR(40),
                            @StoreAddress NVARCHAR(300),
                            @StoreGSTIN NVARCHAR(50),
                            @DefaultWarrantyDays INT,
                            @CompactMode BIT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CleanName NVARCHAR(150) = CASE WHEN LTRIM(RTRIM(ISNULL(@StoreName, N''))) = N'' THEN N'SmartCell Mobile Store' ELSE LTRIM(RTRIM(@StoreName)) END;
                            DECLARE @CleanPhone NVARCHAR(40) = LTRIM(RTRIM(ISNULL(@StorePhone, N'+91 98765 43210')));
                            DECLARE @CleanAddr NVARCHAR(300) = LTRIM(RTRIM(ISNULL(@StoreAddress, N'Cell City Plaza, Ground Floor, Station Road')));
                            DECLARE @CleanGstin NVARCHAR(50) = LTRIM(RTRIM(ISNULL(@StoreGSTIN, N'')));
                            DECLARE @Days INT = CASE WHEN ISNULL(@DefaultWarrantyDays, 365) < 0 THEN 0 WHEN @DefaultWarrantyDays > 3650 THEN 3650 ELSE ISNULL(@DefaultWarrantyDays, 365) END;

                            UPDATE dbo.Users
                            SET StoreName = @CleanName,
                                StorePhone = @CleanPhone,
                                StoreAddress = @CleanAddr,
                                StoreGSTIN = @CleanGstin,
                                DefaultWarrantyDays = @Days,
                                CompactMode = ISNULL(@CompactMode, 0)
                            WHERE UserId = @UserId
                              AND ISNULL(IsDelete, 0) = 0;

                            SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success,
                                   CASE WHEN @@ROWCOUNT > 0 THEN N'Store preferences saved successfully.' ELSE N'Account not found.' END AS Message;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 4. Ensure Brand.UserId
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Brand')
                           AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'UserId')
                        BEGIN
                            ALTER TABLE dbo.Brand ADD UserId INT NULL;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // Backfill Brand.UserId
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'UserId')
                        BEGIN
                            EXEC('UPDATE dbo.Brand SET UserId = 1 WHERE UserId IS NULL;');
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 5. Ensure Category.UserId
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Category')
                           AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'UserId')
                        BEGIN
                            ALTER TABLE dbo.Category ADD UserId INT NULL;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // Backfill Category.UserId
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'UserId')
                        BEGIN
                            EXEC('UPDATE dbo.Category SET UserId = 1 WHERE UserId IS NULL;');
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 6. Ensure Product.UserId
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Product')
                           AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'UserId')
                        BEGIN
                            ALTER TABLE dbo.Product ADD UserId INT NULL;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // Backfill Product.UserId
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'UserId')
                        BEGIN
                            EXEC('UPDATE dbo.Product SET UserId = ISNULL(CreatedBY, 1) WHERE UserId IS NULL;');
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 7. Ensure ImageUrl columns exist and drop unused / duplicate columns safely
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Brand')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'ImageUrl')
                                ALTER TABLE dbo.Brand ADD ImageUrl NVARCHAR(500) NULL;
                            IF COL_LENGTH('dbo.Brand', 'Image') IS NOT NULL
                                EXEC('UPDATE dbo.Brand SET ImageUrl = [Image] WHERE (ImageUrl IS NULL OR LTRIM(RTRIM(ImageUrl)) = '''') AND [Image] IS NOT NULL;');
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Category')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'ImageUrl')
                                ALTER TABLE dbo.Category ADD ImageUrl NVARCHAR(500) NULL;
                            IF COL_LENGTH('dbo.Category', 'Image') IS NOT NULL
                                EXEC('UPDATE dbo.Category SET ImageUrl = [Image] WHERE (ImageUrl IS NULL OR LTRIM(RTRIM(ImageUrl)) = '''') AND [Image] IS NOT NULL;');
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Product')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'ImageUrl')
                                ALTER TABLE dbo.Product ADD ImageUrl NVARCHAR(500) NULL;
                            IF COL_LENGTH('dbo.Product', 'Image') IS NOT NULL
                                EXEC('UPDATE dbo.Product SET ImageUrl = [Image] WHERE (ImageUrl IS NULL OR LTRIM(RTRIM(ImageUrl)) = '''') AND [Image] IS NOT NULL;');
                            IF COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL
                                EXEC('UPDATE dbo.Product SET ImageUrl = ImagePath WHERE (ImageUrl IS NULL OR LTRIM(RTRIM(ImageUrl)) = '''') AND ImagePath IS NOT NULL;');
                        END;

                        DECLARE @DropCols TABLE (TableName SYSNAME, ColumnName SYSNAME);
                        INSERT INTO @DropCols (TableName, ColumnName) VALUES
                            ('Supplier', 'OpeningBalance'),
                            ('Supplier', 'CurrentBalance'),
                            ('Product', 'ModifiedBy'),
                            ('Product', 'ModifiedDate'),
                            ('Product', 'ProductModelId'),
                            ('Product', 'Size'),
                            ('Product', 'ImagePath'),
                            ('Product', 'Image'),
                            ('Brand', 'Image'),
                            ('Category', 'Image'),
                            ('SalesPayment', 'CreatedBy');

                        DECLARE @tbl SYSNAME, @col SYSNAME, @dfName SYSNAME, @sql NVARCHAR(MAX);
                        DECLARE drop_cur CURSOR LOCAL FAST_FORWARD FOR SELECT TableName, ColumnName FROM @DropCols;
                        OPEN drop_cur;
                        FETCH NEXT FROM drop_cur INTO @tbl, @col;
                        WHILE @@FETCH_STATUS = 0
                        BEGIN
                            IF COL_LENGTH('dbo.' + @tbl, @col) IS NOT NULL
                            BEGIN
                                SET @dfName = NULL;
                                SELECT @dfName = dc.name
                                FROM sys.default_constraints dc
                                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                                WHERE dc.parent_object_id = OBJECT_ID('dbo.' + @tbl) AND c.name = @col;

                                IF @dfName IS NOT NULL
                                BEGIN
                                    SET @sql = N'ALTER TABLE dbo.' + QUOTENAME(@tbl) + N' DROP CONSTRAINT ' + QUOTENAME(@dfName) + N';';
                                    EXEC sp_executesql @sql;
                                END

                                SET @sql = N'ALTER TABLE dbo.' + QUOTENAME(@tbl) + N' DROP COLUMN ' + QUOTENAME(@col) + N';';
                                EXEC sp_executesql @sql;
                            END
                            FETCH NEXT FROM drop_cur INTO @tbl, @col;
                        END
                        CLOSE drop_cur;
                        DEALLOCATE drop_cur;

                        IF OBJECT_ID('dbo.sp_UpdateSupplierBalance', 'P') IS NOT NULL
                            DROP PROCEDURE dbo.sp_UpdateSupplierBalance;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'DeviceUnit')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.DeviceUnit') AND name = 'CostPrice')
                                ALTER TABLE dbo.DeviceUnit ADD CostPrice DECIMAL(18,2) NULL;
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.DeviceUnit') AND name = 'Notes')
                                ALTER TABLE dbo.DeviceUnit ADD Notes NVARCHAR(500) NULL;
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Expense')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Expense') AND name = 'CreatedDate')
                                ALTER TABLE dbo.Expense ADD CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_Expense_CreatedDate DEFAULT SYSUTCDATETIME();
                        END;

                        -- 9. Multi-Tenant User Isolation: Ensure UserId columns exist across all entity tables
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Customer')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Customer') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.Customer ADD UserId INT NULL;
                                EXEC('UPDATE dbo.Customer SET UserId = 1 WHERE UserId IS NULL;');
                            END
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Supplier')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Supplier') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.Supplier ADD UserId INT NULL;
                                EXEC('UPDATE dbo.Supplier SET UserId = 1 WHERE UserId IS NULL;');
                            END
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Expense')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Expense') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.Expense ADD UserId INT NULL;
                            END
                            EXEC('UPDATE dbo.Expense SET UserId = ISNULL(CreatedBy, 1), CreatedBy = ISNULL(CreatedBy, 1) WHERE UserId IS NULL OR CreatedBy IS NULL;');
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Purchase')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Purchase') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.Purchase ADD UserId INT NULL;
                            END
                            EXEC('UPDATE dbo.Purchase SET UserId = ISNULL(CreatedBy, 1), CreatedBy = ISNULL(CreatedBy, 1) WHERE UserId IS NULL OR CreatedBy IS NULL;');
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'SalesInvoice')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SalesInvoice') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.SalesInvoice ADD UserId INT NULL;
                            END
                            EXEC('UPDATE dbo.SalesInvoice SET UserId = ISNULL(CreatedBy, 1), CreatedBy = ISNULL(CreatedBy, 1) WHERE UserId IS NULL OR CreatedBy IS NULL;');
                        END;

                        -- 10. Multi-Tenant User Isolation for PaymentMethod
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'PaymentMethod')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.PaymentMethod') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.PaymentMethod ADD UserId INT NULL;
                            END;
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.PaymentMethod') AND name = 'IsDelete')
                            BEGIN
                                ALTER TABLE dbo.PaymentMethod ADD IsDelete BIT NOT NULL CONSTRAINT DF_PaymentMethod_IsDelete DEFAULT 0;
                            END;

                            -- Assign existing legacy rows to primary user (UserId = 1) so existing records remain intact
                            EXEC('UPDATE dbo.PaymentMethod SET UserId = 1 WHERE UserId IS NULL;');

                            -- Seed independent default payment modes once for any active user without PaymentMethod records
                            EXEC('
                                DECLARE @SeedUserId INT;
                                DECLARE user_cursor CURSOR LOCAL FAST_FORWARD FOR
                                    SELECT UserId FROM dbo.Users WHERE IsDelete = 0;
                                OPEN user_cursor;
                                FETCH NEXT FROM user_cursor INTO @SeedUserId;
                                WHILE @@FETCH_STATUS = 0
                                BEGIN
                                    IF NOT EXISTS (SELECT 1 FROM dbo.PaymentMethod WHERE UserId = @SeedUserId)
                                    BEGIN
                                        INSERT INTO dbo.PaymentMethod (MethodName, IsActive, IsDelete, UserId)
                                        VALUES
                                            (N''Cash'', 1, 0, @SeedUserId),
                                            (N''UPI'', 1, 0, @SeedUserId),
                                            (N''Google Pay'', 1, 0, @SeedUserId),
                                            (N''PhonePe'', 1, 0, @SeedUserId),
                                            (N''Paytm'', 1, 0, @SeedUserId),
                                            (N''Credit/Debit Card'', 1, 0, @SeedUserId),
                                            (N''Bank Transfer'', 1, 0, @SeedUserId),
                                            (N''Customer Credit'', 1, 0, @SeedUserId);
                                    END;
                                    FETCH NEXT FROM user_cursor INTO @SeedUserId;
                                END;
                                CLOSE user_cursor;
                                DEALLOCATE user_cursor;
                            ');
                        END;

                        -- 11. Multi-Tenant User Isolation for ExpenseCategory
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ExpenseCategory')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ExpenseCategory') AND name = 'UserId')
                            BEGIN
                                ALTER TABLE dbo.ExpenseCategory ADD UserId INT NULL;
                            END;
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ExpenseCategory') AND name = 'IsDelete')
                            BEGIN
                                ALTER TABLE dbo.ExpenseCategory ADD IsDelete BIT NOT NULL CONSTRAINT DF_ExpenseCategory_IsDelete DEFAULT 0;
                            END;

                            -- Assign existing legacy rows to primary user (UserId = 1) so existing records remain intact
                            EXEC('UPDATE dbo.ExpenseCategory SET UserId = 1 WHERE UserId IS NULL;');

                            -- Seed independent default expense categories once for any active user without ExpenseCategory records
                            EXEC('
                                DECLARE @SeedCatUserId INT;
                                DECLARE cat_user_cursor CURSOR LOCAL FAST_FORWARD FOR
                                    SELECT UserId FROM dbo.Users WHERE IsDelete = 0;
                                OPEN cat_user_cursor;
                                FETCH NEXT FROM cat_user_cursor INTO @SeedCatUserId;
                                WHILE @@FETCH_STATUS = 0
                                BEGIN
                                    IF NOT EXISTS (SELECT 1 FROM dbo.ExpenseCategory WHERE UserId = @SeedCatUserId)
                                    BEGIN
                                        INSERT INTO dbo.ExpenseCategory (CategoryName, IsActive, IsDelete, UserId)
                                        VALUES
                                            (N''Shop Rent'', 1, 0, @SeedCatUserId),
                                            (N''Electricity Bill'', 1, 0, @SeedCatUserId),
                                            (N''Staff Salary'', 1, 0, @SeedCatUserId),
                                            (N''Internet & Telephony'', 1, 0, @SeedCatUserId),
                                            (N''Transportation & Courier'', 1, 0, @SeedCatUserId),
                                            (N''Packaging & Bags'', 1, 0, @SeedCatUserId),
                                            (N''Office Supplies & Tea'', 1, 0, @SeedCatUserId),
                                            (N''Equipment Maintenance'', 1, 0, @SeedCatUserId),
                                            (N''Other'', 1, 0, @SeedCatUserId);
                                    END;
                                    FETCH NEXT FROM cat_user_cursor INTO @SeedCatUserId;
                                END;
                                CLOSE cat_user_cursor;
                                DEALLOCATE cat_user_cursor;
                            ');

                            -- Remap existing expenses owned by other users to their own matching ExpenseCategoryId
                            IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Expense')
                            BEGIN
                                EXEC('
                                    UPDATE e
                                    SET e.ExpenseCategoryId = userCat.ExpenseCategoryId
                                    FROM dbo.Expense e
                                    JOIN dbo.ExpenseCategory legacyCat ON e.ExpenseCategoryId = legacyCat.ExpenseCategoryId
                                    JOIN dbo.ExpenseCategory userCat
                                      ON LOWER(LTRIM(RTRIM(userCat.CategoryName))) = LOWER(LTRIM(RTRIM(legacyCat.CategoryName)))
                                     AND userCat.UserId = ISNULL(e.UserId, ISNULL(e.CreatedBy, 1))
                                     AND ISNULL(userCat.IsDelete, 0) = 0
                                    WHERE ISNULL(legacyCat.UserId, 1) <> ISNULL(e.UserId, ISNULL(e.CreatedBy, 1));
                                ');
                            END;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 12. Ensure ExpenseCategory & PaymentMethod Stored Procedures (User Isolation, Status Toggle, Reactivation)
                    using (var cmd = new SqlCommand("SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_EnsureUserExpenseCategories
                            @UserId INT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @UserId <= 0 RETURN;

                            IF NOT EXISTS (SELECT 1 FROM dbo.ExpenseCategory WHERE UserId = @UserId)
                            BEGIN
                                INSERT INTO dbo.ExpenseCategory (CategoryName, IsActive, IsDelete, UserId)
                                VALUES
                                    (N'Shop Rent', 1, 0, @UserId),
                                    (N'Electricity Bill', 1, 0, @UserId),
                                    (N'Staff Salary', 1, 0, @UserId),
                                    (N'Internet & Telephony', 1, 0, @UserId),
                                    (N'Transportation & Courier', 1, 0, @UserId),
                                    (N'Packaging & Bags', 1, 0, @UserId),
                                    (N'Office Supplies & Tea', 1, 0, @UserId),
                                    (N'Equipment Maintenance', 1, 0, @UserId),
                                    (N'Other', 1, 0, @UserId);
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetExpenseCategories
                            @UserId INT = 1,
                            @IncludeInactive BIT = 0
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @EffectiveUserId INT = ISNULL(@UserId, 1);
                            EXEC dbo.sp_EnsureUserExpenseCategories @UserId = @EffectiveUserId;

                            SELECT ExpenseCategoryId, CategoryName, IsActive, UserId
                            FROM dbo.ExpenseCategory
                            WHERE ISNULL(IsDelete, 0) = 0
                              AND ISNULL(UserId, 1) = @EffectiveUserId
                              AND (@IncludeInactive = 1 OR IsActive = 1)
                            ORDER BY CategoryName ASC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetExpenseCategoryById
                            @ExpenseCategoryId INT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT ExpenseCategoryId, CategoryName, IsActive, UserId
                            FROM dbo.ExpenseCategory
                            WHERE ExpenseCategoryId = @ExpenseCategoryId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveExpenseCategory
                            @ExpenseCategoryId INT = 0,
                            @CategoryName NVARCHAR(100),
                            @IsActive BIT = 1,
                            @UserId INT = 1,
                            @NewId INT OUTPUT,
                            @Success BIT OUTPUT,
                            @Message NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @NewId = @ExpenseCategoryId;
                            SET @Success = 0;
                            SET @Message = '';

                            DECLARE @TrimmedName NVARCHAR(100) = LTRIM(RTRIM(ISNULL(@CategoryName, N'')));
                            IF LEN(@TrimmedName) = 0
                            BEGIN
                                SET @Message = 'Category Name is required.';
                                RETURN;
                            END

                            DECLARE @OwnerUserId INT = ISNULL(@UserId, 1);

                            IF @ExpenseCategoryId <= 0
                            BEGIN
                                DECLARE @ExistingId INT = NULL;
                                DECLARE @ExistingActive BIT = 0;
                                DECLARE @ExistingDeleted BIT = 0;

                                SELECT TOP 1
                                    @ExistingId = ExpenseCategoryId,
                                    @ExistingActive = IsActive,
                                    @ExistingDeleted = ISNULL(IsDelete, 0)
                                FROM dbo.ExpenseCategory
                                WHERE LOWER(LTRIM(RTRIM(CategoryName))) = LOWER(@TrimmedName)
                                  AND ISNULL(UserId, 1) = @OwnerUserId
                                ORDER BY ISNULL(IsDelete, 0) ASC, IsActive DESC, ExpenseCategoryId DESC;

                                IF @ExistingId IS NOT NULL
                                BEGIN
                                    IF @ExistingDeleted = 0 AND @ExistingActive = 1
                                    BEGIN
                                        SET @Message = 'Expense category ''' + @TrimmedName + ''' already exists.';
                                        RETURN;
                                    END

                                    UPDATE dbo.ExpenseCategory
                                    SET CategoryName = @TrimmedName,
                                        IsActive = 1,
                                        IsDelete = 0
                                    WHERE ExpenseCategoryId = @ExistingId
                                      AND ISNULL(UserId, 1) = @OwnerUserId;

                                    SET @NewId = @ExistingId;
                                    SET @Success = 1;
                                    SET @Message = 'Expense category reactivated successfully.';
                                    RETURN;
                                END

                                INSERT INTO dbo.ExpenseCategory (CategoryName, IsActive, IsDelete, UserId)
                                VALUES (@TrimmedName, @IsActive, 0, @OwnerUserId);

                                SET @NewId = CAST(SCOPE_IDENTITY() AS INT);
                                IF @NewId > 0
                                BEGIN
                                    SET @Success = 1;
                                    SET @Message = 'Expense category added successfully.';
                                END
                                ELSE
                                BEGIN
                                    SET @Message = 'Unable to add expense category.';
                                END
                            END
                            ELSE
                            BEGIN
                                IF NOT EXISTS (
                                    SELECT 1 FROM dbo.ExpenseCategory
                                    WHERE ExpenseCategoryId = @ExpenseCategoryId
                                      AND ISNULL(IsDelete, 0) = 0
                                      AND ISNULL(UserId, 1) = @OwnerUserId
                                )
                                BEGIN
                                    SET @Message = 'Expense category not found.';
                                    RETURN;
                                END

                                IF EXISTS (
                                    SELECT 1 FROM dbo.ExpenseCategory
                                    WHERE LOWER(LTRIM(RTRIM(CategoryName))) = LOWER(@TrimmedName)
                                      AND ISNULL(IsDelete, 0) = 0
                                      AND ISNULL(UserId, 1) = @OwnerUserId
                                      AND ExpenseCategoryId <> @ExpenseCategoryId
                                )
                                BEGIN
                                    SET @Message = 'Expense category ''' + @TrimmedName + ''' already exists.';
                                    RETURN;
                                END

                                UPDATE dbo.ExpenseCategory
                                SET CategoryName = @TrimmedName,
                                    IsActive = @IsActive
                                WHERE ExpenseCategoryId = @ExpenseCategoryId
                                  AND ISNULL(UserId, 1) = @OwnerUserId
                                  AND ISNULL(IsDelete, 0) = 0;

                                IF @@ROWCOUNT > 0
                                BEGIN
                                    SET @Success = 1;
                                    SET @Message = 'Expense category updated successfully.';
                                END
                                ELSE
                                BEGIN
                                    SET @Message = 'Expense category not found.';
                                END
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_ToggleExpenseCategoryStatus
                            @ExpenseCategoryId INT,
                            @UserId INT = NULL,
                            @Success BIT OUTPUT,
                            @NewStatus BIT OUTPUT,
                            @Message NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;
                            SET @NewStatus = 0;
                            SET @Message = '';

                            DECLARE @CurrentActive BIT = NULL;
                            SELECT @CurrentActive = IsActive
                            FROM dbo.ExpenseCategory
                            WHERE ExpenseCategoryId = @ExpenseCategoryId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

                            IF @CurrentActive IS NULL
                            BEGIN
                                SET @Message = 'Expense category not found.';
                                RETURN;
                            END

                            SET @NewStatus = CASE WHEN @CurrentActive = 1 THEN 0 ELSE 1 END;

                            UPDATE dbo.ExpenseCategory
                            SET IsActive = @NewStatus
                            WHERE ExpenseCategoryId = @ExpenseCategoryId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

                            IF @@ROWCOUNT > 0
                            BEGIN
                                SET @Success = 1;
                                SET @Message = CASE WHEN @NewStatus = 1
                                    THEN 'Expense category activated successfully.'
                                    ELSE 'Expense category deactivated successfully.' END;
                            END
                            ELSE
                            BEGIN
                                SET @Message = 'Unable to update expense category status.';
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_DeleteExpenseCategory
                            @ExpenseCategoryId INT,
                            @UserId INT = NULL,
                            @Success BIT OUTPUT,
                            @Message NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;
                            SET @Message = '';

                            DECLARE @OwnerUserId INT;
                            SELECT @OwnerUserId = ISNULL(UserId, 1)
                            FROM dbo.ExpenseCategory
                            WHERE ExpenseCategoryId = @ExpenseCategoryId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

                            IF @OwnerUserId IS NULL
                            BEGIN
                                SET @Message = 'Expense category not found.';
                                RETURN;
                            END

                            DECLARE @UsedCount INT = 0;
                            SELECT @UsedCount = COUNT(1) FROM dbo.Expense WHERE ExpenseCategoryId = @ExpenseCategoryId;
                            IF @UsedCount > 0
                            BEGIN
                                SET @Message = 'Cannot delete this expense category because it is used by ' + CAST(@UsedCount AS NVARCHAR(20)) + ' existing expense record(s).';
                                RETURN;
                            END

                            DELETE FROM dbo.ExpenseCategory
                            WHERE ExpenseCategoryId = @ExpenseCategoryId
                              AND ISNULL(UserId, 1) = @OwnerUserId;

                            IF @@ROWCOUNT > 0
                            BEGIN
                                SET @Success = 1;
                                SET @Message = 'Expense category deleted successfully.';
                            END
                            ELSE
                            BEGIN
                                SET @Message = 'Unable to delete expense category.';
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetPaymentMethods
                            @UserId INT = 1,
                            @IncludeInactive BIT = 0
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @EffectiveUserId INT = ISNULL(@UserId, 1);
                            EXEC dbo.sp_EnsureUserPaymentMethods @UserId = @EffectiveUserId;

                            SELECT PaymentMethodId, MethodName, IsActive, UserId
                            FROM dbo.PaymentMethod
                            WHERE ISNULL(IsDelete, 0) = 0
                              AND ISNULL(UserId, 1) = @EffectiveUserId
                              AND (@IncludeInactive = 1 OR IsActive = 1)
                            ORDER BY PaymentMethodId ASC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SavePaymentMethod
                            @PaymentMethodId INT = 0,
                            @MethodName NVARCHAR(100),
                            @IsActive BIT = 1,
                            @UserId INT = 1,
                            @NewId INT OUTPUT,
                            @Success BIT OUTPUT,
                            @Message NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @NewId = @PaymentMethodId;
                            SET @Success = 0;
                            SET @Message = '';

                            DECLARE @TrimmedName NVARCHAR(100) = LTRIM(RTRIM(ISNULL(@MethodName, N'')));
                            IF LEN(@TrimmedName) = 0
                            BEGIN
                                SET @Message = 'Payment Mode name is required.';
                                RETURN;
                            END

                            DECLARE @OwnerUserId INT = ISNULL(@UserId, 1);

                            IF @PaymentMethodId <= 0
                            BEGIN
                                DECLARE @ExistingId INT = NULL;
                                DECLARE @ExistingActive BIT = 0;
                                DECLARE @ExistingDeleted BIT = 0;

                                SELECT TOP 1
                                    @ExistingId = PaymentMethodId,
                                    @ExistingActive = IsActive,
                                    @ExistingDeleted = ISNULL(IsDelete, 0)
                                FROM dbo.PaymentMethod
                                WHERE LOWER(LTRIM(RTRIM(MethodName))) = LOWER(@TrimmedName)
                                  AND ISNULL(UserId, 1) = @OwnerUserId
                                ORDER BY ISNULL(IsDelete, 0) ASC, IsActive DESC, PaymentMethodId DESC;

                                IF @ExistingId IS NOT NULL
                                BEGIN
                                    IF @ExistingDeleted = 0 AND @ExistingActive = 1
                                    BEGIN
                                        SET @Message = 'Payment mode ''' + @TrimmedName + ''' already exists.';
                                        RETURN;
                                    END

                                    UPDATE dbo.PaymentMethod
                                    SET MethodName = @TrimmedName,
                                        IsActive = 1,
                                        IsDelete = 0
                                    WHERE PaymentMethodId = @ExistingId
                                      AND ISNULL(UserId, 1) = @OwnerUserId;

                                    SET @NewId = @ExistingId;
                                    SET @Success = 1;
                                    SET @Message = 'Payment mode reactivated successfully.';
                                    RETURN;
                                END

                                INSERT INTO dbo.PaymentMethod (MethodName, IsActive, IsDelete, UserId)
                                VALUES (@TrimmedName, @IsActive, 0, @OwnerUserId);

                                SET @NewId = CAST(SCOPE_IDENTITY() AS INT);
                                IF @NewId > 0
                                BEGIN
                                    SET @Success = 1;
                                    SET @Message = 'Payment mode added successfully.';
                                END
                                ELSE
                                BEGIN
                                    SET @Message = 'Unable to add payment mode.';
                                END
                            END
                            ELSE
                            BEGIN
                                IF NOT EXISTS (
                                    SELECT 1 FROM dbo.PaymentMethod
                                    WHERE PaymentMethodId = @PaymentMethodId
                                      AND ISNULL(IsDelete, 0) = 0
                                      AND ISNULL(UserId, 1) = @OwnerUserId
                                )
                                BEGIN
                                    SET @Message = 'Payment mode not found.';
                                    RETURN;
                                END

                                IF EXISTS (
                                    SELECT 1 FROM dbo.PaymentMethod
                                    WHERE LOWER(LTRIM(RTRIM(MethodName))) = LOWER(@TrimmedName)
                                      AND ISNULL(IsDelete, 0) = 0
                                      AND ISNULL(UserId, 1) = @OwnerUserId
                                      AND PaymentMethodId <> @PaymentMethodId
                                )
                                BEGIN
                                    SET @Message = 'Payment mode ''' + @TrimmedName + ''' already exists.';
                                    RETURN;
                                END

                                UPDATE dbo.PaymentMethod
                                SET MethodName = @TrimmedName,
                                    IsActive = @IsActive
                                WHERE PaymentMethodId = @PaymentMethodId
                                  AND ISNULL(UserId, 1) = @OwnerUserId
                                  AND ISNULL(IsDelete, 0) = 0;

                                IF @@ROWCOUNT > 0
                                BEGIN
                                    SET @Success = 1;
                                    SET @Message = 'Payment mode updated successfully.';
                                END
                                ELSE
                                BEGIN
                                    SET @Message = 'Payment mode not found.';
                                END
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_TogglePaymentMethodStatus
                            @PaymentMethodId INT,
                            @UserId INT = NULL,
                            @Success BIT OUTPUT,
                            @NewStatus BIT OUTPUT,
                            @Message NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;
                            SET @NewStatus = 0;
                            SET @Message = '';

                            DECLARE @CurrentActive BIT = NULL;
                            SELECT @CurrentActive = IsActive
                            FROM dbo.PaymentMethod
                            WHERE PaymentMethodId = @PaymentMethodId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

                            IF @CurrentActive IS NULL
                            BEGIN
                                SET @Message = 'Payment mode not found.';
                                RETURN;
                            END

                            SET @NewStatus = CASE WHEN @CurrentActive = 1 THEN 0 ELSE 1 END;

                            UPDATE dbo.PaymentMethod
                            SET IsActive = @NewStatus
                            WHERE PaymentMethodId = @PaymentMethodId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

                            IF @@ROWCOUNT > 0
                            BEGIN
                                SET @Success = 1;
                                SET @Message = CASE WHEN @NewStatus = 1
                                    THEN 'Payment mode activated successfully.'
                                    ELSE 'Payment mode deactivated successfully.' END;
                            END
                            ELSE
                            BEGIN
                                SET @Message = 'Unable to update payment mode status.';
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_DeletePaymentMethod
                            @PaymentMethodId INT,
                            @UserId INT = NULL,
                            @Success BIT OUTPUT,
                            @Message NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;
                            SET @Message = '';

                            DECLARE @OwnerUserId INT;
                            SELECT @OwnerUserId = ISNULL(UserId, 1)
                            FROM dbo.PaymentMethod
                            WHERE PaymentMethodId = @PaymentMethodId
                              AND ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

                            IF @OwnerUserId IS NULL
                            BEGIN
                                SET @Message = 'Payment mode not found.';
                                RETURN;
                            END

                            DECLARE @UsedCount INT = 0;
                            SELECT @UsedCount =
                                (SELECT COUNT(1) FROM dbo.Expense WHERE PaymentMethodId = @PaymentMethodId) +
                                (SELECT COUNT(1) FROM dbo.SalesPayment WHERE PaymentMethodId = @PaymentMethodId) +
                                (SELECT COUNT(1) FROM dbo.SalesReturnPayment WHERE PaymentMethodId = @PaymentMethodId) +
                                (SELECT COUNT(1) FROM dbo.PurchasePayment WHERE PaymentMethodId = @PaymentMethodId);

                            IF @UsedCount > 0
                            BEGIN
                                SET @Message = 'Cannot delete this payment mode because it is used by ' + CAST(@UsedCount AS NVARCHAR(20)) + ' existing record(s).';
                                RETURN;
                            END

                            DELETE FROM dbo.PaymentMethod
                            WHERE PaymentMethodId = @PaymentMethodId
                              AND ISNULL(UserId, 1) = @OwnerUserId;

                            IF @@ROWCOUNT > 0
                            BEGIN
                                SET @Success = 1;
                                SET @Message = 'Payment mode deleted successfully.';
                            END
                            ELSE
                            BEGIN
                                SET @Message = 'Unable to delete payment mode.';
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 13. Remove all Foreign Key constraints (manage relationships via SQL JOINs & SP/app logic)
                    using (var cmd = new SqlCommand(@"
                        DECLARE @dropFkSql NVARCHAR(MAX) = N'';
                        SELECT @dropFkSql += N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id))
                                          + N'.' + QUOTENAME(OBJECT_NAME(parent_object_id))
                                          + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';' + CHAR(13)
                        FROM sys.foreign_keys;

                        IF LEN(@dropFkSql) > 0
                        BEGIN
                            EXEC sp_executesql @dropFkSql;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 14. Ensure SP-level referential integrity & LEFT JOINs across all entity relationships
                    using (var cmd = new SqlCommand("SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_DeleteCustomer
                            @Id BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @RelatedCount INT = 0;
                            SELECT @RelatedCount =
                                (SELECT COUNT(1) FROM dbo.SalesInvoice WHERE CustomerId = @Id) +
                                (SELECT COUNT(1) FROM dbo.SalesReturn WHERE CustomerId = @Id) +
                                (SELECT COUNT(1) FROM dbo.WarrantyClaim WHERE CustomerId = @Id) +
                                (SELECT COUNT(1) FROM dbo.RepairJob WHERE CustomerId = @Id);

                            IF @RelatedCount > 0
                            BEGIN
                                UPDATE dbo.Customer
                                SET IsDelete = 1, IsActive = 0
                                WHERE CustomerId = @Id
                                  AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
                                SELECT CAST(@@ROWCOUNT AS INT) AS Result;
                            END
                            ELSE
                            BEGIN
                                DELETE FROM dbo.Customer
                                WHERE CustomerId = @Id
                                  AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
                                SELECT CAST(@@ROWCOUNT AS INT) AS Result;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_DeleteSupplier
                            @Id BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @PurchaseCount INT = 0;
                            SELECT @PurchaseCount = COUNT(1) FROM dbo.Purchase WHERE SupplierId = @Id;

                            IF @PurchaseCount > 0
                            BEGIN
                                UPDATE dbo.Supplier
                                SET IsDelete = 1, IsActive = 0
                                WHERE SupplierId = @Id
                                  AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
                                SELECT CAST(@@ROWCOUNT AS INT) AS Result;
                            END
                            ELSE
                            BEGIN
                                DELETE FROM dbo.Supplier
                                WHERE SupplierId = @Id
                                  AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
                                SELECT CAST(@@ROWCOUNT AS INT) AS Result;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SavePurchaseHeader
                            @SupplierId BIGINT,
                            @BranchId INT = 1,
                            @InvoiceNumber NVARCHAR(100),
                            @PurchaseDate DATETIME,
                            @SubTotal DECIMAL(18,2),
                            @Discount DECIMAL(18,2),
                            @TaxAmount DECIMAL(18,2),
                            @GrandTotal DECIMAL(18,2),
                            @PaidAmount DECIMAL(18,2),
                            @DueAmount DECIMAL(18,2),
                            @Status NVARCHAR(50) = 'Received',
                            @Notes NVARCHAR(MAX) = NULL,
                            @UserId INT = 1,
                            @PurchaseId BIGINT OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @SupplierId IS NULL OR @SupplierId <= 0
                               OR NOT EXISTS (SELECT 1 FROM dbo.Supplier WHERE SupplierId = @SupplierId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                RAISERROR('Selected supplier does not exist or has been deleted.', 16, 1);
                                RETURN;
                            END

                            INSERT INTO dbo.Purchase (
                                SupplierId, BranchId, InvoiceNumber, PurchaseDate,
                                SubTotal, Discount, TaxAmount, GrandTotal, PaidAmount, DueAmount, Status, Notes, UserId, CreatedBy, CreatedDate
                            )
                            VALUES (
                                @SupplierId, ISNULL(@BranchId, 1), @InvoiceNumber, @PurchaseDate,
                                @SubTotal, @Discount, @TaxAmount, @GrandTotal, @PaidAmount, @DueAmount, ISNULL(@Status, 'Received'), @Notes, @UserId, @UserId, GETDATE()
                            );

                            SET @PurchaseId = CAST(SCOPE_IDENTITY() AS BIGINT);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SavePurchaseItemAndStock
                            @PurchaseId BIGINT,
                            @ProductId INT,
                            @Quantity INT,
                            @UnitCost DECIMAL(18,2),
                            @Discount DECIMAL(18,2),
                            @TaxAmount DECIMAL(18,2),
                            @TotalAmount DECIMAL(18,2),
                            @PurchaseItemId BIGINT OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @PurchaseId IS NULL OR @PurchaseId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Purchase WHERE PurchaseId = @PurchaseId)
                            BEGIN
                                RAISERROR('Invalid purchase header reference.', 16, 1);
                                RETURN;
                            END

                            IF @ProductId IS NULL OR @ProductId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductId = @ProductId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                RAISERROR('Selected product does not exist or has been deleted.', 16, 1);
                                RETURN;
                            END

                            INSERT INTO dbo.PurchaseItem (PurchaseId, ProductId, Quantity, UnitCost, Discount, TaxAmount, TotalAmount)
                            VALUES (@PurchaseId, @ProductId, @Quantity, @UnitCost, @Discount, @TaxAmount, @TotalAmount);

                            SET @PurchaseItemId = CAST(SCOPE_IDENTITY() AS BIGINT);

                            IF EXISTS (SELECT 1 FROM dbo.StockBalance WHERE ProductId = @ProductId AND WarehouseId = 1)
                            BEGIN
                                UPDATE dbo.StockBalance
                                SET QuantityOnHand = QuantityOnHand + @Quantity
                                WHERE ProductId = @ProductId AND WarehouseId = 1;
                            END
                            ELSE
                            BEGIN
                                INSERT INTO dbo.StockBalance (ProductId, WarehouseId, QuantityOnHand, QuantityReserved, ReorderLevel)
                                VALUES (@ProductId, 1, @Quantity, 0, 5);
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveDeviceUnit
                            @ProductId INT,
                            @PurchaseItemId BIGINT,
                            @IMEI1 NVARCHAR(100),
                            @IMEI2 NVARCHAR(100) = NULL,
                            @CostPrice DECIMAL(18,2)
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @ProductId IS NULL OR @ProductId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductId = @ProductId)
                            BEGIN
                                RAISERROR('Invalid product reference for device unit.', 16, 1);
                                RETURN;
                            END

                            IF @PurchaseItemId IS NOT NULL AND @PurchaseItemId > 0
                               AND NOT EXISTS (SELECT 1 FROM dbo.PurchaseItem WHERE PurchaseItemId = @PurchaseItemId)
                            BEGIN
                                RAISERROR('Invalid purchase item reference for device unit.', 16, 1);
                                RETURN;
                            END

                            IF NOT EXISTS (SELECT 1 FROM dbo.DeviceUnit WHERE IMEI1 = @IMEI1)
                            BEGIN
                                INSERT INTO dbo.DeviceUnit (
                                    ProductId, PurchaseItemId, IMEI1, IMEI2,
                                    WarehouseId, CurrentStatus, CostPrice, WarrantyStartDate, CreatedDate
                                )
                                VALUES (
                                    @ProductId, @PurchaseItemId, @IMEI1, @IMEI2,
                                    1, 1, @CostPrice, GETDATE(), GETDATE()
                                );
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveSalesInvoiceHeader
                            @BranchId INT = 1,
                            @CustomerId BIGINT = NULL,
                            @InvoiceNumber NVARCHAR(100),
                            @SubTotal DECIMAL(18,2),
                            @Discount DECIMAL(18,2),
                            @TaxAmount DECIMAL(18,2),
                            @GrandTotal DECIMAL(18,2),
                            @PaidAmount DECIMAL(18,2),
                            @DueAmount DECIMAL(18,2),
                            @Status NVARCHAR(50) = 'Completed',
                            @Notes NVARCHAR(MAX) = NULL,
                            @UserId INT = 1,
                            @InvoiceId BIGINT OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @CustomerId IS NOT NULL AND @CustomerId > 0
                               AND NOT EXISTS (SELECT 1 FROM dbo.Customer WHERE CustomerId = @CustomerId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                RAISERROR('Selected customer does not exist or has been deleted.', 16, 1);
                                RETURN;
                            END

                            INSERT INTO dbo.SalesInvoice (
                                BranchId, CustomerId, InvoiceNumber, InvoiceDate,
                                SubTotal, Discount, TaxAmount, GrandTotal, PaidAmount, DueAmount, Status, Notes, CreatedDate,
                                UserId, CreatedBy
                            )
                            VALUES (
                                ISNULL(@BranchId, 1), @CustomerId, @InvoiceNumber, GETDATE(),
                                @SubTotal, @Discount, @TaxAmount, @GrandTotal, @PaidAmount, @DueAmount, ISNULL(@Status, 'Completed'), @Notes, GETDATE(),
                                @UserId, @UserId
                            );

                            SET @InvoiceId = CAST(SCOPE_IDENTITY() AS BIGINT);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveSalesInvoiceItem
                            @SalesInvoiceId BIGINT,
                            @ProductId INT,
                            @Quantity INT,
                            @UnitPrice DECIMAL(18,2),
                            @Discount DECIMAL(18,2),
                            @TaxAmount DECIMAL(18,2),
                            @TotalAmount DECIMAL(18,2),
                            @DeviceUnitId BIGINT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @SalesInvoiceId IS NULL OR @SalesInvoiceId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.SalesInvoice WHERE SalesInvoiceId = @SalesInvoiceId)
                            BEGIN
                                RAISERROR('Invalid sales invoice reference.', 16, 1);
                                RETURN;
                            END

                            IF @ProductId IS NULL OR @ProductId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductId = @ProductId)
                            BEGIN
                                RAISERROR('Invalid product reference in sales invoice item.', 16, 1);
                                RETURN;
                            END

                            IF @DeviceUnitId IS NOT NULL AND @DeviceUnitId > 0
                               AND NOT EXISTS (SELECT 1 FROM dbo.DeviceUnit WHERE DeviceUnitId = @DeviceUnitId)
                            BEGIN
                                RAISERROR('Selected device unit does not exist.', 16, 1);
                                RETURN;
                            END

                            INSERT INTO dbo.SalesInvoiceItem (SalesInvoiceId, ProductId, Quantity, UnitPrice, Discount, TaxAmount, TotalAmount)
                            VALUES (@SalesInvoiceId, @ProductId, @Quantity, @UnitPrice, @Discount, @TaxAmount, @TotalAmount);

                            DECLARE @ItemId BIGINT = CAST(SCOPE_IDENTITY() AS BIGINT);

                            UPDATE dbo.StockBalance
                            SET QuantityOnHand = CASE WHEN QuantityOnHand >= @Quantity THEN QuantityOnHand - @Quantity ELSE 0 END
                            WHERE ProductId = @ProductId AND WarehouseId = 1;

                            IF @DeviceUnitId IS NOT NULL AND @DeviceUnitId > 0
                            BEGIN
                                INSERT INTO dbo.SalesItemSerial (SalesInvoiceItemId, DeviceUnitId, IsReturned)
                                VALUES (@ItemId, @DeviceUnitId, 0);

                                UPDATE dbo.DeviceUnit
                                SET CurrentStatus = 3,
                                    WarrantyStartDate = GETDATE(),
                                    WarrantyEndDate = DATEADD(MONTH, ISNULL((SELECT NULLIF(WarrantyMonths, 0) FROM dbo.Product WHERE ProductId = @ProductId), 12), GETDATE())
                                WHERE DeviceUnitId = @DeviceUnitId;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_RecordSalesPayment
                            @SalesInvoiceId BIGINT,
                            @PaymentMethodId INT,
                            @Amount DECIMAL(18,2),
                            @TransactionReference NVARCHAR(100) = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @SalesInvoiceId IS NULL OR @SalesInvoiceId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.SalesInvoice WHERE SalesInvoiceId = @SalesInvoiceId)
                            BEGIN
                                RAISERROR('Invalid sales invoice reference for payment.', 16, 1);
                                RETURN;
                            END

                            IF @PaymentMethodId IS NULL OR @PaymentMethodId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.PaymentMethod WHERE PaymentMethodId = @PaymentMethodId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                RAISERROR('Invalid payment mode reference.', 16, 1);
                                RETURN;
                            END

                            INSERT INTO dbo.SalesPayment (SalesInvoiceId, PaymentMethodId, Amount, TransactionReference, PaymentDate)
                            VALUES (@SalesInvoiceId, @PaymentMethodId, @Amount, @TransactionReference, GETDATE());
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveExpense
                            @ExpenseId BIGINT = 0,
                            @ExpenseCategoryId INT,
                            @BranchId INT = 1,
                            @ExpenseDate DATETIME,
                            @Amount DECIMAL(18,2),
                            @Description NVARCHAR(500) = NULL,
                            @PaymentMethodId INT = NULL,
                            @UserId INT = 1
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @EffectiveUserId INT = ISNULL(@UserId, 1);
                            DECLARE @ResolvedPmId INT = ISNULL(@PaymentMethodId, 0);

                            IF @ExpenseCategoryId IS NULL OR @ExpenseCategoryId <= 0
                               OR NOT EXISTS (
                                   SELECT 1 FROM dbo.ExpenseCategory
                                   WHERE ExpenseCategoryId = @ExpenseCategoryId
                                     AND ISNULL(IsDelete, 0) = 0
                                     AND ISNULL(UserId, 1) = @EffectiveUserId
                               )
                            BEGIN
                                SELECT CAST(0 AS BIGINT) AS ExpenseId;
                                RETURN;
                            END

                            IF @ResolvedPmId > 0
                            BEGIN
                                IF NOT EXISTS (
                                    SELECT 1 FROM dbo.PaymentMethod
                                    WHERE PaymentMethodId = @ResolvedPmId
                                      AND ISNULL(IsDelete, 0) = 0
                                      AND ISNULL(UserId, 1) = @EffectiveUserId
                                )
                                BEGIN
                                    SELECT CAST(0 AS BIGINT) AS ExpenseId;
                                    RETURN;
                                END
                            END
                            ELSE
                            BEGIN
                                SELECT TOP 1 @ResolvedPmId = PaymentMethodId
                                FROM dbo.PaymentMethod
                                WHERE ISNULL(IsDelete, 0) = 0
                                  AND IsActive = 1
                                  AND ISNULL(UserId, 1) = @EffectiveUserId
                                ORDER BY PaymentMethodId ASC;

                                IF @ResolvedPmId <= 0
                                BEGIN
                                    SELECT CAST(0 AS BIGINT) AS ExpenseId;
                                    RETURN;
                                END
                            END

                            IF @ExpenseId <= 0
                            BEGIN
                                INSERT INTO dbo.Expense (ExpenseCategoryId, BranchId, ExpenseDate, Amount, Description, PaymentMethodId, UserId, CreatedBy, CreatedDate)
                                VALUES (@ExpenseCategoryId, ISNULL(@BranchId, 1), @ExpenseDate, @Amount, @Description, @ResolvedPmId, @EffectiveUserId, @EffectiveUserId, GETDATE());

                                SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS ExpenseId;
                            END
                            ELSE
                            BEGIN
                                UPDATE dbo.Expense
                                SET ExpenseCategoryId = @ExpenseCategoryId,
                                    ExpenseDate = @ExpenseDate,
                                    Amount = @Amount,
                                    Description = @Description,
                                    PaymentMethodId = @ResolvedPmId
                                WHERE ExpenseId = @ExpenseId
                                  AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

                                SELECT CASE WHEN @@ROWCOUNT > 0 THEN @ExpenseId ELSE CAST(0 AS BIGINT) END AS ExpenseId;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetSuppliers
                            @Search NVARCHAR(100) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                SupplierId,
                                SupplierName,
                                ContactPerson,
                                Phone,
                                Email,
                                GSTNumber,
                                Address,
                                IsActive,
                                UserId,
                                CreatedDate
                            FROM dbo.Supplier
                            WHERE ISNULL(IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
                              AND (@Search IS NULL
                                   OR SupplierName LIKE '%' + @Search + '%'
                                   OR Phone LIKE '%' + @Search + '%'
                                   OR ContactPerson LIKE '%' + @Search + '%'
                                   OR GSTNumber LIKE '%' + @Search + '%')
                            ORDER BY SupplierId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetSupplierById
                            @Id BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                SupplierId,
                                SupplierName,
                                ContactPerson,
                                Phone,
                                Email,
                                GSTNumber,
                                Address,
                                IsActive,
                                UserId,
                                CreatedDate
                            FROM dbo.Supplier
                            WHERE SupplierId = @Id
                              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
                              AND ISNULL(IsDelete, 0) = 0;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveSupplier
                            @SupplierId BIGINT = 0,
                            @SupplierName NVARCHAR(150),
                            @ContactPerson NVARCHAR(100) = NULL,
                            @Phone NVARCHAR(50),
                            @Email NVARCHAR(150) = NULL,
                            @GSTNumber NVARCHAR(50) = NULL,
                            @Address NVARCHAR(500) = NULL,
                            @IsActive BIT = 1,
                            @UserId INT = 1
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @SupplierId <= 0
                            BEGIN
                                INSERT INTO dbo.Supplier (SupplierName, ContactPerson, Phone, Email, GSTNumber, Address, IsActive, IsDelete, UserId, CreatedDate)
                                VALUES (@SupplierName, @ContactPerson, @Phone, @Email, @GSTNumber, @Address, @IsActive, 0, @UserId, GETDATE());
                                SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS SupplierId;
                            END
                            ELSE
                            BEGIN
                                UPDATE dbo.Supplier
                                SET SupplierName = @SupplierName,
                                    ContactPerson = @ContactPerson,
                                    Phone = @Phone,
                                    Email = @Email,
                                    GSTNumber = @GSTNumber,
                                    Address = @Address,
                                    IsActive = @IsActive
                                WHERE SupplierId = @SupplierId
                                  AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);
                                SELECT @SupplierId AS SupplierId;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetBrands
                            @SearchText NVARCHAR(100) = NULL,
                            @IsActive BIT = NULL,
                            @UserId INT = NULL,
                            @PageNo INT = 1,
                            @PageSize INT = 50
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @PageNo = CASE WHEN @PageNo > 0 THEN @PageNo ELSE 1 END;
                            SET @PageSize = CASE WHEN @PageSize > 0 THEN @PageSize ELSE 50 END;
                            DECLARE @Offset INT = (@PageNo - 1) * @PageSize;

                            SELECT COUNT(1) AS TotalRecords
                            FROM dbo.Brand b
                            WHERE ISNULL(b.IsDelete, 0) = 0
                              AND (@IsActive IS NULL OR ISNULL(b.IsActive, 1) = @IsActive)
                              AND (@UserId IS NULL OR ISNULL(b.UserId, 1) = @UserId)
                              AND (@SearchText IS NULL OR b.BrandName LIKE '%' + @SearchText + '%');

                            SELECT
                                b.BrandId,
                                b.BrandName,
                                b.ImageUrl,
                                ISNULL(b.IsActive, 1) AS IsActive,
                                b.UserId,
                                b.CreatedDate
                            FROM dbo.Brand b
                            WHERE ISNULL(b.IsDelete, 0) = 0
                              AND (@IsActive IS NULL OR ISNULL(b.IsActive, 1) = @IsActive)
                              AND (@UserId IS NULL OR ISNULL(b.UserId, 1) = @UserId)
                              AND (@SearchText IS NULL OR b.BrandName LIKE '%' + @SearchText + '%')
                            ORDER BY b.BrandId DESC
                            OFFSET @Offset ROWS
                            FETCH NEXT @PageSize ROWS ONLY;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetBrandById
                            @BrandId INT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                b.BrandId,
                                b.BrandName,
                                b.ImageUrl,
                                ISNULL(b.IsActive, 1) AS IsActive,
                                b.UserId,
                                b.CreatedDate
                            FROM dbo.Brand b
                            WHERE b.BrandId = @BrandId
                              AND ISNULL(b.IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(b.UserId, 1) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveBrand
                            @BrandId INT = 0,
                            @BrandName NVARCHAR(150),
                            @Image NVARCHAR(MAX) = NULL,
                            @IsActive BIT = 1,
                            @UserId INT = 1,
                            @Success BIT OUTPUT,
                            @ErrorMessage NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;
                            SET @ErrorMessage = '';
                            DECLARE @TrimmedName NVARCHAR(150) = LTRIM(RTRIM(@BrandName));

                            DECLARE @ExistingId INT = 0;
                            DECLARE @ExistingDeleted BIT = 0;

                            SELECT TOP 1 @ExistingId = BrandId, @ExistingDeleted = ISNULL(IsDelete, 0)
                            FROM dbo.Brand
                            WHERE LOWER(LTRIM(RTRIM(BrandName))) = LOWER(@TrimmedName)
                              AND (@BrandId = 0 OR BrandId != @BrandId);

                            IF @BrandId <= 0
                            BEGIN
                                IF @ExistingId > 0
                                BEGIN
                                    IF @ExistingDeleted = 1
                                    BEGIN
                                        UPDATE dbo.Brand
                                        SET BrandName = @TrimmedName,
                                            ImageUrl = COALESCE(@Image, ImageUrl),
                                            IsActive = @IsActive,
                                            IsDelete = 0,
                                            UserId = @UserId,
                                            CreatedDate = GETDATE()
                                        WHERE BrandId = @ExistingId;

                                        SET @Success = 1;
                                    END
                                    ELSE
                                    BEGIN
                                        SET @Success = 0;
                                        SET @ErrorMessage = 'A brand with the name ''' + @TrimmedName + ''' already exists.';
                                        RETURN;
                                    END
                                END
                                ELSE
                                BEGIN
                                    INSERT INTO dbo.Brand (BrandName, ImageUrl, IsActive, IsDelete, UserId, CreatedDate)
                                    VALUES (@TrimmedName, @Image, @IsActive, 0, @UserId, GETDATE());

                                    SET @Success = 1;
                                END
                            END
                            ELSE
                            BEGIN
                                IF @ExistingId > 0 AND @ExistingDeleted = 0
                                BEGIN
                                    SET @Success = 0;
                                    SET @ErrorMessage = 'A brand with the name ''' + @TrimmedName + ''' already exists.';
                                    RETURN;
                                END

                                UPDATE dbo.Brand
                                SET BrandName = @TrimmedName,
                                    ImageUrl = COALESCE(@Image, ImageUrl),
                                    IsActive = @IsActive
                                WHERE BrandId = @BrandId
                                  AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

                                SET @Success = CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetCategories
                            @SearchText NVARCHAR(100) = NULL,
                            @IsActive BIT = NULL,
                            @UserId INT = NULL,
                            @PageNo INT = 1,
                            @PageSize INT = 50
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @PageNo = CASE WHEN @PageNo > 0 THEN @PageNo ELSE 1 END;
                            SET @PageSize = CASE WHEN @PageSize > 0 THEN @PageSize ELSE 50 END;
                            DECLARE @Offset INT = (@PageNo - 1) * @PageSize;

                            SELECT COUNT(1) AS TotalRecords
                            FROM dbo.Category c
                            WHERE ISNULL(c.IsDelete, 0) = 0
                              AND (@IsActive IS NULL OR ISNULL(c.IsActive, 1) = @IsActive)
                              AND (@UserId IS NULL OR ISNULL(c.UserId, 1) = @UserId)
                              AND (@SearchText IS NULL OR c.CategoryName LIKE '%' + @SearchText + '%');

                            SELECT
                                c.CategoryId,
                                c.CategoryName,
                                c.ImageUrl,
                                ISNULL(c.IsActive, 1) AS IsActive,
                                c.UserId,
                                c.CreatedDate
                            FROM dbo.Category c
                            WHERE ISNULL(c.IsDelete, 0) = 0
                              AND (@IsActive IS NULL OR ISNULL(c.IsActive, 1) = @IsActive)
                              AND (@UserId IS NULL OR ISNULL(c.UserId, 1) = @UserId)
                              AND (@SearchText IS NULL OR c.CategoryName LIKE '%' + @SearchText + '%')
                            ORDER BY c.CategoryId DESC
                            OFFSET @Offset ROWS
                            FETCH NEXT @PageSize ROWS ONLY;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetCategoryById
                            @CategoryId INT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                c.CategoryId,
                                c.CategoryName,
                                c.ImageUrl,
                                ISNULL(c.IsActive, 1) AS IsActive,
                                c.UserId,
                                c.CreatedDate
                            FROM dbo.Category c
                            WHERE c.CategoryId = @CategoryId
                              AND ISNULL(c.IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(c.UserId, 1) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveCategory
                            @CategoryId INT = 0,
                            @CategoryName NVARCHAR(150),
                            @Image NVARCHAR(MAX) = NULL,
                            @IsActive BIT = 1,
                            @UserId INT = 1,
                            @Success BIT OUTPUT,
                            @ErrorMessage NVARCHAR(250) OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;
                            SET @ErrorMessage = '';
                            DECLARE @TrimmedName NVARCHAR(150) = LTRIM(RTRIM(@CategoryName));

                            DECLARE @ExistingId INT = 0;
                            DECLARE @ExistingDeleted BIT = 0;

                            SELECT TOP 1 @ExistingId = CategoryId, @ExistingDeleted = ISNULL(IsDelete, 0)
                            FROM dbo.Category
                            WHERE LOWER(LTRIM(RTRIM(CategoryName))) = LOWER(@TrimmedName)
                              AND (@CategoryId = 0 OR CategoryId != @CategoryId);

                            IF @CategoryId <= 0
                            BEGIN
                                IF @ExistingId > 0
                                BEGIN
                                    IF @ExistingDeleted = 1
                                    BEGIN
                                        UPDATE dbo.Category
                                        SET CategoryName = @TrimmedName,
                                            ImageUrl = COALESCE(@Image, ImageUrl),
                                            IsActive = @IsActive,
                                            IsDelete = 0,
                                            UserId = @UserId,
                                            CreatedDate = GETDATE()
                                        WHERE CategoryId = @ExistingId;

                                        SET @Success = 1;
                                    END
                                    ELSE
                                    BEGIN
                                        SET @Success = 0;
                                        SET @ErrorMessage = 'A category with the name ''' + @TrimmedName + ''' already exists.';
                                        RETURN;
                                    END
                                END
                                ELSE
                                BEGIN
                                    INSERT INTO dbo.Category (CategoryName, ImageUrl, IsActive, IsDelete, UserId, CreatedDate)
                                    VALUES (@TrimmedName, @Image, @IsActive, 0, @UserId, GETDATE());

                                    SET @Success = 1;
                                END
                            END
                            ELSE
                            BEGIN
                                IF @ExistingId > 0 AND @ExistingDeleted = 0
                                BEGIN
                                    SET @Success = 0;
                                    SET @ErrorMessage = 'A category with the name ''' + @TrimmedName + ''' already exists.';
                                    RETURN;
                                END

                                UPDATE dbo.Category
                                SET CategoryName = @TrimmedName,
                                    ImageUrl = COALESCE(@Image, ImageUrl),
                                    IsActive = @IsActive
                                WHERE CategoryId = @CategoryId
                                  AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

                                SET @Success = CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetProducts
                            @SearchText NVARCHAR(100) = NULL,
                            @BrandId INT = NULL,
                            @CategoryId INT = NULL,
                            @IsActive BIT = NULL,
                            @UserId INT = NULL,
                            @PageNo INT = 1,
                            @PageSize INT = 10
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @PageNo = CASE WHEN @PageNo > 0 THEN @PageNo ELSE 1 END;
                            SET @PageSize = CASE WHEN @PageSize > 0 THEN @PageSize ELSE 10 END;
                            DECLARE @Offset INT = (@PageNo - 1) * @PageSize;

                            SELECT COUNT(1) AS TotalRecords
                            FROM dbo.Product p
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            WHERE ISNULL(p.IsDelete, 0) = 0
                              AND (@BrandId IS NULL OR p.BrandId = @BrandId)
                              AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
                              AND (@IsActive IS NULL OR ISNULL(p.IsActive, 1) = @IsActive)
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId)
                              AND (
                                    @SearchText IS NULL
                                    OR p.[Name] LIKE '%' + @SearchText + '%'
                                    OR b.BrandName LIKE '%' + @SearchText + '%'
                                    OR c.CategoryName LIKE '%' + @SearchText + '%'
                                    OR p.SKU LIKE '%' + @SearchText + '%'
                                    OR p.Barcode LIKE '%' + @SearchText + '%'
                                    OR p.RAM LIKE '%' + @SearchText + '%'
                                    OR p.Storage LIKE '%' + @SearchText + '%'
                                    OR p.Color LIKE '%' + @SearchText + '%'
                              );

                            WITH PagedProducts AS (
                                SELECT
                                    p.ProductId,
                                    p.[Name],
                                    p.ImageUrl,
                                    p.Price,
                                    p.MRP,
                                    p.SellingPrice,
                                    p.RAM,
                                    p.Storage,
                                    p.Color,
                                    p.SKU,
                                    p.Barcode,
                                    ISNULL(p.WarrantyMonths, 12) AS WarrantyMonths,
                                    ISNULL(p.TrackIMEI, 0) AS TrackIMEI,
                                    p.BrandId,
                                    b.BrandName AS Brand,
                                    p.CategoryId,
                                    c.CategoryName AS Category,
                                    ISNULL(p.IsActive, 1) AS IsActive,
                                    ISNULL(p.UserId, p.CreatedBY) AS UserId,
                                    p.CreatedDate
                                FROM dbo.Product p
                                LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                                LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                                WHERE ISNULL(p.IsDelete, 0) = 0
                                  AND (@BrandId IS NULL OR p.BrandId = @BrandId)
                                  AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
                                  AND (@IsActive IS NULL OR ISNULL(p.IsActive, 1) = @IsActive)
                                  AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId)
                                  AND (
                                        @SearchText IS NULL
                                        OR p.[Name] LIKE '%' + @SearchText + '%'
                                        OR b.BrandName LIKE '%' + @SearchText + '%'
                                        OR c.CategoryName LIKE '%' + @SearchText + '%'
                                        OR p.SKU LIKE '%' + @SearchText + '%'
                                        OR p.Barcode LIKE '%' + @SearchText + '%'
                                        OR p.RAM LIKE '%' + @SearchText + '%'
                                        OR p.Storage LIKE '%' + @SearchText + '%'
                                        OR p.Color LIKE '%' + @SearchText + '%'
                                  )
                                ORDER BY p.ProductId DESC
                                OFFSET @Offset ROWS
                                FETCH NEXT @PageSize ROWS ONLY
                            )
                            SELECT
                                pp.ProductId,
                                pp.[Name],
                                pp.ImageUrl,
                                pp.Price,
                                pp.MRP,
                                pp.SellingPrice,
                                pp.RAM,
                                pp.Storage,
                                pp.Color,
                                pp.SKU,
                                pp.Barcode,
                                pp.WarrantyMonths,
                                pp.TrackIMEI,
                                ISNULL(sb.StockQty, 0) AS StockQuantity,
                                pp.BrandId,
                                pp.Brand,
                                pp.CategoryId,
                                pp.Category,
                                pp.IsActive,
                                pp.UserId,
                                pp.CreatedDate
                            FROM PagedProducts pp
                            OUTER APPLY (
                                SELECT SUM(sbal.QuantityOnHand) AS StockQty
                                FROM dbo.StockBalance sbal
                                WHERE sbal.ProductId = pp.ProductId
                            ) sb
                            ORDER BY pp.ProductId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetProductById
                            @ProductId INT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                p.ProductId,
                                p.[Name],
                                p.ImageUrl,
                                p.Price,
                                p.MRP,
                                p.SellingPrice,
                                p.RAM,
                                p.Storage,
                                p.Color,
                                p.SKU,
                                p.Barcode,
                                ISNULL(p.WarrantyMonths, 12) AS WarrantyMonths,
                                ISNULL(p.TrackIMEI, 0) AS TrackIMEI,
                                ISNULL((SELECT SUM(sb.QuantityOnHand) FROM dbo.StockBalance sb WHERE sb.ProductId = p.ProductId), 0) AS StockQuantity,
                                p.BrandId,
                                b.BrandName AS Brand,
                                p.CategoryId,
                                c.CategoryName AS Category,
                                ISNULL(p.IsActive, 1) AS IsActive,
                                ISNULL(p.UserId, p.CreatedBY) AS UserId,
                                p.CreatedDate
                            FROM dbo.Product p
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            WHERE p.ProductId = @ProductId
                              AND ISNULL(p.IsDelete, 0) = 0
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveProduct
                            @ProductId INT = 0,
                            @Name NVARCHAR(250),
                            @Image NVARCHAR(MAX) = NULL,
                            @BrandId INT = NULL,
                            @CategoryId INT = NULL,
                            @Price DECIMAL(18,2) = 0,
                            @MRP DECIMAL(18,2) = NULL,
                            @SellingPrice DECIMAL(18,2) = NULL,
                            @RAM NVARCHAR(50) = NULL,
                            @Storage NVARCHAR(50) = NULL,
                            @Color NVARCHAR(50) = NULL,
                            @SKU NVARCHAR(100) = NULL,
                            @Barcode NVARCHAR(100) = NULL,
                            @WarrantyMonths INT = 12,
                            @TrackIMEI BIT = 0,
                            @IsActive BIT = 1,
                            @UserId INT = 1,
                            @Success BIT OUTPUT
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SET @Success = 0;

                            IF @BrandId IS NOT NULL AND @BrandId > 0
                               AND NOT EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandId = @BrandId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                RETURN;
                            END

                            IF @CategoryId IS NOT NULL AND @CategoryId > 0
                               AND NOT EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryId = @CategoryId AND ISNULL(IsDelete, 0) = 0)
                            BEGIN
                                RETURN;
                            END

                            DECLARE @EffectivePrice DECIMAL(18,2) = CASE WHEN @Price > 0 THEN @Price ELSE ISNULL(@SellingPrice, 0) END;
                            DECLARE @EffectiveSellingPrice DECIMAL(18,2) = ISNULL(@SellingPrice, CASE WHEN @Price > 0 THEN @Price ELSE NULL END);
                            DECLARE @EffectiveMRP DECIMAL(18,2) = ISNULL(@MRP, @EffectiveSellingPrice);

                            IF @ProductId <= 0
                            BEGIN
                                INSERT INTO dbo.Product (
                                    [Name], ImageUrl, BrandId, CategoryId,
                                    Price, MRP, SellingPrice, RAM, Storage, Color, SKU, Barcode,
                                    WarrantyMonths, TrackIMEI,
                                    IsActive, IsDelete, UserId, CreatedBY, CreatedDate
                                )
                                VALUES (
                                    @Name, @Image, @BrandId, @CategoryId,
                                    @EffectivePrice, @EffectiveMRP, @EffectiveSellingPrice, @RAM, @Storage, @Color, @SKU, @Barcode,
                                    ISNULL(@WarrantyMonths, 12), @TrackIMEI,
                                    @IsActive, 0, @UserId, @UserId, GETDATE()
                                );

                                SET @Success = CASE WHEN SCOPE_IDENTITY() > 0 THEN 1 ELSE 0 END;
                            END
                            ELSE
                            BEGIN
                                UPDATE dbo.Product
                                SET [Name] = @Name,
                                    ImageUrl = COALESCE(@Image, ImageUrl),
                                    BrandId = @BrandId,
                                    CategoryId = @CategoryId,
                                    Price = @EffectivePrice,
                                    MRP = @EffectiveMRP,
                                    SellingPrice = @EffectiveSellingPrice,
                                    RAM = @RAM,
                                    Storage = @Storage,
                                    Color = @Color,
                                    SKU = @SKU,
                                    Barcode = @Barcode,
                                    WarrantyMonths = ISNULL(@WarrantyMonths, 12),
                                    TrackIMEI = @TrackIMEI,
                                    IsActive = @IsActive
                                WHERE ProductId = @ProductId
                                  AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

                                SET @Success = CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetPurchaseById
                            @PurchaseId BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                p.PurchaseId,
                                p.SupplierId,
                                s.SupplierName,
                                s.Phone AS SupplierPhone,
                                p.BranchId,
                                p.InvoiceNumber,
                                p.PurchaseDate,
                                p.SubTotal,
                                p.Discount,
                                p.TaxAmount,
                                p.GrandTotal,
                                p.PaidAmount,
                                p.DueAmount,
                                p.Status,
                                p.Notes,
                                p.UserId,
                                p.CreatedBy,
                                p.CreatedDate
                            FROM dbo.Purchase p
                            LEFT JOIN dbo.Supplier s ON p.SupplierId = s.SupplierId
                            WHERE p.PurchaseId = @PurchaseId
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBy, 1)) = @UserId);

                            SELECT
                                pi.PurchaseItemId,
                                pi.PurchaseId,
                                pi.ProductId,
                                pr.[Name] AS ProductName,
                                ISNULL(pr.TrackIMEI, 0) AS TrackIMEI,
                                pi.Quantity,
                                pi.UnitCost,
                                pi.Discount,
                                pi.TaxAmount,
                                pi.TotalAmount
                            FROM dbo.PurchaseItem pi
                            LEFT JOIN dbo.Product pr ON pi.ProductId = pr.ProductId
                            WHERE pi.PurchaseId = @PurchaseId;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetSalesInvoiceById
                            @InvoiceId BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                s.SalesInvoiceId,
                                s.BranchId,
                                s.CustomerId,
                                c.CustomerName,
                                c.Phone AS CustomerPhone,
                                c.Address AS CustomerAddress,
                                s.InvoiceNumber,
                                s.InvoiceDate,
                                s.SubTotal,
                                s.Discount,
                                s.TaxAmount,
                                s.GrandTotal,
                                s.PaidAmount,
                                s.DueAmount,
                                s.Status,
                                s.Notes,
                                s.UserId,
                                s.CreatedBy,
                                s.CreatedDate
                            FROM dbo.SalesInvoice s
                            LEFT JOIN dbo.Customer c ON s.CustomerId = c.CustomerId
                            WHERE s.SalesInvoiceId = @InvoiceId
                              AND (@UserId IS NULL OR ISNULL(s.UserId, ISNULL(s.CreatedBy, 1)) = @UserId);

                            SELECT
                                sii.SalesInvoiceItemId,
                                sii.SalesInvoiceId,
                                sii.ProductId,
                                p.[Name] AS ProductName,
                                p.RAM,
                                p.Storage,
                                p.Color,
                                sii.Quantity,
                                sii.UnitPrice,
                                sii.Discount,
                                sii.TaxAmount,
                                sii.TotalAmount,
                                sis.DeviceUnitId,
                                du.IMEI1,
                                du.IMEI2
                            FROM dbo.SalesInvoiceItem sii
                            LEFT JOIN dbo.Product p ON sii.ProductId = p.ProductId
                            LEFT JOIN dbo.SalesItemSerial sis ON sii.SalesInvoiceItemId = sis.SalesInvoiceItemId
                            LEFT JOIN dbo.DeviceUnit du ON sis.DeviceUnitId = du.DeviceUnitId
                            WHERE sii.SalesInvoiceId = @InvoiceId;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetDeviceUnits
                            @Search NVARCHAR(100) = NULL,
                            @Status TINYINT = NULL,
                            @ProductId INT = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                du.DeviceUnitId,
                                du.ProductId,
                                p.[Name] AS ProductName,
                                b.BrandName AS Brand,
                                c.CategoryName AS Category,
                                p.RAM,
                                p.Storage,
                                p.Color,
                                du.PurchaseItemId,
                                du.IMEI1,
                                du.IMEI2,
                                du.SerialNumber,
                                du.WarehouseId,
                                w.WarehouseName,
                                du.CurrentStatus,
                                du.CostPrice,
                                p.Price AS SellingPrice,
                                du.WarrantyStartDate,
                                du.WarrantyEndDate,
                                du.Notes,
                                du.CreatedDate
                            FROM dbo.DeviceUnit du
                            LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            LEFT JOIN dbo.Warehouse w ON du.WarehouseId = w.WarehouseId
                            WHERE (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId)
                              AND (@Status IS NULL OR du.CurrentStatus = @Status)
                              AND (@ProductId IS NULL OR du.ProductId = @ProductId)
                              AND (
                                    @Search IS NULL
                                    OR du.IMEI1 LIKE '%' + @Search + '%'
                                    OR du.IMEI2 LIKE '%' + @Search + '%'
                                    OR du.SerialNumber LIKE '%' + @Search + '%'
                                    OR p.[Name] LIKE '%' + @Search + '%'
                                    OR b.BrandName LIKE '%' + @Search + '%'
                              )
                            ORDER BY du.DeviceUnitId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetDeviceUnitById
                            @DeviceUnitId BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                du.DeviceUnitId,
                                du.ProductId,
                                p.[Name] AS ProductName,
                                b.BrandName AS Brand,
                                c.CategoryName AS Category,
                                p.RAM,
                                p.Storage,
                                p.Color,
                                du.PurchaseItemId,
                                du.IMEI1,
                                du.IMEI2,
                                du.SerialNumber,
                                du.WarehouseId,
                                w.WarehouseName,
                                du.CurrentStatus,
                                du.CostPrice,
                                p.Price AS SellingPrice,
                                du.WarrantyStartDate,
                                du.WarrantyEndDate,
                                du.Notes,
                                du.CreatedDate
                            FROM dbo.DeviceUnit du
                            LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            LEFT JOIN dbo.Warehouse w ON du.WarehouseId = w.WarehouseId
                            WHERE du.DeviceUnitId = @DeviceUnitId
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetDeviceByIMEI
                            @IMEI NVARCHAR(100),
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT TOP 1
                                du.DeviceUnitId,
                                du.ProductId,
                                p.[Name] AS ProductName,
                                b.BrandName AS Brand,
                                c.CategoryName AS Category,
                                p.RAM,
                                p.Storage,
                                p.Color,
                                du.PurchaseItemId,
                                du.IMEI1,
                                du.IMEI2,
                                du.SerialNumber,
                                du.WarehouseId,
                                w.WarehouseName,
                                du.CurrentStatus,
                                du.CostPrice,
                                p.Price AS SellingPrice,
                                du.WarrantyStartDate,
                                du.WarrantyEndDate,
                                du.Notes,
                                du.CreatedDate
                            FROM dbo.DeviceUnit du
                            LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            LEFT JOIN dbo.Warehouse w ON du.WarehouseId = w.WarehouseId
                            WHERE (du.IMEI1 = LTRIM(RTRIM(@IMEI)) OR du.IMEI2 = LTRIM(RTRIM(@IMEI)) OR du.SerialNumber = LTRIM(RTRIM(@IMEI)))
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetAvailableDevicesForProduct
                            @ProductId INT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                du.DeviceUnitId,
                                du.ProductId,
                                p.[Name] AS ProductName,
                                du.IMEI1,
                                du.IMEI2,
                                du.SerialNumber,
                                du.WarehouseId,
                                du.CurrentStatus,
                                du.CostPrice,
                                p.Price AS SellingPrice,
                                du.CreatedDate
                            FROM dbo.DeviceUnit du
                            LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
                            WHERE du.ProductId = @ProductId AND du.CurrentStatus = 1
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId)
                            ORDER BY du.DeviceUnitId ASC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetInStockDeviceCount
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT COUNT(1)
                            FROM dbo.DeviceUnit du
                            LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
                            WHERE du.CurrentStatus = 1
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetTotalStockValue
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT ISNULL(SUM(ISNULL(du.CostPrice, CAST(ISNULL(p.Price, 0) AS DECIMAL(18,2)))), 0)
                            FROM dbo.DeviceUnit du
                            LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
                            WHERE du.CurrentStatus = 1
                              AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 12. Ensure Repair Desk & Sales Return tables/columns & Covering Performance Indexes
                    using (var cmd = new SqlCommand(@"
                        IF OBJECT_ID('dbo.RepairJob', 'U') IS NULL
                        BEGIN
                            CREATE TABLE dbo.RepairJob (
                                RepairJobId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairJob PRIMARY KEY CLUSTERED,
                                WarrantyClaimId BIGINT NULL,
                                CustomerId BIGINT NULL,
                                DeviceUnitId BIGINT NULL,
                                DeviceModelName NVARCHAR(150) NULL,
                                IMEIOrSerial NVARCHAR(100) NULL,
                                ReceivedDate DATETIME2 NOT NULL CONSTRAINT DF_RepairJob_ReceivedDate DEFAULT SYSUTCDATETIME(),
                                ProblemDescription NVARCHAR(MAX) NOT NULL,
                                EstimatedCost DECIMAL(18,2) NOT NULL CONSTRAINT DF_RepairJob_Estimated DEFAULT 0.00,
                                RepairCost DECIMAL(18,2) NOT NULL CONSTRAINT DF_RepairJob_RepairCost DEFAULT 0.00,
                                Status NVARCHAR(50) NOT NULL CONSTRAINT DF_RepairJob_Status DEFAULT 'Received',
                                CompletedDate DATETIME2 NULL,
                                DeliveredDate DATETIME2 NULL,
                                TechnicianNotes NVARCHAR(MAX) NULL,
                                CreatedBy INT NULL
                            );
                        END;

                        IF COL_LENGTH('dbo.RepairJob', 'UserId') IS NULL
                            ALTER TABLE dbo.RepairJob ADD UserId INT NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'JobNumber') IS NULL
                            ALTER TABLE dbo.RepairJob ADD JobNumber NVARCHAR(50) NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'CustomerName') IS NULL
                            ALTER TABLE dbo.RepairJob ADD CustomerName NVARCHAR(150) NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'CustomerPhone') IS NULL
                            ALTER TABLE dbo.RepairJob ADD CustomerPhone NVARCHAR(30) NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'PasscodeOrPattern') IS NULL
                            ALTER TABLE dbo.RepairJob ADD PasscodeOrPattern NVARCHAR(100) NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'AccessoriesReceived') IS NULL
                            ALTER TABLE dbo.RepairJob ADD AccessoriesReceived NVARCHAR(250) NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'Priority') IS NULL
                            ALTER TABLE dbo.RepairJob ADD Priority NVARCHAR(30) NOT NULL CONSTRAINT DF_RepairJob_Priority DEFAULT N'Normal';
                        IF COL_LENGTH('dbo.RepairJob', 'TechnicianName') IS NULL
                            ALTER TABLE dbo.RepairJob ADD TechnicianName NVARCHAR(100) NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'AdvancePaid') IS NULL
                            ALTER TABLE dbo.RepairJob ADD AdvancePaid DECIMAL(18,2) NOT NULL CONSTRAINT DF_RepairJob_AdvancePaid DEFAULT 0.00;
                        IF COL_LENGTH('dbo.RepairJob', 'EstimatedDeliveryDate') IS NULL
                            ALTER TABLE dbo.RepairJob ADD EstimatedDeliveryDate DATETIME2 NULL;
                        IF COL_LENGTH('dbo.RepairJob', 'WarrantyDays') IS NULL
                            ALTER TABLE dbo.RepairJob ADD WarrantyDays INT NOT NULL CONSTRAINT DF_RepairJob_WarrantyDays DEFAULT 30;
                        IF COL_LENGTH('dbo.RepairJob', 'IsDelete') IS NULL
                            ALTER TABLE dbo.RepairJob ADD IsDelete BIT NOT NULL CONSTRAINT DF_RepairJob_IsDelete DEFAULT 0;

                        EXEC('UPDATE dbo.RepairJob SET UserId = ISNULL(CreatedBy, 1) WHERE UserId IS NULL;');
                        EXEC('UPDATE dbo.RepairJob SET JobNumber = CONCAT(''REP-'', RIGHT(''00000'' + CAST(RepairJobId AS VARCHAR(10)), 5)) WHERE JobNumber IS NULL;');

                        IF OBJECT_ID('dbo.RepairJobPart', 'U') IS NULL
                        BEGIN
                            CREATE TABLE dbo.RepairJobPart (
                                RepairJobPartId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairJobPart PRIMARY KEY CLUSTERED,
                                RepairJobId BIGINT NOT NULL,
                                ProductId INT NOT NULL,
                                Quantity INT NOT NULL CONSTRAINT DF_RepairJobPart_Qty DEFAULT 1,
                                UnitCost DECIMAL(18,2) NOT NULL,
                                TotalCost DECIMAL(18,2) NOT NULL
                            );
                        END;

                        IF OBJECT_ID('dbo.RepairStatusHistory', 'U') IS NULL
                        BEGIN
                            CREATE TABLE dbo.RepairStatusHistory (
                                HistoryId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairStatusHistory PRIMARY KEY CLUSTERED,
                                RepairJobId BIGINT NOT NULL,
                                PreviousStatus NVARCHAR(50) NULL,
                                NewStatus NVARCHAR(50) NOT NULL,
                                Remarks NVARCHAR(500) NULL,
                                ChangedAt DATETIME2 NOT NULL CONSTRAINT DF_RepairHistory_ChangedAt DEFAULT SYSUTCDATETIME(),
                                ChangedBy INT NULL
                            );
                        END;

                        IF OBJECT_ID('dbo.SalesReturn', 'U') IS NULL
                        BEGIN
                            CREATE TABLE dbo.SalesReturn (
                                SalesReturnId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesReturn PRIMARY KEY CLUSTERED,
                                SalesInvoiceId BIGINT NOT NULL,
                                CustomerId BIGINT NULL,
                                ReturnDate DATETIME2 NOT NULL CONSTRAINT DF_SalesReturn_Date DEFAULT SYSUTCDATETIME(),
                                Reason NVARCHAR(500) NULL,
                                RefundAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesReturn_Refund DEFAULT 0.00,
                                Status NVARCHAR(50) NOT NULL CONSTRAINT DF_SalesReturn_Status DEFAULT 'Approved',
                                CreatedBy INT NULL,
                                CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_SalesReturn_CreatedDate DEFAULT SYSUTCDATETIME()
                            );
                        END;

                        IF COL_LENGTH('dbo.SalesReturn', 'UserId') IS NULL
                            ALTER TABLE dbo.SalesReturn ADD UserId INT NULL;
                        IF COL_LENGTH('dbo.SalesReturn', 'ReturnNumber') IS NULL
                            ALTER TABLE dbo.SalesReturn ADD ReturnNumber NVARCHAR(50) NULL;
                        IF COL_LENGTH('dbo.SalesReturn', 'RefundMethodId') IS NULL
                            ALTER TABLE dbo.SalesReturn ADD RefundMethodId INT NULL;

                        EXEC('UPDATE dbo.SalesReturn SET UserId = ISNULL(CreatedBy, 1) WHERE UserId IS NULL;');
                        EXEC('UPDATE dbo.SalesReturn SET ReturnNumber = CONCAT(''RET-'', RIGHT(''00000'' + CAST(SalesReturnId AS VARCHAR(10)), 5)) WHERE ReturnNumber IS NULL;');

                        -- Performance Non-Clustered Covering Indexes
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'IX_Brand_User_Active')
                            CREATE NONCLUSTERED INDEX IX_Brand_User_Active ON dbo.Brand (UserId, IsDelete, IsActive) INCLUDE (BrandName, ImageUrl, CreatedDate);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'IX_Category_User_Active')
                            CREATE NONCLUSTERED INDEX IX_Category_User_Active ON dbo.Category (UserId, IsDelete, IsActive) INCLUDE (CategoryName, ImageUrl, CreatedDate);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'IX_Product_User_Active')
                            CREATE NONCLUSTERED INDEX IX_Product_User_Active ON dbo.Product (UserId, IsDelete, IsActive, BrandId, CategoryId) INCLUDE ([Name], Price, MRP, SellingPrice, ImageUrl, TrackIMEI, WarrantyMonths);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Customer') AND name = 'IX_Customer_User_Active')
                            CREATE NONCLUSTERED INDEX IX_Customer_User_Active ON dbo.Customer (UserId, IsDelete, IsActive) INCLUDE (CustomerName, Phone, Email, GSTNumber, CurrentBalance);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Supplier') AND name = 'IX_Supplier_User_Active')
                            CREATE NONCLUSTERED INDEX IX_Supplier_User_Active ON dbo.Supplier (UserId, IsDelete, IsActive) INCLUDE (SupplierName, ContactPerson, Phone, Email, GSTNumber);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.DeviceUnit') AND name = 'IX_DeviceUnit_Status_Prod')
                            CREATE NONCLUSTERED INDEX IX_DeviceUnit_Status_Prod ON dbo.DeviceUnit (CurrentStatus, ProductId) INCLUDE (IMEI1, IMEI2, SerialNumber, CostPrice, WarrantyStartDate, WarrantyEndDate, WarehouseId, CreatedDate);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Purchase') AND name = 'IX_Purchase_User_Date')
                            CREATE NONCLUSTERED INDEX IX_Purchase_User_Date ON dbo.Purchase (UserId, PurchaseDate DESC) INCLUDE (SupplierId, InvoiceNumber, GrandTotal, PaidAmount, DueAmount, Status);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.PurchaseItem') AND name = 'IX_PurchaseItem_Purchase')
                            CREATE NONCLUSTERED INDEX IX_PurchaseItem_Purchase ON dbo.PurchaseItem (PurchaseId) INCLUDE (ProductId, Quantity, UnitCost, TotalAmount);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SalesInvoice') AND name = 'IX_SalesInvoice_User_Date')
                            CREATE NONCLUSTERED INDEX IX_SalesInvoice_User_Date ON dbo.SalesInvoice (UserId, InvoiceDate DESC) INCLUDE (CustomerId, InvoiceNumber, GrandTotal, PaidAmount, DueAmount, Status);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SalesInvoiceItem') AND name = 'IX_SalesInvoiceItem_Invoice')
                            CREATE NONCLUSTERED INDEX IX_SalesInvoiceItem_Invoice ON dbo.SalesInvoiceItem (SalesInvoiceId) INCLUDE (ProductId, Quantity, UnitPrice, TotalAmount);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SalesItemSerial') AND name = 'IX_SalesItemSerial_InvoiceItem')
                            CREATE NONCLUSTERED INDEX IX_SalesItemSerial_InvoiceItem ON dbo.SalesItemSerial (SalesInvoiceItemId) INCLUDE (DeviceUnitId, IsReturned);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SalesItemSerial') AND name = 'IX_SalesItemSerial_Device')
                            CREATE NONCLUSTERED INDEX IX_SalesItemSerial_Device ON dbo.SalesItemSerial (DeviceUnitId) INCLUDE (SalesInvoiceItemId, IsReturned);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SalesPayment') AND name = 'IX_SalesPayment_Invoice')
                            CREATE NONCLUSTERED INDEX IX_SalesPayment_Invoice ON dbo.SalesPayment (SalesInvoiceId, PaymentMethodId) INCLUDE (Amount, PaymentDate, TransactionReference);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Expense') AND name = 'IX_Expense_User_Date')
                            CREATE NONCLUSTERED INDEX IX_Expense_User_Date ON dbo.Expense (UserId, ExpenseDate DESC) INCLUDE (ExpenseCategoryId, PaymentMethodId, Amount, Description);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.RepairJob') AND name = 'IX_RepairJob_User_Status')
                            CREATE NONCLUSTERED INDEX IX_RepairJob_User_Status ON dbo.RepairJob (UserId, IsDelete, Status, ReceivedDate DESC) INCLUDE (JobNumber, CustomerId, CustomerName, CustomerPhone, DeviceModelName, IMEIOrSerial, EstimatedCost, RepairCost, AdvancePaid);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.RepairJobPart') AND name = 'IX_RepairJobPart_Job')
                            CREATE NONCLUSTERED INDEX IX_RepairJobPart_Job ON dbo.RepairJobPart (RepairJobId) INCLUDE (ProductId, Quantity, UnitCost, TotalCost);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.RepairStatusHistory') AND name = 'IX_RepairStatusHistory_Job')
                            CREATE NONCLUSTERED INDEX IX_RepairStatusHistory_Job ON dbo.RepairStatusHistory (RepairJobId, ChangedAt DESC);
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SalesReturn') AND name = 'IX_SalesReturn_User_Date')
                            CREATE NONCLUSTERED INDEX IX_SalesReturn_User_Date ON dbo.SalesReturn (UserId, ReturnDate DESC) INCLUDE (SalesInvoiceId, CustomerId, ReturnNumber, RefundAmount, Status);
                        ", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 13. Optimize Existing Hot Read Stored Procedures (SARGable predicates + fewer scans)
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetTodaySalesAmount
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @TodayStart DATETIME2 = CAST(CAST(GETDATE() AS DATE) AS DATETIME2);
                            DECLARE @TomorrowStart DATETIME2 = DATEADD(DAY, 1, @TodayStart);
                            SELECT ISNULL(SUM(GrandTotal), 0)
                            FROM dbo.SalesInvoice s
                            WHERE s.InvoiceDate >= @TodayStart
                              AND s.InvoiceDate < @TomorrowStart
                              AND s.Status <> 'Cancelled'
                              AND (@UserId IS NULL OR s.UserId = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetCustomers
                            @Search NVARCHAR(100) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                CustomerId, CustomerName, Phone, Email, GSTNumber, Address,
                                OpeningBalance, CurrentBalance, IsActive, UserId, CreatedDate
                            FROM dbo.Customer
                            WHERE IsDelete = 0
                              AND (@UserId IS NULL OR UserId = @UserId)
                              AND (@Search IS NULL
                                   OR CustomerName LIKE '%' + @Search + '%'
                                   OR Phone LIKE '%' + @Search + '%'
                                   OR Email LIKE '%' + @Search + '%'
                                   OR GSTNumber LIKE '%' + @Search + '%')
                            ORDER BY CustomerId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetCustomerById
                            @Id BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                CustomerId, CustomerName, Phone, Email, GSTNumber, Address,
                                OpeningBalance, CurrentBalance, IsActive, UserId, CreatedDate
                            FROM dbo.Customer
                            WHERE CustomerId = @Id
                              AND IsDelete = 0
                              AND (@UserId IS NULL OR UserId = @UserId);
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetExpenses
                            @Search NVARCHAR(100) = NULL,
                            @UserId INT = NULL,
                            @Year INT = NULL,
                            @Month INT = NULL,
                            @PaymentMethodId INT = NULL,
                            @SortBy NVARCHAR(20) = NULL,
                            @SortOrder NVARCHAR(10) = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @StartDate DATETIME2 = CASE WHEN @Year IS NOT NULL THEN DATEFROMPARTS(@Year, ISNULL(@Month, 1), 1) ELSE NULL END;
                            DECLARE @EndDate DATETIME2 = CASE
                                WHEN @Year IS NOT NULL AND @Month IS NOT NULL THEN DATEADD(MONTH, 1, @StartDate)
                                WHEN @Year IS NOT NULL THEN DATEADD(YEAR, 1, @StartDate)
                                ELSE NULL END;

                            SELECT
                                e.ExpenseId, e.ExpenseCategoryId, ec.CategoryName, e.BranchId,
                                e.ExpenseDate, e.Amount, e.Description, e.PaymentMethodId,
                                pm.MethodName AS PaymentMethodName, e.UserId, e.CreatedBy, e.CreatedDate
                            FROM dbo.Expense e
                            LEFT JOIN dbo.ExpenseCategory ec ON e.ExpenseCategoryId = ec.ExpenseCategoryId
                            LEFT JOIN dbo.PaymentMethod pm ON e.PaymentMethodId = pm.PaymentMethodId
                            WHERE (@UserId IS NULL OR e.UserId = @UserId)
                              AND (@StartDate IS NULL OR (e.ExpenseDate >= @StartDate AND e.ExpenseDate < @EndDate))
                              AND (@StartDate IS NOT NULL OR @Month IS NULL OR MONTH(e.ExpenseDate) = @Month)
                              AND (@PaymentMethodId IS NULL OR e.PaymentMethodId = @PaymentMethodId)
                              AND (@Search IS NULL OR e.Description LIKE '%' + @Search + '%' OR ec.CategoryName LIKE '%' + @Search + '%')
                            ORDER BY
                                CASE WHEN @SortBy = 'amount' AND LOWER(ISNULL(@SortOrder, '')) = 'asc' THEN e.Amount END ASC,
                                CASE WHEN @SortBy = 'amount' AND LOWER(ISNULL(@SortOrder, '')) <> 'asc' THEN e.Amount END DESC,
                                CASE WHEN @SortBy = 'date' AND LOWER(ISNULL(@SortOrder, '')) = 'asc' THEN e.ExpenseDate END ASC,
                                CASE WHEN @SortBy = 'date' AND LOWER(ISNULL(@SortOrder, '')) <> 'asc' THEN e.ExpenseDate END DESC,
                                CASE WHEN @SortBy IS NULL OR (@SortBy <> 'amount' AND @SortBy <> 'date') THEN e.ExpenseDate END DESC,
                                e.ExpenseId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetPurchases
                            @Search NVARCHAR(100) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                p.PurchaseId, p.SupplierId, s.SupplierName, p.BranchId, p.InvoiceNumber,
                                p.PurchaseDate, p.SubTotal, p.Discount, p.TaxAmount, p.GrandTotal,
                                p.PaidAmount, p.DueAmount, p.Status, p.Notes, p.UserId, p.CreatedBy, p.CreatedDate
                            FROM dbo.Purchase p
                            LEFT JOIN dbo.Supplier s ON p.SupplierId = s.SupplierId
                            WHERE (@UserId IS NULL OR p.UserId = @UserId)
                              AND (@Search IS NULL OR p.InvoiceNumber LIKE '%' + @Search + '%' OR s.SupplierName LIKE '%' + @Search + '%')
                            ORDER BY p.PurchaseId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetSalesInvoices
                            @Search NVARCHAR(100) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                s.SalesInvoiceId, s.BranchId, s.CustomerId, c.CustomerName, c.Phone AS CustomerPhone,
                                s.InvoiceNumber, s.InvoiceDate, s.SubTotal, s.Discount, s.TaxAmount, s.GrandTotal,
                                s.PaidAmount, s.DueAmount, s.Status, s.Notes, s.UserId, s.CreatedBy, s.CreatedDate
                            FROM dbo.SalesInvoice s
                            LEFT JOIN dbo.Customer c ON s.CustomerId = c.CustomerId
                            WHERE (@UserId IS NULL OR s.UserId = @UserId)
                              AND (@Search IS NULL
                                   OR s.InvoiceNumber LIKE '%' + @Search + '%'
                                   OR c.CustomerName LIKE '%' + @Search + '%'
                                   OR c.Phone LIKE '%' + @Search + '%')
                            ORDER BY s.SalesInvoiceId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 14. Single-Round-Trip Dashboard Overview SP
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetDashboardOverview
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @TodayStart DATETIME2 = CAST(CAST(GETDATE() AS DATE) AS DATETIME2);
                            DECLARE @TomorrowStart DATETIME2 = DATEADD(DAY, 1, @TodayStart);
                            DECLARE @MonthStart DATETIME2 = DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1);

                            -- Result Set 1: Consolidated KPIs
                            SELECT
                                (SELECT COUNT(1) FROM dbo.Product WHERE IsDelete = 0 AND IsActive = 1 AND (@UserId IS NULL OR UserId = @UserId)) AS TotalProducts,
                                (SELECT COUNT(1) FROM dbo.Brand WHERE IsDelete = 0 AND IsActive = 1 AND (@UserId IS NULL OR UserId = @UserId)) AS TotalBrands,
                                (SELECT COUNT(1) FROM dbo.Category WHERE IsDelete = 0 AND IsActive = 1 AND (@UserId IS NULL OR UserId = @UserId)) AS TotalCategories,
                                (SELECT COUNT(1) FROM dbo.Customer WHERE IsDelete = 0 AND IsActive = 1 AND (@UserId IS NULL OR UserId = @UserId)) AS TotalCustomers,
                                (SELECT COUNT(1) FROM dbo.Supplier WHERE IsDelete = 0 AND IsActive = 1 AND (@UserId IS NULL OR UserId = @UserId)) AS TotalSuppliers,
                                (SELECT COUNT(1) FROM dbo.DeviceUnit du INNER JOIN dbo.Product p ON du.ProductId = p.ProductId WHERE du.CurrentStatus = 1 AND (@UserId IS NULL OR p.UserId = @UserId)) AS TotalInStockDevices,
                                (SELECT ISNULL(SUM(ISNULL(du.CostPrice, CAST(ISNULL(p.Price, 0) AS DECIMAL(18,2)))), 0) FROM dbo.DeviceUnit du INNER JOIN dbo.Product p ON du.ProductId = p.ProductId WHERE du.CurrentStatus = 1 AND (@UserId IS NULL OR p.UserId = @UserId)) AS TotalStockValue,
                                (SELECT ISNULL(SUM(GrandTotal), 0) FROM dbo.SalesInvoice WHERE InvoiceDate >= @TodayStart AND InvoiceDate < @TomorrowStart AND Status <> 'Cancelled' AND (@UserId IS NULL OR UserId = @UserId)) AS TodaySalesAmount,
                                (SELECT ISNULL(SUM(GrandTotal), 0) FROM dbo.SalesInvoice WHERE InvoiceDate >= @MonthStart AND Status <> 'Cancelled' AND (@UserId IS NULL OR UserId = @UserId)) AS MonthlySalesAmount,
                                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Expense WHERE ExpenseDate >= @MonthStart AND (@UserId IS NULL OR UserId = @UserId)) AS MonthlyExpenseAmount,
                                (SELECT ISNULL(SUM(DueAmount), 0) FROM dbo.SalesInvoice WHERE DueAmount > 0 AND Status <> 'Cancelled' AND (@UserId IS NULL OR UserId = @UserId)) AS TotalReceivableDue,
                                (SELECT COUNT(1) FROM dbo.RepairJob WHERE ISNULL(IsDelete, 0) = 0 AND Status NOT IN ('Delivered', 'Cancelled') AND (@UserId IS NULL OR UserId = @UserId)) AS OpenRepairJobs,
                                (SELECT COUNT(1) FROM dbo.Product p LEFT JOIN (SELECT ProductId, SUM(QuantityOnHand) AS Qty FROM dbo.StockBalance GROUP BY ProductId) sb ON p.ProductId = sb.ProductId LEFT JOIN (SELECT ProductId, MAX(ReorderLevel) AS ReorderLevel FROM dbo.StockBalance GROUP BY ProductId) rl ON p.ProductId = rl.ProductId WHERE p.IsDelete = 0 AND p.IsActive = 1 AND (@UserId IS NULL OR p.UserId = @UserId) AND ISNULL(sb.Qty, 0) <= ISNULL(rl.ReorderLevel, 5)) AS LowStockCount;

                            -- Result Set 2: Top 5 Recent Invoices
                            SELECT TOP 5
                                s.SalesInvoiceId, s.BranchId, s.CustomerId, c.CustomerName, c.Phone AS CustomerPhone,
                                s.InvoiceNumber, s.InvoiceDate, s.SubTotal, s.Discount, s.TaxAmount, s.GrandTotal,
                                s.PaidAmount, s.DueAmount, s.Status, s.UserId
                            FROM dbo.SalesInvoice s
                            LEFT JOIN dbo.Customer c ON s.CustomerId = c.CustomerId
                            WHERE (@UserId IS NULL OR s.UserId = @UserId)
                            ORDER BY s.SalesInvoiceId DESC;

                            -- Result Set 3: Top 5 In-Stock Recent Devices
                            SELECT TOP 5
                                du.DeviceUnitId, du.ProductId, p.[Name] AS ProductName, b.BrandName AS Brand,
                                c.CategoryName AS Category, p.RAM, p.Storage, p.Color, du.IMEI1, du.IMEI2,
                                du.CurrentStatus, du.CostPrice, CAST(ISNULL(p.Price, 0) AS DECIMAL(18,2)) AS SellingPrice,
                                du.WarrantyStartDate, du.WarrantyEndDate, du.CreatedDate
                            FROM dbo.DeviceUnit du
                            INNER JOIN dbo.Product p ON du.ProductId = p.ProductId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            WHERE du.CurrentStatus = 1
                              AND (@UserId IS NULL OR p.UserId = @UserId)
                            ORDER BY du.DeviceUnitId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 15. Collect Customer Due Payment SP
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_CollectCustomerPayment
                            @SalesInvoiceId BIGINT,
                            @PaymentMethodId INT,
                            @Amount DECIMAL(18,2),
                            @TransactionReference NVARCHAR(100) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            IF @SalesInvoiceId IS NULL OR @SalesInvoiceId <= 0 OR @Amount IS NULL OR @Amount <= 0
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Invalid payment amount or invoice.' AS Message;
                                RETURN;
                            END

                            DECLARE @Due DECIMAL(18,2), @CustomerId BIGINT, @InvUserId INT;
                            SELECT @Due = DueAmount, @CustomerId = CustomerId, @InvUserId = UserId
                            FROM dbo.SalesInvoice
                            WHERE SalesInvoiceId = @SalesInvoiceId;

                            IF @Due IS NULL OR (@UserId IS NOT NULL AND @InvUserId IS NOT NULL AND @InvUserId <> @UserId)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Invoice not found.' AS Message;
                                RETURN;
                            END

                            IF @Amount > @Due
                                SET @Amount = @Due;

                            IF @Due <= 0
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Invoice is already fully paid.' AS Message;
                                RETURN;
                            END

                            IF @PaymentMethodId IS NULL OR @PaymentMethodId <= 0
                               OR NOT EXISTS (SELECT 1 FROM dbo.PaymentMethod WHERE PaymentMethodId = @PaymentMethodId AND IsDelete = 0)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Invalid payment mode selected.' AS Message;
                                RETURN;
                            END

                            BEGIN TRANSACTION;
                            BEGIN TRY
                                INSERT INTO dbo.SalesPayment (SalesInvoiceId, PaymentMethodId, Amount, TransactionReference, PaymentDate)
                                VALUES (@SalesInvoiceId, @PaymentMethodId, @Amount, @TransactionReference, GETDATE());

                                DECLARE @NewDue DECIMAL(18,2) = @Due - @Amount;
                                UPDATE dbo.SalesInvoice
                                SET PaidAmount = PaidAmount + @Amount,
                                    DueAmount = @NewDue,
                                    Status = CASE WHEN @NewDue <= 0 THEN 'Paid' ELSE 'Partial' END
                                WHERE SalesInvoiceId = @SalesInvoiceId;

                                IF @CustomerId IS NOT NULL AND @CustomerId > 0
                                BEGIN
                                    UPDATE dbo.Customer
                                    SET CurrentBalance = CASE WHEN CurrentBalance >= @Amount THEN CurrentBalance - @Amount ELSE 0 END
                                    WHERE CustomerId = @CustomerId;
                                END

                                COMMIT TRANSACTION;
                                SELECT CAST(1 AS BIT) AS Success, N'Due payment collected successfully.' AS Message, @NewDue AS RemainingDue;
                            END TRY
                            BEGIN CATCH
                                IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
                                SELECT CAST(0 AS BIT) AS Success, ERROR_MESSAGE() AS Message, @Due AS RemainingDue;
                            END CATCH
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 16. IMEI Lifecycle & Warranty Lookup SP
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetIMEILifecycle
                            @IMEI NVARCHAR(100),
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @Clean NVARCHAR(100) = LTRIM(RTRIM(ISNULL(@IMEI, N'')));

                            -- Result Set 1: Device, Product & Purchase Origin
                            SELECT TOP 1
                                du.DeviceUnitId, du.ProductId, p.[Name] AS ProductName, b.BrandName AS Brand,
                                c.CategoryName AS Category, p.RAM, p.Storage, p.Color, p.WarrantyMonths,
                                du.IMEI1, du.IMEI2, du.SerialNumber, du.CurrentStatus, du.CostPrice,
                                CAST(ISNULL(p.Price, 0) AS DECIMAL(18,2)) AS SellingPrice,
                                du.WarrantyStartDate, du.WarrantyEndDate, du.Notes, du.CreatedDate,
                                pur.PurchaseId, pur.InvoiceNumber AS PurchaseInvoiceNumber, pur.PurchaseDate,
                                sup.SupplierName, sup.Phone AS SupplierPhone
                            FROM dbo.DeviceUnit du
                            INNER JOIN dbo.Product p ON du.ProductId = p.ProductId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            LEFT JOIN dbo.PurchaseItem pi ON du.PurchaseItemId = pi.PurchaseItemId
                            LEFT JOIN dbo.Purchase pur ON pi.PurchaseId = pur.PurchaseId
                            LEFT JOIN dbo.Supplier sup ON pur.SupplierId = sup.SupplierId
                            WHERE (du.IMEI1 = @Clean OR du.IMEI2 = @Clean OR du.SerialNumber = @Clean)
                              AND (@UserId IS NULL OR p.UserId = @UserId);

                            -- Result Set 2: Sale & Warranty Details (most recent non-returned or latest serial sale)
                            SELECT TOP 1
                                si.SalesInvoiceId, si.InvoiceNumber, si.InvoiceDate, si.GrandTotal, si.PaidAmount, si.DueAmount,
                                si.Status AS InvoiceStatus, sii.UnitPrice AS SoldUnitPrice, sis.IsReturned,
                                cu.CustomerId, cu.CustomerName, cu.Phone AS CustomerPhone
                            FROM dbo.DeviceUnit du
                            INNER JOIN dbo.Product p ON du.ProductId = p.ProductId
                            INNER JOIN dbo.SalesItemSerial sis ON du.DeviceUnitId = sis.DeviceUnitId
                            INNER JOIN dbo.SalesInvoiceItem sii ON sis.SalesInvoiceItemId = sii.SalesInvoiceItemId
                            INNER JOIN dbo.SalesInvoice si ON sii.SalesInvoiceId = si.SalesInvoiceId
                            LEFT JOIN dbo.Customer cu ON si.CustomerId = cu.CustomerId
                            WHERE (du.IMEI1 = @Clean OR du.IMEI2 = @Clean OR du.SerialNumber = @Clean)
                              AND (@UserId IS NULL OR p.UserId = @UserId)
                            ORDER BY sis.SalesItemSerialId DESC;

                            -- Result Set 3: Repair History linked to this IMEI or DeviceUnitId
                            SELECT
                                r.RepairJobId, r.JobNumber, r.CustomerName, r.CustomerPhone, r.DeviceModelName,
                                r.IMEIOrSerial, r.ReceivedDate, r.ProblemDescription, r.EstimatedCost, r.RepairCost,
                                r.Status, r.TechnicianName, r.CompletedDate, r.DeliveredDate
                            FROM dbo.RepairJob r
                            WHERE ISNULL(r.IsDelete, 0) = 0
                              AND (@UserId IS NULL OR r.UserId = @UserId)
                              AND (
                                  r.IMEIOrSerial = @Clean
                                  OR EXISTS (
                                      SELECT 1 FROM dbo.DeviceUnit d2
                                      WHERE d2.DeviceUnitId = r.DeviceUnitId
                                        AND (d2.IMEI1 = @Clean OR d2.IMEI2 = @Clean OR d2.SerialNumber = @Clean)
                                  )
                              )
                            ORDER BY r.RepairJobId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 17. Repair Desk Stored Procedures
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetRepairJobs
                            @Search NVARCHAR(100) = NULL,
                            @Status NVARCHAR(50) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                r.RepairJobId, r.JobNumber, r.CustomerId,
                                COALESCE(NULLIF(r.CustomerName, ''), c.CustomerName, N'Walk-in Customer') AS CustomerName,
                                COALESCE(NULLIF(r.CustomerPhone, ''), c.Phone, N'-') AS CustomerPhone,
                                r.DeviceUnitId, r.DeviceModelName, r.IMEIOrSerial, r.ReceivedDate,
                                r.ProblemDescription, r.EstimatedCost, r.RepairCost, r.AdvancePaid,
                                r.Status, r.Priority, r.TechnicianName, r.PasscodeOrPattern, r.AccessoriesReceived,
                                r.EstimatedDeliveryDate, r.WarrantyDays, r.CompletedDate, r.DeliveredDate,
                                r.TechnicianNotes, r.UserId
                            FROM dbo.RepairJob r
                            LEFT JOIN dbo.Customer c ON r.CustomerId = c.CustomerId
                            WHERE ISNULL(r.IsDelete, 0) = 0
                              AND (@UserId IS NULL OR r.UserId = @UserId)
                              AND (@Status IS NULL OR @Status = '' OR r.Status = @Status)
                              AND (@Search IS NULL OR @Search = ''
                                   OR r.JobNumber LIKE '%' + @Search + '%'
                                   OR r.CustomerName LIKE '%' + @Search + '%'
                                   OR r.CustomerPhone LIKE '%' + @Search + '%'
                                   OR c.CustomerName LIKE '%' + @Search + '%'
                                   OR r.DeviceModelName LIKE '%' + @Search + '%'
                                   OR r.IMEIOrSerial LIKE '%' + @Search + '%')
                            ORDER BY r.RepairJobId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetRepairJobById
                            @RepairJobId BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                r.RepairJobId, r.JobNumber, r.WarrantyClaimId, r.CustomerId,
                                COALESCE(NULLIF(r.CustomerName, ''), c.CustomerName, N'Walk-in Customer') AS CustomerName,
                                COALESCE(NULLIF(r.CustomerPhone, ''), c.Phone, N'-') AS CustomerPhone,
                                r.DeviceUnitId, r.DeviceModelName, r.IMEIOrSerial, r.ReceivedDate,
                                r.ProblemDescription, r.EstimatedCost, r.RepairCost, r.AdvancePaid,
                                r.Status, r.Priority, r.TechnicianName, r.PasscodeOrPattern, r.AccessoriesReceived,
                                r.EstimatedDeliveryDate, r.WarrantyDays, r.CompletedDate, r.DeliveredDate,
                                r.TechnicianNotes, r.UserId
                            FROM dbo.RepairJob r
                            LEFT JOIN dbo.Customer c ON r.CustomerId = c.CustomerId
                            WHERE r.RepairJobId = @RepairJobId
                              AND ISNULL(r.IsDelete, 0) = 0
                              AND (@UserId IS NULL OR r.UserId = @UserId);

                            SELECT
                                rp.RepairJobPartId, rp.RepairJobId, rp.ProductId, p.[Name] AS ProductName,
                                rp.Quantity, rp.UnitCost, rp.TotalCost
                            FROM dbo.RepairJobPart rp
                            LEFT JOIN dbo.Product p ON rp.ProductId = p.ProductId
                            WHERE rp.RepairJobId = @RepairJobId
                            ORDER BY rp.RepairJobPartId DESC;

                            SELECT
                                h.HistoryId, h.RepairJobId, h.PreviousStatus, h.NewStatus, h.Remarks, h.ChangedAt, h.ChangedBy
                            FROM dbo.RepairStatusHistory h
                            WHERE h.RepairJobId = @RepairJobId
                            ORDER BY h.HistoryId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_SaveRepairJob
                            @RepairJobId BIGINT = 0,
                            @CustomerId BIGINT = NULL,
                            @CustomerName NVARCHAR(150) = NULL,
                            @CustomerPhone NVARCHAR(30) = NULL,
                            @DeviceUnitId BIGINT = NULL,
                            @DeviceModelName NVARCHAR(150),
                            @IMEIOrSerial NVARCHAR(100) = NULL,
                            @ProblemDescription NVARCHAR(MAX),
                            @EstimatedCost DECIMAL(18,2) = 0,
                            @RepairCost DECIMAL(18,2) = 0,
                            @AdvancePaid DECIMAL(18,2) = 0,
                            @Priority NVARCHAR(30) = 'Normal',
                            @TechnicianName NVARCHAR(100) = NULL,
                            @PasscodeOrPattern NVARCHAR(100) = NULL,
                            @AccessoriesReceived NVARCHAR(250) = NULL,
                            @EstimatedDeliveryDate DATETIME2 = NULL,
                            @WarrantyDays INT = 30,
                            @TechnicianNotes NVARCHAR(MAX) = NULL,
                            @UserId INT = 1
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @EffectiveCustId BIGINT = NULLIF(@CustomerId, 0);
                            DECLARE @ResolvedCustName NVARCHAR(150) = NULLIF(LTRIM(RTRIM(@CustomerName)), '');
                            DECLARE @ResolvedCustPhone NVARCHAR(30) = NULLIF(LTRIM(RTRIM(@CustomerPhone)), '');

                            IF @EffectiveCustId IS NOT NULL
                            BEGIN
                                SELECT @ResolvedCustName = COALESCE(@ResolvedCustName, CustomerName),
                                       @ResolvedCustPhone = COALESCE(@ResolvedCustPhone, Phone)
                                FROM dbo.Customer WHERE CustomerId = @EffectiveCustId AND IsDelete = 0;
                            END

                            DECLARE @EffectiveDeviceId BIGINT = NULLIF(@DeviceUnitId, 0);
                            IF @EffectiveDeviceId IS NULL AND NULLIF(LTRIM(RTRIM(@IMEIOrSerial)), '') IS NOT NULL
                            BEGIN
                                SELECT TOP 1 @EffectiveDeviceId = DeviceUnitId
                                FROM dbo.DeviceUnit
                                WHERE IMEI1 = LTRIM(RTRIM(@IMEIOrSerial)) OR IMEI2 = LTRIM(RTRIM(@IMEIOrSerial));
                            END

                            IF @RepairJobId <= 0
                            BEGIN
                                DECLARE @TempJobNo NVARCHAR(50) = CONCAT('REP-', FORMAT(GETDATE(), 'yyyyMMdd'), '-', RIGHT('0000' + CAST(ABS(CHECKSUM(NEWID())) % 10000 AS VARCHAR(5)), 4));

                                INSERT INTO dbo.RepairJob (
                                    JobNumber, CustomerId, CustomerName, CustomerPhone, DeviceUnitId, DeviceModelName,
                                    IMEIOrSerial, ReceivedDate, ProblemDescription, EstimatedCost, RepairCost, AdvancePaid,
                                    Status, Priority, TechnicianName, PasscodeOrPattern, AccessoriesReceived,
                                    EstimatedDeliveryDate, WarrantyDays, TechnicianNotes, CreatedBy, UserId, IsDelete
                                )
                                VALUES (
                                    @TempJobNo, @EffectiveCustId, @ResolvedCustName, @ResolvedCustPhone, @EffectiveDeviceId, @DeviceModelName,
                                    @IMEIOrSerial, GETDATE(), @ProblemDescription, ISNULL(@EstimatedCost, 0),
                                    CASE WHEN ISNULL(@RepairCost, 0) > 0 THEN @RepairCost ELSE ISNULL(@EstimatedCost, 0) END,
                                    ISNULL(@AdvancePaid, 0), 'Received', ISNULL(NULLIF(@Priority, ''), 'Normal'),
                                    @TechnicianName, @PasscodeOrPattern, @AccessoriesReceived, @EstimatedDeliveryDate,
                                    ISNULL(@WarrantyDays, 30), @TechnicianNotes, @UserId, @UserId, 0
                                );

                                DECLARE @NewId BIGINT = CAST(SCOPE_IDENTITY() AS BIGINT);

                                UPDATE dbo.RepairJob
                                SET JobNumber = CONCAT('REP-', RIGHT('00000' + CAST(@NewId AS VARCHAR(10)), 5))
                                WHERE RepairJobId = @NewId;

                                INSERT INTO dbo.RepairStatusHistory (RepairJobId, PreviousStatus, NewStatus, Remarks, ChangedAt, ChangedBy)
                                VALUES (@NewId, NULL, 'Received', N'Job card created at service desk.', GETDATE(), @UserId);

                                IF @EffectiveDeviceId IS NOT NULL
                                    UPDATE dbo.DeviceUnit SET CurrentStatus = 5 WHERE DeviceUnitId = @EffectiveDeviceId;

                                SELECT @NewId AS RepairJobId;
                            END
                            ELSE
                            BEGIN
                                UPDATE dbo.RepairJob
                                SET CustomerId = @EffectiveCustId,
                                    CustomerName = @ResolvedCustName,
                                    CustomerPhone = @ResolvedCustPhone,
                                    DeviceUnitId = @EffectiveDeviceId,
                                    DeviceModelName = @DeviceModelName,
                                    IMEIOrSerial = @IMEIOrSerial,
                                    ProblemDescription = @ProblemDescription,
                                    EstimatedCost = ISNULL(@EstimatedCost, 0),
                                    RepairCost = ISNULL(@RepairCost, 0),
                                    AdvancePaid = ISNULL(@AdvancePaid, 0),
                                    Priority = ISNULL(NULLIF(@Priority, ''), 'Normal'),
                                    TechnicianName = @TechnicianName,
                                    PasscodeOrPattern = @PasscodeOrPattern,
                                    AccessoriesReceived = @AccessoriesReceived,
                                    EstimatedDeliveryDate = @EstimatedDeliveryDate,
                                    WarrantyDays = ISNULL(@WarrantyDays, 30),
                                    TechnicianNotes = @TechnicianNotes
                                WHERE RepairJobId = @RepairJobId
                                  AND ISNULL(IsDelete, 0) = 0
                                  AND (@UserId IS NULL OR UserId = @UserId);

                                SELECT CASE WHEN @@ROWCOUNT > 0 THEN @RepairJobId ELSE CAST(0 AS BIGINT) END AS RepairJobId;
                            END
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_UpdateRepairStatus
                            @RepairJobId BIGINT,
                            @NewStatus NVARCHAR(50),
                            @FinalRepairCost DECIMAL(18,2) = NULL,
                            @Remarks NVARCHAR(500) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @OldStatus NVARCHAR(50), @DeviceUnitId BIGINT, @OwnerId INT;
                            SELECT @OldStatus = Status, @DeviceUnitId = DeviceUnitId, @OwnerId = UserId
                            FROM dbo.RepairJob
                            WHERE RepairJobId = @RepairJobId AND ISNULL(IsDelete, 0) = 0;

                            IF @OldStatus IS NULL OR (@UserId IS NOT NULL AND @OwnerId IS NOT NULL AND @OwnerId <> @UserId)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Repair job not found.' AS Message;
                                RETURN;
                            END

                            UPDATE dbo.RepairJob
                            SET Status = @NewStatus,
                                RepairCost = COALESCE(@FinalRepairCost, RepairCost),
                                TechnicianNotes = CASE WHEN NULLIF(LTRIM(RTRIM(@Remarks)), '') IS NOT NULL THEN @Remarks ELSE TechnicianNotes END,
                                CompletedDate = CASE WHEN @NewStatus = 'Completed' AND CompletedDate IS NULL THEN GETDATE() ELSE CompletedDate END,
                                DeliveredDate = CASE WHEN @NewStatus = 'Delivered' AND DeliveredDate IS NULL THEN GETDATE() ELSE DeliveredDate END
                            WHERE RepairJobId = @RepairJobId;

                            INSERT INTO dbo.RepairStatusHistory (RepairJobId, PreviousStatus, NewStatus, Remarks, ChangedAt, ChangedBy)
                            VALUES (@RepairJobId, @OldStatus, @NewStatus, @Remarks, GETDATE(), @UserId);

                            IF @DeviceUnitId IS NOT NULL
                            BEGIN
                                IF @NewStatus IN ('Completed', 'Delivered', 'Cancelled')
                                BEGIN
                                    UPDATE dbo.DeviceUnit
                                    SET CurrentStatus = CASE
                                        WHEN EXISTS (SELECT 1 FROM dbo.SalesItemSerial sis WHERE sis.DeviceUnitId = @DeviceUnitId AND sis.IsReturned = 0) THEN 3
                                        ELSE 1 END
                                    WHERE DeviceUnitId = @DeviceUnitId AND CurrentStatus = 5;
                                END
                                ELSE
                                BEGIN
                                    UPDATE dbo.DeviceUnit SET CurrentStatus = 5 WHERE DeviceUnitId = @DeviceUnitId;
                                END
                            END

                            SELECT CAST(1 AS BIT) AS Success, CONCAT(N'Repair status updated to ', @NewStatus, N'.') AS Message;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_AddRepairPart
                            @RepairJobId BIGINT,
                            @ProductId INT,
                            @Quantity INT = 1,
                            @UnitCost DECIMAL(18,2) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @OwnerId INT;
                            SELECT @OwnerId = UserId FROM dbo.RepairJob WHERE RepairJobId = @RepairJobId AND ISNULL(IsDelete, 0) = 0;
                            IF @OwnerId IS NULL OR (@UserId IS NOT NULL AND @OwnerId <> @UserId)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Repair job not found.' AS Message;
                                RETURN;
                            END

                            DECLARE @ProdPrice DECIMAL(18,2);
                            SELECT @ProdPrice = CAST(ISNULL(Price, '0') AS DECIMAL(18,2))
                            FROM dbo.Product WHERE ProductId = @ProductId AND IsDelete = 0;

                            IF @ProdPrice IS NULL
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Selected spare part product not found.' AS Message;
                                RETURN;
                            END

                            DECLARE @EffectiveCost DECIMAL(18,2) = CASE WHEN ISNULL(@UnitCost, 0) > 0 THEN @UnitCost ELSE @ProdPrice END;
                            DECLARE @EffectiveQty INT = CASE WHEN ISNULL(@Quantity, 0) > 0 THEN @Quantity ELSE 1 END;
                            DECLARE @TotalCost DECIMAL(18,2) = @EffectiveQty * @EffectiveCost;

                            INSERT INTO dbo.RepairJobPart (RepairJobId, ProductId, Quantity, UnitCost, TotalCost)
                            VALUES (@RepairJobId, @ProductId, @EffectiveQty, @EffectiveCost, @TotalCost);

                            UPDATE dbo.StockBalance
                            SET QuantityOnHand = CASE WHEN QuantityOnHand >= @EffectiveQty THEN QuantityOnHand - @EffectiveQty ELSE 0 END,
                                LastUpdated = GETDATE()
                            WHERE ProductId = @ProductId AND WarehouseId = 1;

                            UPDATE dbo.RepairJob
                            SET RepairCost = ISNULL(RepairCost, 0) + @TotalCost
                            WHERE RepairJobId = @RepairJobId;

                            SELECT CAST(1 AS BIT) AS Success, N'Spare part added and stock deducted.' AS Message;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_DeleteRepairJob
                            @RepairJobId BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            UPDATE dbo.RepairJob
                            SET IsDelete = 1
                            WHERE RepairJobId = @RepairJobId
                              AND (@UserId IS NULL OR UserId = @UserId);
                            SELECT @@ROWCOUNT AS Affected;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 18. Sales Return & Refund Stored Procedures
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetSalesReturns
                            @Search NVARCHAR(100) = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                sr.SalesReturnId, sr.ReturnNumber, sr.SalesInvoiceId, si.InvoiceNumber,
                                sr.CustomerId, COALESCE(c.CustomerName, N'Walk-in Customer') AS CustomerName,
                                COALESCE(c.Phone, N'-') AS CustomerPhone,
                                sr.ReturnDate, sr.Reason, sr.RefundAmount, sr.Status,
                                sr.RefundMethodId, pm.MethodName AS RefundMethodName, sr.UserId,
                                ISNULL((SELECT SUM(sri.Quantity) FROM dbo.SalesReturnItem sri WHERE sri.SalesReturnId = sr.SalesReturnId), 0) AS TotalReturnedQty
                            FROM dbo.SalesReturn sr
                            LEFT JOIN dbo.SalesInvoice si ON sr.SalesInvoiceId = si.SalesInvoiceId
                            LEFT JOIN dbo.Customer c ON sr.CustomerId = c.CustomerId
                            LEFT JOIN dbo.PaymentMethod pm ON sr.RefundMethodId = pm.PaymentMethodId
                            WHERE (@UserId IS NULL OR sr.UserId = @UserId)
                              AND (@Search IS NULL OR @Search = ''
                                   OR sr.ReturnNumber LIKE '%' + @Search + '%'
                                   OR si.InvoiceNumber LIKE '%' + @Search + '%'
                                   OR c.CustomerName LIKE '%' + @Search + '%'
                                   OR c.Phone LIKE '%' + @Search + '%')
                            ORDER BY sr.SalesReturnId DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetInvoiceForReturn
                            @SalesInvoiceId BIGINT,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            SELECT
                                s.SalesInvoiceId, s.InvoiceNumber, s.InvoiceDate, s.CustomerId,
                                COALESCE(c.CustomerName, N'Walk-in Customer') AS CustomerName,
                                c.Phone AS CustomerPhone, s.GrandTotal, s.PaidAmount, s.DueAmount, s.Status
                            FROM dbo.SalesInvoice s
                            LEFT JOIN dbo.Customer c ON s.CustomerId = c.CustomerId
                            WHERE s.SalesInvoiceId = @SalesInvoiceId
                              AND (@UserId IS NULL OR s.UserId = @UserId);

                            SELECT
                                sii.SalesInvoiceItemId, sii.SalesInvoiceId, sii.ProductId, p.[Name] AS ProductName,
                                sii.Quantity, sii.UnitPrice, sii.TotalAmount,
                                sis.DeviceUnitId, du.IMEI1, du.IMEI2,
                                ISNULL(sis.IsReturned, 0) AS IsReturned,
                                ISNULL((SELECT SUM(sri.Quantity) FROM dbo.SalesReturnItem sri WHERE sri.SalesInvoiceItemId = sii.SalesInvoiceItemId), 0) AS AlreadyReturnedQty
                            FROM dbo.SalesInvoiceItem sii
                            INNER JOIN dbo.Product p ON sii.ProductId = p.ProductId
                            LEFT JOIN dbo.SalesItemSerial sis ON sii.SalesInvoiceItemId = sis.SalesInvoiceItemId
                            LEFT JOIN dbo.DeviceUnit du ON sis.DeviceUnitId = du.DeviceUnitId
                            WHERE sii.SalesInvoiceId = @SalesInvoiceId;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_CreateSalesReturn
                            @SalesInvoiceId BIGINT,
                            @SalesInvoiceItemId BIGINT,
                            @ProductId INT,
                            @DeviceUnitId BIGINT = NULL,
                            @Quantity INT = 1,
                            @ReturnCondition NVARCHAR(50) = 'Good',
                            @RefundAmount DECIMAL(18,2),
                            @RefundMethodId INT = NULL,
                            @Reason NVARCHAR(500) = NULL,
                            @UserId INT = 1
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @CustId BIGINT, @InvUserId INT, @DueAmt DECIMAL(18,2);
                            SELECT @CustId = CustomerId, @InvUserId = UserId, @DueAmt = DueAmount
                            FROM dbo.SalesInvoice WHERE SalesInvoiceId = @SalesInvoiceId;

                            IF @InvUserId IS NULL OR (@UserId IS NOT NULL AND @InvUserId <> @UserId)
                            BEGIN
                                SELECT CAST(0 AS BIT) AS Success, N'Sales invoice not found.' AS Message, CAST(0 AS BIGINT) AS SalesReturnId;
                                RETURN;
                            END

                            DECLARE @EffectiveQty INT = CASE WHEN ISNULL(@Quantity, 0) > 0 THEN @Quantity ELSE 1 END;
                            DECLARE @EffectiveDeviceId BIGINT = NULLIF(@DeviceUnitId, 0);
                            DECLARE @ResolvedMethodId INT = NULLIF(@RefundMethodId, 0);

                            IF @ResolvedMethodId IS NULL
                            BEGIN
                                SELECT TOP 1 @ResolvedMethodId = PaymentMethodId
                                FROM dbo.PaymentMethod
                                WHERE IsDelete = 0 AND IsActive = 1 AND UserId = @UserId
                                ORDER BY PaymentMethodId ASC;
                            END

                            BEGIN TRANSACTION;
                            BEGIN TRY
                                DECLARE @TempRetNo NVARCHAR(50) = CONCAT('RET-', FORMAT(GETDATE(), 'yyyyMMdd'), '-', RIGHT('0000' + CAST(ABS(CHECKSUM(NEWID())) % 10000 AS VARCHAR(5)), 4));

                                INSERT INTO dbo.SalesReturn (SalesInvoiceId, CustomerId, ReturnNumber, ReturnDate, Reason, RefundAmount, Status, RefundMethodId, CreatedBy, UserId, CreatedDate)
                                VALUES (@SalesInvoiceId, @CustId, @TempRetNo, GETDATE(), @Reason, @RefundAmount, 'Approved', @ResolvedMethodId, @UserId, @UserId, GETDATE());

                                DECLARE @RetId BIGINT = CAST(SCOPE_IDENTITY() AS BIGINT);

                                UPDATE dbo.SalesReturn
                                SET ReturnNumber = CONCAT('RET-', RIGHT('00000' + CAST(@RetId AS VARCHAR(10)), 5))
                                WHERE SalesReturnId = @RetId;

                                INSERT INTO dbo.SalesReturnItem (SalesReturnId, SalesInvoiceItemId, ProductId, Quantity, ReturnCondition, RefundAmount)
                                VALUES (@RetId, NULLIF(@SalesInvoiceItemId, 0), @ProductId, @EffectiveQty, ISNULL(NULLIF(@ReturnCondition, ''), 'Good'), @RefundAmount);

                                DECLARE @RetItemId BIGINT = CAST(SCOPE_IDENTITY() AS BIGINT);

                                IF @EffectiveDeviceId IS NOT NULL
                                BEGIN
                                    INSERT INTO dbo.SalesReturnSerial (SalesReturnItemId, DeviceUnitId)
                                    VALUES (@RetItemId, @EffectiveDeviceId);

                                    UPDATE dbo.SalesItemSerial
                                    SET IsReturned = 1
                                    WHERE SalesInvoiceItemId = @SalesInvoiceItemId AND DeviceUnitId = @EffectiveDeviceId;

                                    UPDATE dbo.DeviceUnit
                                    SET CurrentStatus = CASE WHEN @ReturnCondition = 'Good' THEN 1 WHEN @ReturnCondition = 'Damaged' THEN 6 ELSE 4 END,
                                        Notes = CONCAT('Returned via ', CONCAT('RET-', RIGHT('00000' + CAST(@RetId AS VARCHAR(10)), 5)), ' (', @ReturnCondition, ')')
                                    WHERE DeviceUnitId = @EffectiveDeviceId;
                                END

                                IF @ReturnCondition = 'Good'
                                BEGIN
                                    IF EXISTS (SELECT 1 FROM dbo.StockBalance WHERE ProductId = @ProductId AND WarehouseId = 1)
                                        UPDATE dbo.StockBalance SET QuantityOnHand = QuantityOnHand + @EffectiveQty, LastUpdated = GETDATE() WHERE ProductId = @ProductId AND WarehouseId = 1;
                                    ELSE
                                        INSERT INTO dbo.StockBalance (ProductId, WarehouseId, QuantityOnHand, QuantityReserved, ReorderLevel) VALUES (@ProductId, 1, @EffectiveQty, 0, 5);
                                END

                                IF @RefundAmount > 0 AND @ResolvedMethodId IS NOT NULL
                                BEGIN
                                    INSERT INTO dbo.SalesReturnPayment (SalesReturnId, PaymentMethodId, Amount, PaymentDate)
                                    VALUES (@RetId, @ResolvedMethodId, @RefundAmount, GETDATE());
                                END

                                IF @CustId IS NOT NULL AND @DueAmt > 0
                                BEGIN
                                    DECLARE @DueReduction DECIMAL(18,2) = CASE WHEN @RefundAmount > @DueAmt THEN @DueAmt ELSE @RefundAmount END;
                                    UPDATE dbo.SalesInvoice
                                    SET DueAmount = DueAmount - @DueReduction,
                                        Status = CASE WHEN (DueAmount - @DueReduction) <= 0 THEN 'Returned' ELSE Status END
                                    WHERE SalesInvoiceId = @SalesInvoiceId;

                                    UPDATE dbo.Customer
                                    SET CurrentBalance = CASE WHEN CurrentBalance >= @DueReduction THEN CurrentBalance - @DueReduction ELSE 0 END
                                    WHERE CustomerId = @CustId;
                                END

                                COMMIT TRANSACTION;
                                SELECT CAST(1 AS BIT) AS Success, N'Sales return processed and inventory updated successfully.' AS Message, @RetId AS SalesReturnId;
                            END TRY
                            BEGIN CATCH
                                IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
                                SELECT CAST(0 AS BIT) AS Success, ERROR_MESSAGE() AS Message, CAST(0 AS BIGINT) AS SalesReturnId;
                            END CATCH
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 19. Business Report & Profit Analytics SP
                    using (var cmd = new SqlCommand(@"
                        CREATE OR ALTER PROCEDURE dbo.sp_GetBusinessReport
                            @StartDate DATETIME2 = NULL,
                            @EndDate DATETIME2 = NULL,
                            @UserId INT = NULL
                        AS
                        BEGIN
                            SET NOCOUNT ON;
                            DECLARE @From DATETIME2 = ISNULL(@StartDate, DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1));
                            DECLARE @To DATETIME2 = DATEADD(DAY, 1, CAST(ISNULL(@EndDate, CAST(GETDATE() AS DATE)) AS DATETIME2));

                            DECLARE @SalesRevenue DECIMAL(18,2) = (SELECT ISNULL(SUM(GrandTotal), 0) FROM dbo.SalesInvoice WHERE InvoiceDate >= @From AND InvoiceDate < @To AND Status <> 'Cancelled' AND (@UserId IS NULL OR UserId = @UserId));
                            DECLARE @SalesCount INT = (SELECT COUNT(1) FROM dbo.SalesInvoice WHERE InvoiceDate >= @From AND InvoiceDate < @To AND Status <> 'Cancelled' AND (@UserId IS NULL OR UserId = @UserId));
                            DECLARE @PurchaseTotal DECIMAL(18,2) = (SELECT ISNULL(SUM(GrandTotal), 0) FROM dbo.Purchase WHERE PurchaseDate >= @From AND PurchaseDate < @To AND (@UserId IS NULL OR UserId = @UserId));
                            DECLARE @ExpenseTotal DECIMAL(18,2) = (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Expense WHERE ExpenseDate >= @From AND ExpenseDate < @To AND (@UserId IS NULL OR UserId = @UserId));
                            DECLARE @ReturnsTotal DECIMAL(18,2) = (SELECT ISNULL(SUM(RefundAmount), 0) FROM dbo.SalesReturn WHERE ReturnDate >= @From AND ReturnDate < @To AND (@UserId IS NULL OR UserId = @UserId));
                            DECLARE @RepairRevenue DECIMAL(18,2) = (SELECT ISNULL(SUM(RepairCost), 0) FROM dbo.RepairJob WHERE ISNULL(IsDelete, 0) = 0 AND ReceivedDate >= @From AND ReceivedDate < @To AND Status IN ('Completed', 'Delivered') AND (@UserId IS NULL OR UserId = @UserId));
                            DECLARE @ReceivablesDue DECIMAL(18,2) = (SELECT ISNULL(SUM(CurrentBalance), 0) FROM dbo.Customer WHERE IsDelete = 0 AND CurrentBalance > 0 AND (@UserId IS NULL OR UserId = @UserId));

                            DECLARE @COGS DECIMAL(18,2) = (
                                SELECT ISNULL(SUM(
                                    CASE
                                        WHEN du.CostPrice IS NOT NULL THEN du.CostPrice
                                        ELSE ISNULL(lastCost.AvgUnitCost, CAST(ISNULL(p.Price, 0) AS DECIMAL(18,2)) * 0.85)
                                    END
                                ), 0)
                                FROM dbo.SalesInvoiceItem sii
                                INNER JOIN dbo.SalesInvoice si ON sii.SalesInvoiceId = si.SalesInvoiceId
                                INNER JOIN dbo.Product p ON sii.ProductId = p.ProductId
                                LEFT JOIN dbo.SalesItemSerial sis ON sii.SalesInvoiceItemId = sis.SalesInvoiceItemId AND sis.IsReturned = 0
                                LEFT JOIN dbo.DeviceUnit du ON sis.DeviceUnitId = du.DeviceUnitId
                                OUTER APPLY (
                                    SELECT TOP 1 pi.UnitCost AS AvgUnitCost FROM dbo.PurchaseItem pi WHERE pi.ProductId = sii.ProductId ORDER BY pi.PurchaseItemId DESC
                                ) lastCost
                                WHERE si.InvoiceDate >= @From AND si.InvoiceDate < @To
                                  AND si.Status <> 'Cancelled'
                                  AND (@UserId IS NULL OR si.UserId = @UserId)
                            );

                            -- Result Set 1: Financial Summary
                            SELECT
                                @SalesRevenue AS SalesRevenue,
                                @SalesCount AS SalesCount,
                                @COGS AS CostOfGoodsSold,
                                (@SalesRevenue - @ReturnsTotal - @COGS) AS GrossProfit,
                                @PurchaseTotal AS PurchaseTotal,
                                @ExpenseTotal AS ExpenseTotal,
                                @ReturnsTotal AS ReturnsTotal,
                                @RepairRevenue AS RepairRevenue,
                                ((@SalesRevenue - @ReturnsTotal + @RepairRevenue) - @COGS - @ExpenseTotal) AS NetProfit,
                                @ReceivablesDue AS CustomerDueReceivable;

                            -- Result Set 2: Low Stock Alert Items
                            SELECT
                                p.ProductId, p.[Name] AS ProductName, b.BrandName AS Brand, c.CategoryName AS Category,
                                ISNULL(sb.Qty, 0) AS QuantityOnHand, ISNULL(sb.ReorderLevel, 5) AS ReorderLevel,
                                CAST(ISNULL(p.Price, 0) AS DECIMAL(18,2)) AS SellingPrice
                            FROM dbo.Product p
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
                            OUTER APPLY (
                                SELECT SUM(sbal.QuantityOnHand) AS Qty, MAX(sbal.ReorderLevel) AS ReorderLevel
                                FROM dbo.StockBalance sbal WHERE sbal.ProductId = p.ProductId
                            ) sb
                            WHERE p.IsDelete = 0 AND p.IsActive = 1
                              AND (@UserId IS NULL OR p.UserId = @UserId)
                              AND ISNULL(sb.Qty, 0) <= ISNULL(sb.ReorderLevel, 5)
                            ORDER BY ISNULL(sb.Qty, 0) ASC, p.ProductId DESC;

                            -- Result Set 3: Top Selling Models
                            SELECT TOP 10
                                p.ProductId, p.[Name] AS ProductName, b.BrandName AS Brand,
                                SUM(sii.Quantity) AS UnitsSold,
                                SUM(sii.TotalAmount) AS TotalSales
                            FROM dbo.SalesInvoiceItem sii
                            INNER JOIN dbo.SalesInvoice si ON sii.SalesInvoiceId = si.SalesInvoiceId
                            INNER JOIN dbo.Product p ON sii.ProductId = p.ProductId
                            LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
                            WHERE si.InvoiceDate >= @From AND si.InvoiceDate < @To
                              AND si.Status <> 'Cancelled'
                              AND (@UserId IS NULL OR si.UserId = @UserId)
                            GROUP BY p.ProductId, p.[Name], b.BrandName
                            ORDER BY UnitsSold DESC, TotalSales DESC;

                            -- Result Set 4: Customer Outstanding Dues
                            SELECT TOP 20
                                c.CustomerId, c.CustomerName, c.Phone, c.CurrentBalance AS DueBalance
                            FROM dbo.Customer c
                            WHERE c.IsDelete = 0 AND c.CurrentBalance > 0
                              AND (@UserId IS NULL OR c.UserId = @UserId)
                            ORDER BY c.CurrentBalance DESC;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    _initialized = true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Database initialization error: {ex.Message}");
                }
            }
        }
    }
}
