-- ==========================================================
-- 1. Create Category Table
-- ==========================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Category')
BEGIN
    CREATE TABLE dbo.Category (
        CategoryId INT IDENTITY(1,1) PRIMARY KEY,
        CategoryName VARCHAR(100) NOT NULL UNIQUE,
        IsActive BIT NOT NULL DEFAULT 1,
        IsDelete BIT NOT NULL DEFAULT 0,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- ==========================================================
-- 2. Create Brand Table
-- ==========================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Brand')
BEGIN
    CREATE TABLE dbo.Brand (
        BrandId INT IDENTITY(1,1) PRIMARY KEY,
        BrandName VARCHAR(100) NOT NULL UNIQUE,
        IsActive BIT NOT NULL DEFAULT 1,
        IsDelete BIT NOT NULL DEFAULT 0,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- ==========================================================
-- 3. Populate Category and Brand from existing Product data
-- ==========================================================
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Category')
BEGIN
    INSERT INTO dbo.Category (CategoryName)
    SELECT DISTINCT LTRIM(RTRIM(Category))
    FROM dbo.Product
    WHERE Category IS NOT NULL AND LTRIM(RTRIM(Category)) <> ''
      AND LTRIM(RTRIM(Category)) NOT IN (SELECT CategoryName FROM dbo.Category);
END
GO

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Brand')
BEGIN
    INSERT INTO dbo.Brand (BrandName)
    SELECT DISTINCT LTRIM(RTRIM(Brand))
    FROM dbo.Product
    WHERE Brand IS NOT NULL AND LTRIM(RTRIM(Brand)) <> ''
      AND LTRIM(RTRIM(Brand)) NOT IN (SELECT BrandName FROM dbo.Brand);
END
GO

-- ==========================================================
-- 4. Add CategoryId, BrandId, IsActive, IsDelete to dbo.Product
-- ==========================================================
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'CategoryId')
BEGIN
    ALTER TABLE dbo.Product ADD CategoryId INT NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'BrandId')
BEGIN
    ALTER TABLE dbo.Product ADD BrandId INT NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'IsActive')
BEGIN
    ALTER TABLE dbo.Product ADD IsActive BIT NOT NULL CONSTRAINT DF_Product_IsActive DEFAULT 1;
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'IsDelete')
BEGIN
    ALTER TABLE dbo.Product ADD IsDelete BIT NOT NULL CONSTRAINT DF_Product_IsDelete DEFAULT 0;
END
GO

-- Ensure all NULL IsDelete/IsActive are sanitized to active non-deleted defaults
UPDATE dbo.Product SET IsDelete = 0 WHERE IsDelete IS NULL;
UPDATE dbo.Product SET IsActive = 1 WHERE IsActive IS NULL;
UPDATE dbo.Category SET IsDelete = 0 WHERE IsDelete IS NULL;
UPDATE dbo.Category SET IsActive = 1 WHERE IsActive IS NULL;
UPDATE dbo.Brand SET IsDelete = 0 WHERE IsDelete IS NULL;
UPDATE dbo.Brand SET IsActive = 1 WHERE IsActive IS NULL;
GO

-- ==========================================================
-- 5. Update CategoryId and BrandId values from existing strings
-- ==========================================================
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Category')
BEGIN
    UPDATE p
    SET p.CategoryId = c.CategoryId
    FROM dbo.Product p
    JOIN dbo.Category c ON LTRIM(RTRIM(p.Category)) = c.CategoryName
    WHERE p.CategoryId IS NULL;
END
GO

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Brand')
BEGIN
    UPDATE p
    SET p.BrandId = b.BrandId
    FROM dbo.Product p
    JOIN dbo.Brand b ON LTRIM(RTRIM(p.Brand)) = b.BrandName
    WHERE p.BrandId IS NULL;
END
GO

-- ==========================================================
-- 6. Drop old columns Category, Brand, DiscountedPrice
-- ==========================================================
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Category')
BEGIN
    ALTER TABLE dbo.Product DROP COLUMN Category;
END
GO

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'Brand')
BEGIN
    ALTER TABLE dbo.Product DROP COLUMN Brand;
END
GO

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'DiscountedPrice')
BEGIN
    ALTER TABLE dbo.Product DROP COLUMN DiscountedPrice;
END
GO

-- ==========================================================
-- 7. Stored Procedure: GetProduct (Paging & Search)
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.GetProduct
    @PageNumber INT,
    @PageSize INT,
    @SearchText VARCHAR(100) = NULL,
    @Category VARCHAR(100) = NULL,
    @Brand VARCHAR(100) = NULL,
    @Price DECIMAL(18,2) = NULL,
    @OrderBy VARCHAR(100) = NULL,
    @Order VARCHAR(10) = NULL,
    @TotalRecords INT OUTPUT, 
    @Message VARCHAR(100) OUTPUT,
    @Code INT OUTPUT  
AS
BEGIN
    SET NOCOUNT ON;

    DROP TABLE IF EXISTS #TempProduct;

    SET @OrderBy = NULLIF(LTRIM(RTRIM(@OrderBy)), '');
    SET @Order = UPPER(NULLIF(LTRIM(RTRIM(@Order)), ''));

    SELECT 
        p.ProductId,
        p.[Name],
        b.BrandName AS Brand,
        p.Price,
        c.CategoryName AS Category,
        p.CreatedDate,
        p.CategoryId,
        p.BrandId,
        ISNULL(p.IsActive, 1) AS IsActive
    INTO #TempProduct
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE ISNULL(p.IsDelete, 0) = 0 
      AND (@Price IS NULL OR p.Price <= @Price)
      AND (@Brand IS NULL OR b.BrandName = @Brand OR CAST(p.BrandId AS VARCHAR) = @Brand)
      AND (@Category IS NULL OR c.CategoryName = @Category OR CAST(p.CategoryId AS VARCHAR) = @Category)
      AND (
            @SearchText IS NULL 
            OR p.[Name] LIKE '%' + @SearchText + '%'
            OR b.BrandName LIKE '%' + @SearchText + '%'
            OR c.CategoryName LIKE '%' + @SearchText + '%'
      );

    SELECT @TotalRecords = COUNT(1) FROM #TempProduct;

    SELECT	
        ProductId,
        [Name],
        Brand,
        Price,
        Category,
        CreatedDate,
        CategoryId,
        BrandId,
        IsActive
    FROM #TempProduct
    ORDER BY ProductId DESC
    OFFSET (@PageNumber - 1) * @PageSize ROWS
    FETCH NEXT @PageSize ROWS ONLY;

    IF @TotalRecords > 0
    BEGIN
        SET @Message = 'Success';
        SET @Code = 0;
    END
    ELSE
    BEGIN
        SET @Message = 'No records found';
        SET @Code = 1;
    END

    DROP TABLE IF EXISTS #TempProduct;
END;
GO

-- ==========================================================
-- 8. Stored Procedure: AddProduct
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.AddProduct
    @Name VARCHAR(500),
    @BrandId INT,
    @CategoryId INT,
    @Price DECIMAL(18,2),
    @IsActive BIT = 1,
    @CreatedBY INT = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF @Name IS NULL OR LTRIM(RTRIM(@Name)) = ''
    BEGIN
        RAISERROR('Product Name is required.', 16, 1);
        RETURN;
    END

    IF @BrandId IS NULL OR @BrandId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandId = @BrandId AND IsDelete = 0)
    BEGIN
        RAISERROR('Please select a valid Brand.', 16, 1);
        RETURN;
    END

    IF @CategoryId IS NULL OR @CategoryId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryId = @CategoryId AND IsDelete = 0)
    BEGIN
        RAISERROR('Please select a valid Category.', 16, 1);
        RETURN;
    END

    IF @Price IS NULL OR @Price < 0
    BEGIN
        RAISERROR('Price must be greater than or equal to 0.', 16, 1);
        RETURN;
    END

    INSERT INTO dbo.Product (
        [Name],
        BrandId,
        CategoryId,
        Price,
        IsActive,
        IsDelete,
        CreatedBY,
        CreatedDate
    )
    VALUES (
        LTRIM(RTRIM(@Name)),
        @BrandId,
        @CategoryId,
        @Price,
        ISNULL(@IsActive, 1),
        0,
        ISNULL(@CreatedBY, 1),
        GETDATE()
    );
END;
GO

-- ==========================================================
-- 9. Stored Procedure: GetProductById
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.GetProductById
    @ProductId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        p.ProductId,
        p.[Name],
        p.BrandId,
        b.BrandName AS Brand,
        p.CategoryId,
        c.CategoryName AS Category,
        p.Price,
        p.IsActive,
        p.CreatedDate
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE p.ProductId = @ProductId
      AND p.IsDelete = 0;
END;
GO

-- ==========================================================
-- 10. Stored Procedure: UpdateProduct
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.UpdateProduct
    @ProductId INT,
    @Name VARCHAR(500),
    @BrandId INT,
    @CategoryId INT,
    @Price DECIMAL(18,2),
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductId = @ProductId AND IsDelete = 0)
    BEGIN
        RAISERROR('Product not found.', 16, 1);
        RETURN;
    END

    IF @Name IS NULL OR LTRIM(RTRIM(@Name)) = ''
    BEGIN
        RAISERROR('Product Name is required.', 16, 1);
        RETURN;
    END

    IF @BrandId IS NULL OR @BrandId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandId = @BrandId AND IsDelete = 0)
    BEGIN
        RAISERROR('Please select a valid Brand.', 16, 1);
        RETURN;
    END

    IF @CategoryId IS NULL OR @CategoryId <= 0 OR NOT EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryId = @CategoryId AND IsDelete = 0)
    BEGIN
        RAISERROR('Please select a valid Category.', 16, 1);
        RETURN;
    END

    IF @Price IS NULL OR @Price < 0
    BEGIN
        RAISERROR('Price must be greater than or equal to 0.', 16, 1);
        RETURN;
    END

    UPDATE dbo.Product
    SET [Name] = LTRIM(RTRIM(@Name)),
        BrandId = @BrandId,
        CategoryId = @CategoryId,
        Price = @Price,
        IsActive = ISNULL(@IsActive, IsActive)
    WHERE ProductId = @ProductId;
END;
GO

-- ==========================================================
-- 11. Stored Procedure: DeleteProduct (Soft Delete)
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.DeleteProduct
    @ProductId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductId = @ProductId AND IsDelete = 0)
    BEGIN
        RAISERROR('Product not found or already deleted.', 16, 1);
        RETURN;
    END

    UPDATE dbo.Product
    SET IsDelete = 1,
        IsActive = 0
    WHERE ProductId = @ProductId;
END;
GO

-- ==========================================================
-- 12. Category Stored Procedures (CRUD)
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.GetCategories
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryId, CategoryName, IsActive, CreatedDate
    FROM dbo.Category
    WHERE IsDelete = 0
    ORDER BY CategoryName ASC;
END;
GO

CREATE OR ALTER PROCEDURE dbo.GetCategoryById
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryId, CategoryName, IsActive, CreatedDate
    FROM dbo.Category
    WHERE CategoryId = @CategoryId AND IsDelete = 0;
END;
GO

CREATE OR ALTER PROCEDURE dbo.AddCategory
    @CategoryName VARCHAR(100),
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @CategoryName = LTRIM(RTRIM(@CategoryName));

    IF @CategoryName IS NULL OR @CategoryName = ''
    BEGIN
        RAISERROR('Category name is required.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryName = @CategoryName AND IsDelete = 0)
    BEGIN
        RAISERROR('A category with this name already exists.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryName = @CategoryName AND IsDelete = 1)
    BEGIN
        UPDATE dbo.Category
        SET IsDelete = 0, IsActive = ISNULL(@IsActive, 1), CreatedDate = GETDATE()
        WHERE CategoryName = @CategoryName;
    END
    ELSE
    BEGIN
        INSERT INTO dbo.Category (CategoryName, IsActive, IsDelete, CreatedDate)
        VALUES (@CategoryName, ISNULL(@IsActive, 1), 0, GETDATE());
    END
END;
GO

CREATE OR ALTER PROCEDURE dbo.UpdateCategory
    @CategoryId INT,
    @CategoryName VARCHAR(100),
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @CategoryName = LTRIM(RTRIM(@CategoryName));

    IF NOT EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryId = @CategoryId AND IsDelete = 0)
    BEGIN
        RAISERROR('Category not found.', 16, 1);
        RETURN;
    END

    IF @CategoryName IS NULL OR @CategoryName = ''
    BEGIN
        RAISERROR('Category name is required.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryName = @CategoryName AND CategoryId <> @CategoryId AND IsDelete = 0)
    BEGIN
        RAISERROR('Another category with this name already exists.', 16, 1);
        RETURN;
    END

    UPDATE dbo.Category
    SET CategoryName = @CategoryName,
        IsActive = ISNULL(@IsActive, IsActive)
    WHERE CategoryId = @CategoryId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.DeleteCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Category WHERE CategoryId = @CategoryId AND IsDelete = 0)
    BEGIN
        RAISERROR('Category not found or already deleted.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Product WHERE CategoryId = @CategoryId AND IsDelete = 0)
    BEGIN
        RAISERROR('Cannot delete this category because it is currently assigned to one or more active products.', 16, 1);
        RETURN;
    END

    UPDATE dbo.Category
    SET IsDelete = 1, IsActive = 0
    WHERE CategoryId = @CategoryId;
END;
GO

-- ==========================================================
-- 13. Brand Stored Procedures (CRUD)
-- ==========================================================
CREATE OR ALTER PROCEDURE dbo.GetBrands
AS
BEGIN
    SET NOCOUNT ON;
    SELECT BrandId, BrandName, IsActive, CreatedDate
    FROM dbo.Brand
    WHERE IsDelete = 0
    ORDER BY BrandName ASC;
END;
GO

CREATE OR ALTER PROCEDURE dbo.GetBrandById
    @BrandId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT BrandId, BrandName, IsActive, CreatedDate
    FROM dbo.Brand
    WHERE BrandId = @BrandId AND IsDelete = 0;
END;
GO

CREATE OR ALTER PROCEDURE dbo.AddBrand
    @BrandName VARCHAR(100),
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @BrandName = LTRIM(RTRIM(@BrandName));

    IF @BrandName IS NULL OR @BrandName = ''
    BEGIN
        RAISERROR('Brand name is required.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandName = @BrandName AND IsDelete = 0)
    BEGIN
        RAISERROR('A brand with this name already exists.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandName = @BrandName AND IsDelete = 1)
    BEGIN
        UPDATE dbo.Brand
        SET IsDelete = 0, IsActive = ISNULL(@IsActive, 1), CreatedDate = GETDATE()
        WHERE BrandName = @BrandName;
    END
    ELSE
    BEGIN
        INSERT INTO dbo.Brand (BrandName, IsActive, IsDelete, CreatedDate)
        VALUES (@BrandName, ISNULL(@IsActive, 1), 0, GETDATE());
    END
END;
GO

CREATE OR ALTER PROCEDURE dbo.UpdateBrand
    @BrandId INT,
    @BrandName VARCHAR(100),
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @BrandName = LTRIM(RTRIM(@BrandName));

    IF NOT EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandId = @BrandId AND IsDelete = 0)
    BEGIN
        RAISERROR('Brand not found.', 16, 1);
        RETURN;
    END

    IF @BrandName IS NULL OR @BrandName = ''
    BEGIN
        RAISERROR('Brand name is required.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandName = @BrandName AND BrandId <> @BrandId AND IsDelete = 0)
    BEGIN
        RAISERROR('Another brand with this name already exists.', 16, 1);
        RETURN;
    END

    UPDATE dbo.Brand
    SET BrandName = @BrandName,
        IsActive = ISNULL(@IsActive, IsActive)
    WHERE BrandId = @BrandId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.DeleteBrand
    @BrandId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Brand WHERE BrandId = @BrandId AND IsDelete = 0)
    BEGIN
        RAISERROR('Brand not found or already deleted.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Product WHERE BrandId = @BrandId AND IsDelete = 0)
    BEGIN
        RAISERROR('Cannot delete this brand because it is currently assigned to one or more active products.', 16, 1);
        RETURN;
    END

    UPDATE dbo.Brand
    SET IsDelete = 1, IsActive = 0
    WHERE BrandId = @BrandId;
END;
GO

-- ==========================================================
-- 10. Users Table for Secure Authentication
-- ==========================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    CREATE TABLE dbo.Users (
        UserId INT IDENTITY(1,1) PRIMARY KEY,
        Username NVARCHAR(100) NOT NULL UNIQUE,
        PasswordHash NVARCHAR(500) NOT NULL,
        PasswordSalt NVARCHAR(200) NOT NULL,
        MobileNumber NVARCHAR(20) NOT NULL,
        IsDelete BIT NOT NULL DEFAULT 0,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
        LastLoginDate DATETIME NULL
    );
END
ELSE
BEGIN
    -- Drop IsApproved column if previously present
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
    END
END
GO

-- ==========================================================
-- 11. Multi-Tenant User Scoping: Add UserId to Brand, Category, Product
-- ==========================================================
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Brand') AND name = 'UserId')
BEGIN
    ALTER TABLE dbo.Brand ADD UserId INT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Category') AND name = 'UserId')
BEGIN
    ALTER TABLE dbo.Category ADD UserId INT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Product') AND name = 'UserId')
BEGIN
    ALTER TABLE dbo.Product ADD UserId INT NULL;
END
GO

-- Backfill existing legacy records with UserId = 1 (primary/admin user)
UPDATE dbo.Brand SET UserId = 1 WHERE UserId IS NULL;
UPDATE dbo.Category SET UserId = 1 WHERE UserId IS NULL;
UPDATE dbo.Product SET UserId = ISNULL(CreatedBY, 1) WHERE UserId IS NULL;
GO



-- ==========================================================
-- 12. Stored Procedures Migration: Stored Procedures for All Repositories
-- Clean architecture: all inline SQL migrated to Stored Procedures
-- ==========================================================
USE Product;
GO

-- =========================================================================
-- 1. AUTH STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Users')
   AND NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'Email')
BEGIN
    ALTER TABLE dbo.Users ADD Email NVARCHAR(150) NULL;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'Email')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'UQ_Users_Email')
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UQ_Users_Email
    ON dbo.Users (Email)
    WHERE Email IS NOT NULL AND IsDelete = 0;
END
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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

    IF @NewUserId > 0
    BEGIN
        EXEC dbo.sp_EnsureUserPaymentMethods @UserId = @NewUserId;
        EXEC dbo.sp_EnsureUserExpenseCategories @UserId = @NewUserId;
    END

    SELECT @NewUserId AS UserId,
           CAST(1 AS BIT) AS Success,
           N'Registration successful! You can now sign in with your credentials.' AS Message;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_UpdateUserLastLogin
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users 
    SET LastLoginDate = GETDATE() 
    WHERE UserId = @UserId;
END;
GO

-- =========================================================================
-- 2. CUSTOMER STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetCustomers
    @Search NVARCHAR(100) = NULL,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        CustomerId,
        CustomerName,
        Phone,
        Email,
        GSTNumber,
        Address,
        OpeningBalance,
        CurrentBalance,
        IsActive,
        UserId,
        CreatedDate
    FROM dbo.Customer
    WHERE (CASE WHEN COL_LENGTH('dbo.Customer', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
      AND (@Search IS NULL 
           OR CustomerName LIKE '%' + @Search + '%' 
           OR Phone LIKE '%' + @Search + '%' 
           OR Email LIKE '%' + @Search + '%'
           OR GSTNumber LIKE '%' + @Search + '%')
    ORDER BY CustomerId DESC;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetCustomerById
    @Id BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        CustomerId,
        CustomerName,
        Phone,
        Email,
        GSTNumber,
        Address,
        OpeningBalance,
        CurrentBalance,
        IsActive,
        UserId,
        CreatedDate
    FROM dbo.Customer
    WHERE CustomerId = @Id
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
      AND (CASE WHEN COL_LENGTH('dbo.Customer', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetCustomerByPhone
    @Phone NVARCHAR(50),
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 1
        CustomerId,
        CustomerName,
        Phone,
        Email,
        GSTNumber,
        Address,
        OpeningBalance,
        CurrentBalance,
        IsActive,
        UserId,
        CreatedDate
    FROM dbo.Customer
    WHERE Phone = LTRIM(RTRIM(@Phone))
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
      AND (CASE WHEN COL_LENGTH('dbo.Customer', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_SaveCustomer
    @CustomerId BIGINT = 0,
    @CustomerName NVARCHAR(150),
    @Phone NVARCHAR(50),
    @Email NVARCHAR(150) = NULL,
    @GSTNumber NVARCHAR(50) = NULL,
    @Address NVARCHAR(500) = NULL,
    @OpeningBalance DECIMAL(18,2) = 0,
    @IsActive BIT = 1,
    @UserId INT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF @CustomerId <= 0
    BEGIN
        INSERT INTO dbo.Customer (CustomerName, Phone, Email, GSTNumber, Address, OpeningBalance, CurrentBalance, IsActive, IsDelete, UserId, CreatedDate)
        VALUES (@CustomerName, @Phone, @Email, @GSTNumber, @Address, @OpeningBalance, @OpeningBalance, @IsActive, 0, @UserId, GETDATE());
        SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS CustomerId;
    END
    ELSE
    BEGIN
        UPDATE dbo.Customer
        SET CustomerName = @CustomerName,
            Phone = @Phone,
            Email = @Email,
            GSTNumber = @GSTNumber,
            Address = @Address,
            OpeningBalance = @OpeningBalance,
            CurrentBalance = ISNULL(CurrentBalance, @OpeningBalance),
            IsActive = @IsActive
        WHERE CustomerId = @CustomerId
          AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);
        SELECT @CustomerId AS CustomerId;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_ToggleCustomerStatus
    @Id BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Customer 
    SET IsActive = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END 
    WHERE CustomerId = @Id
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

    SELECT IsActive FROM dbo.Customer WHERE CustomerId = @Id;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetCustomerCount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(1) 
    FROM dbo.Customer 
    WHERE (CASE WHEN COL_LENGTH('dbo.Customer', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
END;
GO

-- =========================================================================
-- 3. SUPPLIER STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
    WHERE (CASE WHEN COL_LENGTH('dbo.Supplier', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
      AND (@Search IS NULL 
           OR SupplierName LIKE '%' + @Search + '%' 
           OR Phone LIKE '%' + @Search + '%' 
           OR ContactPerson LIKE '%' + @Search + '%'
           OR GSTNumber LIKE '%' + @Search + '%')
    ORDER BY SupplierId DESC;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
      AND (CASE WHEN COL_LENGTH('dbo.Supplier', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_ToggleSupplierStatus
    @Id BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Supplier 
    SET IsActive = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END 
    WHERE SupplierId = @Id
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);

    SELECT IsActive FROM dbo.Supplier WHERE SupplierId = @Id;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetSupplierCount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(1) 
    FROM dbo.Supplier 
    WHERE (CASE WHEN COL_LENGTH('dbo.Supplier', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
END;
GO

-- =========================================================================
-- 4. BRAND STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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

    -- Result Set 1: Total Matching Records Count
    SELECT COUNT(1) AS TotalRecords
    FROM dbo.Brand b
    WHERE (CASE WHEN COL_LENGTH('dbo.Brand', 'IsDelete') IS NOT NULL THEN ISNULL(b.IsDelete, 0) ELSE 0 END) = 0
      AND (@IsActive IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'IsActive') IS NOT NULL THEN ISNULL(b.IsActive, 1) ELSE 1 END) = @IsActive)
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(b.UserId, 1) ELSE 1 END) = @UserId)
      AND (@SearchText IS NULL OR b.BrandName LIKE '%' + @SearchText + '%');

    -- Result Set 2: Paged Brand Records
    SELECT 
        b.BrandId,
        b.BrandName,
        b.ImageUrl,
        (CASE WHEN COL_LENGTH('dbo.Brand', 'IsActive') IS NOT NULL THEN ISNULL(b.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN b.UserId ELSE 1 END) AS UserId,
        b.CreatedDate
    FROM dbo.Brand b
    WHERE (CASE WHEN COL_LENGTH('dbo.Brand', 'IsDelete') IS NOT NULL THEN ISNULL(b.IsDelete, 0) ELSE 0 END) = 0
      AND (@IsActive IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'IsActive') IS NOT NULL THEN ISNULL(b.IsActive, 1) ELSE 1 END) = @IsActive)
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(b.UserId, 1) ELSE 1 END) = @UserId)
      AND (@SearchText IS NULL OR b.BrandName LIKE '%' + @SearchText + '%')
    ORDER BY b.BrandId DESC
    OFFSET @Offset ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
        (CASE WHEN COL_LENGTH('dbo.Brand', 'IsActive') IS NOT NULL THEN ISNULL(b.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN b.UserId ELSE 1 END) AS UserId,
        b.CreatedDate
    FROM dbo.Brand b
    WHERE b.BrandId = @BrandId
      AND (CASE WHEN COL_LENGTH('dbo.Brand', 'IsDelete') IS NOT NULL THEN ISNULL(b.IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(b.UserId, 1) ELSE 1 END) = @UserId);
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_ToggleBrandStatus
    @Id INT,
    @IsActive BIT = NULL,
    @UserId INT = NULL,
    @NewStatus BIT OUTPUT,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;
    SET @NewStatus = 0;

    IF @IsActive IS NOT NULL
        SET @NewStatus = @IsActive;
    ELSE
    BEGIN
        DECLARE @CurrVal BIT = 1;
        SELECT @CurrVal = ISNULL(IsActive, 1) FROM dbo.Brand WHERE BrandId = @Id;
        SET @NewStatus = CASE WHEN @CurrVal = 1 THEN 0 ELSE 1 END;
    END

    UPDATE dbo.Brand 
    SET IsActive = @NewStatus 
    WHERE BrandId = @Id
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(UserId, @UserId) ELSE @UserId END) = @UserId);

    IF @@ROWCOUNT > 0
    BEGIN
        SET @Success = 1;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_DeleteBrand
    @Id INT,
    @UserId INT = NULL,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;

    UPDATE dbo.Brand 
    SET IsDelete = 1, IsActive = 0 
    WHERE BrandId = @Id
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(UserId, @UserId) ELSE @UserId END) = @UserId);

    IF @@ROWCOUNT > 0
    BEGIN
        SET @Success = 1;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetActiveBrandCount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(1) 
    FROM dbo.Brand 
    WHERE (CASE WHEN COL_LENGTH('dbo.Brand', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (CASE WHEN COL_LENGTH('dbo.Brand', 'IsActive') IS NOT NULL THEN ISNULL(IsActive, 1) ELSE 1 END) = 1
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(UserId, 1) ELSE 1 END) = @UserId);
END;
GO

-- =========================================================================
-- 5. CATEGORY STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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

    -- Result Set 1: Total Matching Records Count
    SELECT COUNT(1) AS TotalRecords
    FROM dbo.Category c
    WHERE (CASE WHEN COL_LENGTH('dbo.Category', 'IsDelete') IS NOT NULL THEN ISNULL(c.IsDelete, 0) ELSE 0 END) = 0
      AND (@IsActive IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'IsActive') IS NOT NULL THEN ISNULL(c.IsActive, 1) ELSE 1 END) = @IsActive)
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(c.UserId, 1) ELSE 1 END) = @UserId)
      AND (@SearchText IS NULL OR c.CategoryName LIKE '%' + @SearchText + '%');

    -- Result Set 2: Paged Category Records
    SELECT 
        c.CategoryId,
        c.CategoryName,
        c.ImageUrl,
        (CASE WHEN COL_LENGTH('dbo.Category', 'IsActive') IS NOT NULL THEN ISNULL(c.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN c.UserId ELSE 1 END) AS UserId,
        c.CreatedDate
    FROM dbo.Category c
    WHERE (CASE WHEN COL_LENGTH('dbo.Category', 'IsDelete') IS NOT NULL THEN ISNULL(c.IsDelete, 0) ELSE 0 END) = 0
      AND (@IsActive IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'IsActive') IS NOT NULL THEN ISNULL(c.IsActive, 1) ELSE 1 END) = @IsActive)
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(c.UserId, 1) ELSE 1 END) = @UserId)
      AND (@SearchText IS NULL OR c.CategoryName LIKE '%' + @SearchText + '%')
    ORDER BY c.CategoryId DESC
    OFFSET @Offset ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
        (CASE WHEN COL_LENGTH('dbo.Category', 'IsActive') IS NOT NULL THEN ISNULL(c.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN c.UserId ELSE 1 END) AS UserId,
        c.CreatedDate
    FROM dbo.Category c
    WHERE c.CategoryId = @CategoryId
      AND (CASE WHEN COL_LENGTH('dbo.Category', 'IsDelete') IS NOT NULL THEN ISNULL(c.IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(c.UserId, 1) ELSE 1 END) = @UserId);
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_ToggleCategoryStatus
    @Id INT,
    @IsActive BIT = NULL,
    @UserId INT = NULL,
    @NewStatus BIT OUTPUT,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;
    SET @NewStatus = 0;

    IF @IsActive IS NOT NULL
        SET @NewStatus = @IsActive;
    ELSE
    BEGIN
        DECLARE @CurrVal BIT = 1;
        SELECT @CurrVal = ISNULL(IsActive, 1) FROM dbo.Category WHERE CategoryId = @Id;
        SET @NewStatus = CASE WHEN @CurrVal = 1 THEN 0 ELSE 1 END;
    END

    UPDATE dbo.Category 
    SET IsActive = @NewStatus 
    WHERE CategoryId = @Id
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(UserId, @UserId) ELSE @UserId END) = @UserId);

    IF @@ROWCOUNT > 0
    BEGIN
        SET @Success = 1;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_DeleteCategory
    @Id INT,
    @UserId INT = NULL,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;

    UPDATE dbo.Category 
    SET IsDelete = 1, IsActive = 0 
    WHERE CategoryId = @Id
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(UserId, @UserId) ELSE @UserId END) = @UserId);

    IF @@ROWCOUNT > 0
    BEGIN
        SET @Success = 1;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetActiveCategoryCount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(1) 
    FROM dbo.Category 
    WHERE (CASE WHEN COL_LENGTH('dbo.Category', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (CASE WHEN COL_LENGTH('dbo.Category', 'IsActive') IS NOT NULL THEN ISNULL(IsActive, 1) ELSE 1 END) = 1
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(UserId, 1) ELSE 1 END) = @UserId);
END;
GO

-- =========================================================================
-- 6. PRODUCT STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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

    -- Result Set 1: Total Count
    SELECT COUNT(1) AS TotalRecords
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE (CASE WHEN COL_LENGTH('dbo.Product', 'IsDelete') IS NOT NULL THEN ISNULL(p.IsDelete, 0) ELSE 0 END) = 0
      AND (@BrandId IS NULL OR p.BrandId = @BrandId)
      AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
      AND (@IsActive IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'IsActive') IS NOT NULL THEN ISNULL(p.IsActive, 1) ELSE 1 END) = @IsActive)
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) ELSE ISNULL(p.CreatedBY, 1) END) = @UserId)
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

    -- Result Set 2: Paged Products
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
        (CASE WHEN COL_LENGTH('dbo.Product', 'IsActive') IS NOT NULL THEN ISNULL(p.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN p.UserId ELSE p.CreatedBY END) AS UserId,
        p.CreatedDate
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE (CASE WHEN COL_LENGTH('dbo.Product', 'IsDelete') IS NOT NULL THEN ISNULL(p.IsDelete, 0) ELSE 0 END) = 0
      AND (@BrandId IS NULL OR p.BrandId = @BrandId)
      AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
      AND (@IsActive IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'IsActive') IS NOT NULL THEN ISNULL(p.IsActive, 1) ELSE 1 END) = @IsActive)
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) ELSE ISNULL(p.CreatedBY, 1) END) = @UserId)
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
        (CASE WHEN COL_LENGTH('dbo.Product', 'IsActive') IS NOT NULL THEN ISNULL(p.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN p.UserId ELSE p.CreatedBY END) AS UserId,
        p.CreatedDate
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE p.ProductId = @ProductId
      AND (CASE WHEN COL_LENGTH('dbo.Product', 'IsDelete') IS NOT NULL THEN ISNULL(p.IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) ELSE ISNULL(p.CreatedBY, 1) END) = @UserId);
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_ToggleProductStatus
    @Id INT,
    @IsActive BIT = NULL,
    @UserId INT = NULL,
    @NewStatus BIT OUTPUT,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;
    SET @NewStatus = 0;

    IF @IsActive IS NOT NULL
        SET @NewStatus = @IsActive;
    ELSE
    BEGIN
        DECLARE @CurrVal BIT = 1;
        SELECT @CurrVal = ISNULL(IsActive, 1) FROM dbo.Product WHERE ProductId = @Id;
        SET @NewStatus = CASE WHEN @CurrVal = 1 THEN 0 ELSE 1 END;
    END

    UPDATE dbo.Product 
    SET IsActive = @NewStatus 
    WHERE ProductId = @Id
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(UserId, @UserId) ELSE @UserId END) = @UserId);

    IF @@ROWCOUNT > 0
    BEGIN
        SET @Success = 1;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_DeleteProduct
    @Id INT,
    @UserId INT = NULL,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;

    UPDATE dbo.Product 
    SET IsDelete = 1, IsActive = 0 
    WHERE ProductId = @Id
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(UserId, @UserId) ELSE @UserId END) = @UserId);

    IF @@ROWCOUNT > 0
    BEGIN
        SET @Success = 1;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetActiveProductCount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(1) 
    FROM dbo.Product 
    WHERE (CASE WHEN COL_LENGTH('dbo.Product', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0
      AND (CASE WHEN COL_LENGTH('dbo.Product', 'IsActive') IS NOT NULL THEN ISNULL(IsActive, 1) ELSE 1 END) = 1
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(UserId, 1) ELSE 1 END) = @UserId);
END;
GO

-- =========================================================================
-- 7. DEVICE UNIT / INVENTORY STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_UpdateDeviceStatus
    @Id BIGINT,
    @Status TINYINT,
    @Notes NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.DeviceUnit
    SET CurrentStatus = @Status,
        Notes = COALESCE(@Notes, Notes)
    WHERE DeviceUnitId = @Id;

    SELECT CAST(@@ROWCOUNT AS INT) AS Result;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetTotalStockValue
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ISNULL(SUM(ISNULL(du.CostPrice, CAST(p.Price AS DECIMAL(18,2)))), 0)
    FROM dbo.DeviceUnit du
    LEFT JOIN dbo.Product p ON du.ProductId = p.ProductId
    WHERE du.CurrentStatus = 1
      AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
END;
GO

-- =========================================================================
-- 8. EXPENSE & EXPENSE CATEGORY STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
    SELECT 
        e.ExpenseId,
        e.ExpenseCategoryId,
        ec.CategoryName,
        e.BranchId,
        e.ExpenseDate,
        e.Amount,
        e.Description,
        e.PaymentMethodId,
        pm.MethodName AS PaymentMethodName,
        e.UserId,
        e.CreatedBy,
        e.CreatedDate
    FROM dbo.Expense e
    LEFT JOIN dbo.ExpenseCategory ec ON e.ExpenseCategoryId = ec.ExpenseCategoryId
    LEFT JOIN dbo.PaymentMethod pm ON e.PaymentMethodId = pm.PaymentMethodId
    WHERE (@UserId IS NULL OR ISNULL(e.UserId, ISNULL(e.CreatedBy, 1)) = @UserId)
      AND (@Year IS NULL OR YEAR(e.ExpenseDate) = @Year)
      AND (@Month IS NULL OR MONTH(e.ExpenseDate) = @Month)
      AND (@PaymentMethodId IS NULL OR e.PaymentMethodId = @PaymentMethodId)
      AND (@Search IS NULL 
           OR e.Description LIKE '%' + @Search + '%' 
           OR ec.CategoryName LIKE '%' + @Search + '%')
    ORDER BY 
        CASE WHEN @SortBy = 'amount' AND LOWER(ISNULL(@SortOrder, '')) = 'asc' THEN e.Amount END ASC,
        CASE WHEN @SortBy = 'amount' AND LOWER(ISNULL(@SortOrder, '')) <> 'asc' THEN e.Amount END DESC,
        CASE WHEN @SortBy = 'date' AND LOWER(ISNULL(@SortOrder, '')) = 'asc' THEN e.ExpenseDate END ASC,
        CASE WHEN @SortBy = 'date' AND LOWER(ISNULL(@SortOrder, '')) <> 'asc' THEN e.ExpenseDate END DESC,
        CASE WHEN @SortBy IS NULL OR (@SortBy <> 'amount' AND @SortBy <> 'date') THEN e.ExpenseDate END DESC,
        e.ExpenseId DESC;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetExpenseById
    @ExpenseId BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        e.ExpenseId,
        e.ExpenseCategoryId,
        ec.CategoryName,
        e.BranchId,
        e.ExpenseDate,
        e.Amount,
        e.Description,
        e.PaymentMethodId,
        pm.MethodName AS PaymentMethodName,
        e.UserId,
        e.CreatedBy,
        e.CreatedDate
    FROM dbo.Expense e
    LEFT JOIN dbo.ExpenseCategory ec ON e.ExpenseCategoryId = ec.ExpenseCategoryId
    LEFT JOIN dbo.PaymentMethod pm ON e.PaymentMethodId = pm.PaymentMethodId
    WHERE e.ExpenseId = @ExpenseId
      AND (@UserId IS NULL OR ISNULL(e.UserId, ISNULL(e.CreatedBy, 1)) = @UserId);
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
            -- User does not own the provided PM, check if 0 was passed or invalid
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_DeleteExpense
    @ExpenseId BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.Expense 
    WHERE ExpenseId = @ExpenseId
      AND (@UserId IS NULL OR ISNULL(UserId, ISNULL(CreatedBy, 1)) = @UserId);

    SELECT CAST(@@ROWCOUNT AS INT) AS Result;
END;
GO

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
    UPDATE dbo.ExpenseCategory SET UserId = 1 WHERE UserId IS NULL;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

-- =========================================================================
-- 9. PURCHASE STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetPurchases
    @Search NVARCHAR(100) = NULL,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        p.PurchaseId,
        p.SupplierId,
        s.SupplierName,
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
    WHERE (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBy, 1)) = @UserId)
      AND (@Search IS NULL 
           OR p.InvoiceNumber LIKE '%' + @Search + '%' 
           OR s.SupplierName LIKE '%' + @Search + '%')
    ORDER BY p.PurchaseId DESC;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetPurchaseById
    @PurchaseId BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    -- Result Set 1: Purchase Header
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

    -- Result Set 2: Purchase Items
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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

    -- Update or Insert StockBalance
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

-- =========================================================================
-- 10. SALES & PAYMENT METHOD STORED PROCEDURES
-- =========================================================================

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetSalesInvoices
    @Search NVARCHAR(100) = NULL,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        s.SalesInvoiceId,
        s.BranchId,
        s.CustomerId,
        ISNULL(c.CustomerName, 'Walk-in Customer') AS CustomerName,
        c.Phone AS CustomerPhone,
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
    WHERE (@UserId IS NULL OR ISNULL(s.UserId, ISNULL(s.CreatedBy, 1)) = @UserId)
      AND (@Search IS NULL 
           OR s.InvoiceNumber LIKE '%' + @Search + '%' 
           OR c.CustomerName LIKE '%' + @Search + '%'
           OR c.Phone LIKE '%' + @Search + '%')
    ORDER BY s.SalesInvoiceId DESC;
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetSalesInvoiceById
    @InvoiceId BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    -- Result Set 1: Header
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

    -- Result Set 2: Items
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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

    -- Decrement StockBalance
    UPDATE dbo.StockBalance
    SET QuantityOnHand = CASE WHEN QuantityOnHand >= @Quantity THEN QuantityOnHand - @Quantity ELSE 0 END
    WHERE ProductId = @ProductId AND WarehouseId = 1;

    -- If DeviceUnitId is provided (tracked mobile phone)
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_UpdateCustomerBalance
    @CustomerId BIGINT,
    @DueAmount DECIMAL(18,2)
AS
BEGIN
    SET NOCOUNT ON;
    IF @DueAmount > 0
    BEGIN
        UPDATE dbo.Customer
        SET CurrentBalance = CurrentBalance + @DueAmount
        WHERE CustomerId = @CustomerId;
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_EnsureUserPaymentMethods
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF @UserId <= 0 RETURN;

    IF NOT EXISTS (SELECT 1 FROM dbo.PaymentMethod WHERE UserId = @UserId)
    BEGIN
        INSERT INTO dbo.PaymentMethod (MethodName, IsActive, IsDelete, UserId)
        VALUES 
            ('Cash', 1, 0, @UserId),
            ('UPI', 1, 0, @UserId),
            ('Google Pay', 1, 0, @UserId),
            ('PhonePe', 1, 0, @UserId),
            ('Paytm', 1, 0, @UserId),
            ('Credit/Debit Card', 1, 0, @UserId),
            ('Bank Transfer', 1, 0, @UserId),
            ('Customer Credit', 1, 0, @UserId);
    END
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetPaymentMethodById
    @PaymentMethodId INT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PaymentMethodId, MethodName, IsActive, UserId
    FROM dbo.PaymentMethod
    WHERE PaymentMethodId = @PaymentMethodId
      AND ISNULL(IsDelete, 0) = 0
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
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
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetTodaySalesAmount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ISNULL(SUM(GrandTotal), 0)
    FROM dbo.SalesInvoice s
    WHERE CAST(InvoiceDate AS DATE) = CAST(GETDATE() AS DATE)
      AND Status != 'Cancelled'
      AND (@UserId IS NULL OR ISNULL(s.UserId, ISNULL(s.CreatedBy, 1)) = @UserId);
END;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER PROCEDURE dbo.sp_GetRecentSalesInvoices
    @Count INT = 5,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET @Count = CASE WHEN @Count > 0 THEN @Count ELSE 5 END;

    SELECT TOP (@Count)
        s.SalesInvoiceId,
        s.InvoiceNumber,
        s.InvoiceDate,
        s.GrandTotal,
        s.PaidAmount,
        s.DueAmount,
        s.Status,
        ISNULL(c.CustomerName, 'Walk-in Customer') AS CustomerName,
        ISNULL(c.Phone, '-') AS CustomerPhone
    FROM dbo.SalesInvoice s
    LEFT JOIN dbo.Customer c ON s.CustomerId = c.CustomerId
    WHERE (@UserId IS NULL OR ISNULL(s.UserId, ISNULL(s.CreatedBy, 1)) = @UserId)
    ORDER BY s.SalesInvoiceId DESC;
END;
GO

-- =========================================================================
-- 11. DROP ALL FOREIGN KEY CONSTRAINTS (RELATIONSHIPS MANAGED VIA JOINS & SPs)
-- =========================================================================
DECLARE @dropFkSql NVARCHAR(MAX) = N'';
SELECT @dropFkSql += N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id))
                  + N'.' + QUOTENAME(OBJECT_NAME(parent_object_id))
                  + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';' + CHAR(13)
FROM sys.foreign_keys;

IF LEN(@dropFkSql) > 0
BEGIN
    EXEC sp_executesql @dropFkSql;
END;
GO
