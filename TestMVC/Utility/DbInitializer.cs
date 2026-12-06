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
                                    WarrantyEndDate = DATEADD(MONTH, 12, GETDATE())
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
                            FETCH NEXT @PageSize ROWS ONLY;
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
