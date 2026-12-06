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
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 3c. Ensure Auth Stored Procedures exist and support both Username/Email login & Registration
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

                            SELECT TOP 1 UserId, Username, UserPassword, MobileNumber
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

                    // 7. Ensure Product.Size allows NULL (Size is not required)
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'Size' AND IS_NULLABLE = 'NO')
                        BEGIN
                            ALTER TABLE dbo.Product ALTER COLUMN Size VARCHAR(500) NULL;
                        END;", connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 8. Ensure Image and ImageUrl columns exist on Brand, Category, Product tables
                    using (var cmd = new SqlCommand(@"
                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Brand')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'Image')
                                ALTER TABLE dbo.Brand ADD [Image] NVARCHAR(500) NULL;
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'ImageUrl')
                                ALTER TABLE dbo.Brand ADD ImageUrl NVARCHAR(500) NULL;
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Category')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'Image')
                                ALTER TABLE dbo.Category ADD [Image] NVARCHAR(500) NULL;
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'ImageUrl')
                                ALTER TABLE dbo.Category ADD ImageUrl NVARCHAR(500) NULL;
                        END;

                        IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Product')
                        BEGIN
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Image')
                                ALTER TABLE dbo.Product ADD [Image] NVARCHAR(500) NULL;
                            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'ImageUrl')
                                ALTER TABLE dbo.Product ADD ImageUrl NVARCHAR(500) NULL;
                        END;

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
