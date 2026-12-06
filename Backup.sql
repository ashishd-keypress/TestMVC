/* ============================================================================
   Complete Self-Contained SQL Server Database Backup Script
   Database        : [Product]
   Generated On    : 2026-12-02 09:55:12 +05:30
   Compatibility   : 160 (auto-adapts if target SQL Server is older)
   Collation       : SQL_Latin1_General_CP1_CI_AS
   Tables          : 39
   Stored Procs    : 83
   Foreign Keys    : 46
   Indexes         : 48
   ============================================================================
   HOW TO RESTORE ON ANOTHER PC:
   1. Open SQL Server Management Studio (SSMS) or Azure Data Studio.
   2. Connect to your target SQL Server instance.
   3. Open this Backup.sql file and execute the entire script (F5),
      OR run via command line:
      sqlcmd -S . -E -i "Backup.sql"
   ============================================================================ */

SET NOCOUNT ON;
GO

USE [master];
GO

-- Guard: Prevent accidental overwrite if [Product] already exists
IF DB_ID(N'Product') IS NOT NULL
BEGIN
    RAISERROR(N'Database [Product] already exists on this server. Drop or rename the existing database first before running this backup script.', 16, 1);
    SET NOEXEC ON;
END
GO

-- ============================================================================
-- 1. CREATE DATABASE & CONFIGURE DATABASE SETTINGS
-- ============================================================================
DECLARE @DataPath NVARCHAR(512) = CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS NVARCHAR(512));
DECLARE @LogPath  NVARCHAR(512) = CAST(SERVERPROPERTY('InstanceDefaultLogPath')  AS NVARCHAR(512));

IF @DataPath IS NULL OR LTRIM(RTRIM(@DataPath)) = N''
BEGIN
    SELECT TOP 1 @DataPath = LEFT(physical_name, LEN(physical_name) - CHARINDEX(N'\', REVERSE(physical_name)) + 1)
    FROM sys.master_files WHERE database_id = 1 AND type = 0;
END
IF @LogPath IS NULL OR LTRIM(RTRIM(@LogPath)) = N''
BEGIN
    SELECT TOP 1 @LogPath = LEFT(physical_name, LEN(physical_name) - CHARINDEX(N'\', REVERSE(physical_name)) + 1)
    FROM sys.master_files WHERE database_id = 1 AND type = 1;
END

IF RIGHT(@DataPath, 1) NOT IN (N'\', N'/') SET @DataPath += N'\';
IF RIGHT(@LogPath, 1)  NOT IN (N'\', N'/') SET @LogPath  += N'\';

DECLARE @MajorVer INT = CAST(SERVERPROPERTY('ProductMajorVersion') AS INT);
DECLARE @CreateDbSql NVARCHAR(MAX) = N'
CREATE DATABASE [Product]
 CONTAINMENT = NONE
 ON PRIMARY
( NAME = N''Product'', FILENAME = N''' + REPLACE(@DataPath, '''', '''''') + N'Product.mdf'', SIZE = 73728KB, MAXSIZE = UNLIMITED, FILEGROWTH = 65536KB )
 LOG ON
( NAME = N''Product_log'', FILENAME = N''' + REPLACE(@LogPath, '''', '''''') + N'Product_log.ldf'', SIZE = 73728KB, MAXSIZE = 2048GB, FILEGROWTH = 65536KB )
 COLLATE SQL_Latin1_General_CP1_CI_AS';

IF @MajorVer >= 16
    SET @CreateDbSql += N' WITH CATALOG_COLLATION = DATABASE_DEFAULT, LEDGER = OFF;';
ELSE IF @MajorVer >= 15
    SET @CreateDbSql += N' WITH CATALOG_COLLATION = DATABASE_DEFAULT;';
ELSE
    SET @CreateDbSql += N';';

EXEC sp_executesql @CreateDbSql;
GO

IF DB_ID(N'Product') IS NOT NULL
BEGIN
    DECLARE @MajorVer2 INT = CAST(SERVERPROPERTY('ProductMajorVersion') AS INT);
    DECLARE @Compat INT = CASE WHEN @MajorVer2 * 10 < 160 THEN @MajorVer2 * 10 ELSE 160 END;
    DECLARE @CompatSql NVARCHAR(200) = N'ALTER DATABASE [Product] SET COMPATIBILITY_LEVEL = ' + CAST(@Compat AS NVARCHAR(10)) + N';';
    EXEC sp_executesql @CompatSql;
END
GO
IF (1 = FULLTEXTSERVICEPROPERTY('IsFullTextInstalled'))
BEGIN
    EXEC [Product].[dbo].[sp_fulltext_database] @action = 'enable';
END
GO

ALTER DATABASE [Product] SET ANSI_NULL_DEFAULT OFF;
ALTER DATABASE [Product] SET ANSI_NULLS OFF;
ALTER DATABASE [Product] SET ANSI_PADDING OFF;
ALTER DATABASE [Product] SET ANSI_WARNINGS OFF;
ALTER DATABASE [Product] SET ARITHABORT OFF;
ALTER DATABASE [Product] SET AUTO_CLOSE OFF;
ALTER DATABASE [Product] SET AUTO_SHRINK OFF;
ALTER DATABASE [Product] SET AUTO_CREATE_STATISTICS ON;
ALTER DATABASE [Product] SET AUTO_UPDATE_STATISTICS ON;
ALTER DATABASE [Product] SET AUTO_UPDATE_STATISTICS_ASYNC OFF;
ALTER DATABASE [Product] SET CURSOR_CLOSE_ON_COMMIT OFF;
ALTER DATABASE [Product] SET CURSOR_DEFAULT GLOBAL;
ALTER DATABASE [Product] SET CONCAT_NULL_YIELDS_NULL OFF;
ALTER DATABASE [Product] SET NUMERIC_ROUNDABORT OFF;
ALTER DATABASE [Product] SET QUOTED_IDENTIFIER OFF;
ALTER DATABASE [Product] SET RECURSIVE_TRIGGERS OFF;
ALTER DATABASE [Product] SET DISABLE_BROKER;
ALTER DATABASE [Product] SET DATE_CORRELATION_OPTIMIZATION OFF;
ALTER DATABASE [Product] SET TRUSTWORTHY OFF;
ALTER DATABASE [Product] SET ALLOW_SNAPSHOT_ISOLATION OFF;
ALTER DATABASE [Product] SET PARAMETERIZATION SIMPLE;
ALTER DATABASE [Product] SET READ_COMMITTED_SNAPSHOT OFF;
ALTER DATABASE [Product] SET HONOR_BROKER_PRIORITY OFF;
ALTER DATABASE [Product] SET RECOVERY FULL;
ALTER DATABASE [Product] SET MULTI_USER;
ALTER DATABASE [Product] SET PAGE_VERIFY CHECKSUM;
ALTER DATABASE [Product] SET DB_CHAINING OFF;
ALTER DATABASE [Product] SET TARGET_RECOVERY_TIME = 60 SECONDS;
ALTER DATABASE [Product] SET DELAYED_DURABILITY = DISABLED;
GO

IF CAST(SERVERPROPERTY('ProductMajorVersion') AS INT) >= 15
BEGIN
    EXEC(N'ALTER DATABASE [Product] SET ACCELERATED_DATABASE_RECOVERY = OFF;');
END
GO

IF CAST(SERVERPROPERTY('ProductMajorVersion') AS INT) >= 15
BEGIN
    EXEC(N'ALTER DATABASE [Product] SET QUERY_STORE = ON;');
    EXEC(N'ALTER DATABASE [Product] SET QUERY_STORE (OPERATION_MODE = READ_WRITE, CLEANUP_POLICY = (STALE_QUERY_THRESHOLD_DAYS = 30), DATA_FLUSH_INTERVAL_SECONDS = 900, INTERVAL_LENGTH_MINUTES = 60, MAX_STORAGE_SIZE_MB = 1000, QUERY_CAPTURE_MODE = AUTO, SIZE_BASED_CLEANUP_MODE = AUTO, MAX_PLANS_PER_QUERY = 200, WAIT_STATS_CAPTURE_MODE = ON);');
END
GO

ALTER DATABASE [Product] SET READ_WRITE;
GO

USE [Product];
GO

-- ============================================================================
-- 2. CREATE TABLES, PRIMARY KEYS, CONSTRAINTS, AND INDEXES
-- ============================================================================

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Brand]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Brand] (
    [BrandId] [int] IDENTITY(1, 1) NOT NULL,
    [BrandName] [varchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [IsActive] [bit] NOT NULL,
    [IsDelete] [bit] NOT NULL,
    [CreatedDate] [datetime] NOT NULL,
    [UserId] [int] NULL,
    [ImageUrl] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Image] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    CONSTRAINT [PK__Brand__DAD4F05E9AA36652] PRIMARY KEY CLUSTERED
    (
        [BrandId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY],
    CONSTRAINT [UQ__Brand__2206CE9B3088448C] UNIQUE NONCLUSTERED
    (
        [BrandName] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Brand] ADD CONSTRAINT [DF__Brand__CreatedDa__52593CB8] DEFAULT (getdate()) FOR [CreatedDate];
ALTER TABLE [dbo].[Brand] ADD CONSTRAINT [DF__Brand__IsActive__5070F446] DEFAULT ((1)) FOR [IsActive];
ALTER TABLE [dbo].[Brand] ADD CONSTRAINT [DF__Brand__IsDelete__5165187F] DEFAULT ((0)) FOR [IsDelete];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Category]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Category] (
    [CategoryId] [int] IDENTITY(1, 1) NOT NULL,
    [CategoryName] [varchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [IsActive] [bit] NOT NULL,
    [IsDelete] [bit] NOT NULL,
    [CreatedDate] [datetime] NOT NULL,
    [UserId] [int] NULL,
    [ImageUrl] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Image] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    CONSTRAINT [PK__Category__19093A0B85FB567C] PRIMARY KEY CLUSTERED
    (
        [CategoryId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY],
    CONSTRAINT [UQ__Category__8517B2E01E9E7CF8] UNIQUE NONCLUSTERED
    (
        [CategoryName] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Category] ADD CONSTRAINT [DF__Category__Create__4CA06362] DEFAULT (getdate()) FOR [CreatedDate];
ALTER TABLE [dbo].[Category] ADD CONSTRAINT [DF__Category__IsActi__4AB81AF0] DEFAULT ((1)) FOR [IsActive];
ALTER TABLE [dbo].[Category] ADD CONSTRAINT [DF__Category__IsDele__4BAC3F29] DEFAULT ((0)) FOR [IsDelete];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Company]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Company] (
    [CompanyId] [bigint] IDENTITY(1, 1) NOT NULL,
    [CompanyName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [GSTNumber] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Address] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Phone] [nvarchar](30) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Email] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [LogoPath] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IsActive] [bit] NOT NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_Company] PRIMARY KEY CLUSTERED
    (
        [CompanyId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Company] ADD CONSTRAINT [DF_Company_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Company] ADD CONSTRAINT [DF_Company_IsActive] DEFAULT ((1)) FOR [IsActive];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Customer]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Customer] (
    [CustomerId] [bigint] IDENTITY(1, 1) NOT NULL,
    [CustomerName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Phone] [nvarchar](30) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Email] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [GSTNumber] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Address] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [OpeningBalance] [decimal](18, 2) NOT NULL,
    [CurrentBalance] [decimal](18, 2) NOT NULL,
    [IsActive] [bit] NOT NULL,
    [IsDelete] [bit] NOT NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    [UserId] [int] NULL,
    CONSTRAINT [PK_Customer] PRIMARY KEY CLUSTERED
    (
        [CustomerId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Customer] ADD CONSTRAINT [DF_Customer_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Customer] ADD CONSTRAINT [DF_Customer_CurrentBalance] DEFAULT ((0.00)) FOR [CurrentBalance];
ALTER TABLE [dbo].[Customer] ADD CONSTRAINT [DF_Customer_IsActive] DEFAULT ((1)) FOR [IsActive];
ALTER TABLE [dbo].[Customer] ADD CONSTRAINT [DF_Customer_IsDelete] DEFAULT ((0)) FOR [IsDelete];
ALTER TABLE [dbo].[Customer] ADD CONSTRAINT [DF_Customer_OpeningBalance] DEFAULT ((0.00)) FOR [OpeningBalance];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[ExpenseCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[ExpenseCategory] (
    [ExpenseCategoryId] [int] IDENTITY(1, 1) NOT NULL,
    [CategoryName] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [IsActive] [bit] NOT NULL,
    CONSTRAINT [PK_ExpenseCategory] PRIMARY KEY CLUSTERED
    (
        [ExpenseCategoryId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[ExpenseCategory] ADD CONSTRAINT [DF_ExpenseCategory_IsActive] DEFAULT ((1)) FOR [IsActive];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[PaymentMethod]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[PaymentMethod] (
    [PaymentMethodId] [int] IDENTITY(1, 1) NOT NULL,
    [MethodName] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [IsActive] [bit] NOT NULL,
    [UserId] [int] NULL,
    [IsDelete] [bit] NOT NULL,
    CONSTRAINT [PK_PaymentMethod] PRIMARY KEY CLUSTERED
    (
        [PaymentMethodId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[PaymentMethod] ADD CONSTRAINT [DF_PaymentMethod_IsActive] DEFAULT ((1)) FOR [IsActive];
ALTER TABLE [dbo].[PaymentMethod] ADD CONSTRAINT [DF_PaymentMethod_IsDelete] DEFAULT ((0)) FOR [IsDelete];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Permission]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Permission] (
    [PermissionId] [bigint] IDENTITY(1, 1) NOT NULL,
    [PermissionName] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [ModuleName] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Description] [nvarchar](250) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    CONSTRAINT [PK_Permission] PRIMARY KEY CLUSTERED
    (
        [PermissionId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Product]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Product] (
    [ProductId] [int] IDENTITY(1, 1) NOT NULL,
    [Name] [varchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Price] [varchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Size] [varchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IsActive] [bit] NOT NULL,
    [IsDelete] [bit] NOT NULL,
    [CreatedBY] [int] NOT NULL,
    [CreatedDate] [datetime] NOT NULL,
    [ModifiedBy] [int] NULL,
    [ModifiedDate] [datetime] NULL,
    [CategoryId] [int] NULL,
    [BrandId] [int] NULL,
    [UserId] [int] NULL,
    [ImageUrl] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Image] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [ProductModelId] [bigint] NULL,
    [SKU] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Barcode] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [RAM] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Storage] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Color] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [MRP] [decimal](18, 2) NULL,
    [SellingPrice] [decimal](18, 2) NULL,
    [WarrantyMonths] [int] NOT NULL,
    [TrackIMEI] [bit] NOT NULL,
    [ImagePath] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    CONSTRAINT [PK__Product__B40CC6CDB1188448] PRIMARY KEY CLUSTERED
    (
        [ProductId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UQ_Product_Barcode] ON [dbo].[Product] (
    [Barcode] ASC
)
WHERE ([Barcode] IS NOT NULL AND [Barcode]<>'' AND [IsDelete]=(0))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY];
GO
CREATE UNIQUE NONCLUSTERED INDEX [UQ_Product_SKU] ON [dbo].[Product] (
    [SKU] ASC
)
WHERE ([SKU] IS NOT NULL AND [SKU]<>'' AND [IsDelete]=(0))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Product] ADD CONSTRAINT [DF__Product__IsActiv__37A5467C] DEFAULT ((1)) FOR [IsActive];
ALTER TABLE [dbo].[Product] ADD CONSTRAINT [DF__Product__IsDelet__38996AB5] DEFAULT ((0)) FOR [IsDelete];
ALTER TABLE [dbo].[Product] ADD CONSTRAINT [DF_Product_CreatedDate] DEFAULT (getutcdate()) FOR [CreatedDate];
ALTER TABLE [dbo].[Product] ADD CONSTRAINT [DF_Product_TrackIMEI] DEFAULT ((0)) FOR [TrackIMEI];
ALTER TABLE [dbo].[Product] ADD CONSTRAINT [DF_Product_WarrantyMonths] DEFAULT ((0)) FOR [WarrantyMonths];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[ProductModel]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[ProductModel] (
    [ProductModelId] [bigint] IDENTITY(1, 1) NOT NULL,
    [BrandId] [int] NOT NULL,
    [ModelName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [ModelCode] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Description] [nvarchar](MAX) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IsActive] [bit] NOT NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_ProductModel] PRIMARY KEY CLUSTERED
    (
        [ProductModelId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[ProductModel] ADD CONSTRAINT [DF_ProductModel_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[ProductModel] ADD CONSTRAINT [DF_ProductModel_IsActive] DEFAULT ((1)) FOR [IsActive];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Role]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Role] (
    [RoleId] [bigint] IDENTITY(1, 1) NOT NULL,
    [RoleName] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Description] [nvarchar](250) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IsActive] [bit] NOT NULL,
    CONSTRAINT [PK_Role] PRIMARY KEY CLUSTERED
    (
        [RoleId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Role] ADD CONSTRAINT [DF_Role_IsActive] DEFAULT ((1)) FOR [IsActive];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Supplier]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Supplier] (
    [SupplierId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SupplierName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [ContactPerson] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Phone] [nvarchar](30) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Email] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [GSTNumber] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Address] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [OpeningBalance] [decimal](18, 2) NOT NULL,
    [CurrentBalance] [decimal](18, 2) NOT NULL,
    [IsActive] [bit] NOT NULL,
    [IsDelete] [bit] NOT NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    [UserId] [int] NULL,
    CONSTRAINT [PK_Supplier] PRIMARY KEY CLUSTERED
    (
        [SupplierId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Supplier] ADD CONSTRAINT [DF_Supplier_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Supplier] ADD CONSTRAINT [DF_Supplier_CurrentBalance] DEFAULT ((0.00)) FOR [CurrentBalance];
ALTER TABLE [dbo].[Supplier] ADD CONSTRAINT [DF_Supplier_IsActive] DEFAULT ((1)) FOR [IsActive];
ALTER TABLE [dbo].[Supplier] ADD CONSTRAINT [DF_Supplier_IsDelete] DEFAULT ((0)) FOR [IsDelete];
ALTER TABLE [dbo].[Supplier] ADD CONSTRAINT [DF_Supplier_OpeningBalance] DEFAULT ((0.00)) FOR [OpeningBalance];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Users]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Users] (
    [UserId] [int] IDENTITY(1, 1) NOT NULL,
    [Username] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Email] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [UserPassword] [nvarchar](255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [MobileNumber] [nvarchar](20) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [IsDelete] [bit] NOT NULL,
    [CreatedDate] [datetime] NOT NULL,
    [LastLoginDate] [datetime] NULL,
    CONSTRAINT [PK__Users__1788CC4C3DD79548] PRIMARY KEY CLUSTERED
    (
        [UserId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY],
    CONSTRAINT [UQ__Users__536C85E4A1BDBAAD] UNIQUE NONCLUSTERED
    (
        [Username] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UQ_Users_Email] ON [dbo].[Users] (
    [Email] ASC
)
WHERE ([Email] IS NOT NULL AND [IsDelete]=(0))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Users] ADD CONSTRAINT [DF__Users__CreatedDa__72C60C4A] DEFAULT (getdate()) FOR [CreatedDate];
ALTER TABLE [dbo].[Users] ADD CONSTRAINT [DF__Users__IsDelete__71D1E811] DEFAULT ((0)) FOR [IsDelete];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Branch]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Branch] (
    [BranchId] [bigint] IDENTITY(1, 1) NOT NULL,
    [CompanyId] [bigint] NOT NULL,
    [BranchName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [BranchCode] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Address] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Phone] [nvarchar](30) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [Email] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IsActive] [bit] NOT NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_Branch] PRIMARY KEY CLUSTERED
    (
        [BranchId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Branch] ADD CONSTRAINT [DF_Branch_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Branch] ADD CONSTRAINT [DF_Branch_IsActive] DEFAULT ((1)) FOR [IsActive];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[ProductSpecification]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[ProductSpecification] (
    [SpecificationId] [bigint] IDENTITY(1, 1) NOT NULL,
    [ProductModelId] [bigint] NOT NULL,
    [SpecificationName] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [SpecificationValue] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    CONSTRAINT [PK_ProductSpecification] PRIMARY KEY CLUSTERED
    (
        [SpecificationId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[RolePermission]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[RolePermission] (
    [RolePermissionId] [bigint] IDENTITY(1, 1) NOT NULL,
    [RoleId] [bigint] NOT NULL,
    [PermissionId] [bigint] NOT NULL,
    [CanView] [bit] NOT NULL,
    [CanAdd] [bit] NOT NULL,
    [CanEdit] [bit] NOT NULL,
    [CanDelete] [bit] NOT NULL,
    CONSTRAINT [PK_RolePermission] PRIMARY KEY CLUSTERED
    (
        [RolePermissionId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[RolePermission] ADD CONSTRAINT [DF_RolePermission_CanAdd] DEFAULT ((0)) FOR [CanAdd];
ALTER TABLE [dbo].[RolePermission] ADD CONSTRAINT [DF_RolePermission_CanDelete] DEFAULT ((0)) FOR [CanDelete];
ALTER TABLE [dbo].[RolePermission] ADD CONSTRAINT [DF_RolePermission_CanEdit] DEFAULT ((0)) FOR [CanEdit];
ALTER TABLE [dbo].[RolePermission] ADD CONSTRAINT [DF_RolePermission_CanView] DEFAULT ((0)) FOR [CanView];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[UserRole]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[UserRole] (
    [UserRoleId] [bigint] IDENTITY(1, 1) NOT NULL,
    [UserId] [int] NOT NULL,
    [RoleId] [bigint] NOT NULL,
    CONSTRAINT [PK_UserRole] PRIMARY KEY CLUSTERED
    (
        [UserRoleId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Expense]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[Expense] (
    [ExpenseId] [bigint] IDENTITY(1, 1) NOT NULL,
    [ExpenseCategoryId] [int] NOT NULL,
    [BranchId] [bigint] NOT NULL,
    [ExpenseDate] [datetime2](7) NOT NULL,
    [Amount] [decimal](18, 2) NOT NULL,
    [Description] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [PaymentMethodId] [int] NOT NULL,
    [CreatedBy] [int] NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    [UserId] [int] NULL,
    CONSTRAINT [PK_Expense] PRIMARY KEY CLUSTERED
    (
        [ExpenseId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Expense] ADD CONSTRAINT [DF_Expense_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Expense] ADD CONSTRAINT [DF_Expense_Date] DEFAULT (sysutcdatetime()) FOR [ExpenseDate];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Purchase]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Purchase] (
    [PurchaseId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SupplierId] [bigint] NOT NULL,
    [BranchId] [bigint] NOT NULL,
    [InvoiceNumber] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [PurchaseDate] [datetime2](7) NOT NULL,
    [SubTotal] [decimal](18, 2) NOT NULL,
    [Discount] [decimal](18, 2) NOT NULL,
    [TaxAmount] [decimal](18, 2) NOT NULL,
    [GrandTotal] [decimal](18, 2) NOT NULL,
    [PaidAmount] [decimal](18, 2) NOT NULL,
    [DueAmount] [decimal](18, 2) NOT NULL,
    [Status] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Notes] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [CreatedBy] [int] NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    [UserId] [int] NULL,
    CONSTRAINT [PK_Purchase] PRIMARY KEY CLUSTERED
    (
        [PurchaseId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Purchase] ADD CONSTRAINT [DF_Purchase_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Purchase] ADD CONSTRAINT [DF_Purchase_Discount] DEFAULT ((0.00)) FOR [Discount];
ALTER TABLE [dbo].[Purchase] ADD CONSTRAINT [DF_Purchase_DueAmount] DEFAULT ((0.00)) FOR [DueAmount];
ALTER TABLE [dbo].[Purchase] ADD CONSTRAINT [DF_Purchase_PaidAmount] DEFAULT ((0.00)) FOR [PaidAmount];
ALTER TABLE [dbo].[Purchase] ADD CONSTRAINT [DF_Purchase_Status] DEFAULT ('Received') FOR [Status];
ALTER TABLE [dbo].[Purchase] ADD CONSTRAINT [DF_Purchase_TaxAmount] DEFAULT ((0.00)) FOR [TaxAmount];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesInvoice]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[SalesInvoice] (
    [SalesInvoiceId] [bigint] IDENTITY(1, 1) NOT NULL,
    [BranchId] [bigint] NOT NULL,
    [CustomerId] [bigint] NULL,
    [InvoiceNumber] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [InvoiceDate] [datetime2](7) NOT NULL,
    [SubTotal] [decimal](18, 2) NOT NULL,
    [Discount] [decimal](18, 2) NOT NULL,
    [TaxAmount] [decimal](18, 2) NOT NULL,
    [GrandTotal] [decimal](18, 2) NOT NULL,
    [PaidAmount] [decimal](18, 2) NOT NULL,
    [DueAmount] [decimal](18, 2) NOT NULL,
    [Status] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Notes] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [CreatedBy] [int] NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    [UserId] [int] NULL,
    CONSTRAINT [PK_SalesInvoice] PRIMARY KEY CLUSTERED
    (
        [SalesInvoiceId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY],
    CONSTRAINT [UQ_SalesInvoice_Number] UNIQUE NONCLUSTERED
    (
        [InvoiceNumber] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_Date] DEFAULT (sysutcdatetime()) FOR [InvoiceDate];
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_Discount] DEFAULT ((0.00)) FOR [Discount];
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_DueAmount] DEFAULT ((0.00)) FOR [DueAmount];
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_PaidAmount] DEFAULT ((0.00)) FOR [PaidAmount];
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_Status] DEFAULT ('Paid') FOR [Status];
ALTER TABLE [dbo].[SalesInvoice] ADD CONSTRAINT [DF_SalesInvoice_TaxAmount] DEFAULT ((0.00)) FOR [TaxAmount];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[Warehouse]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[Warehouse] (
    [WarehouseId] [bigint] IDENTITY(1, 1) NOT NULL,
    [BranchId] [bigint] NOT NULL,
    [WarehouseName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Location] [nvarchar](250) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IsActive] [bit] NOT NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_Warehouse] PRIMARY KEY CLUSTERED
    (
        [WarehouseId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[Warehouse] ADD CONSTRAINT [DF_Warehouse_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[Warehouse] ADD CONSTRAINT [DF_Warehouse_IsActive] DEFAULT ((1)) FOR [IsActive];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[PurchaseItem]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[PurchaseItem] (
    [PurchaseItemId] [bigint] IDENTITY(1, 1) NOT NULL,
    [PurchaseId] [bigint] NOT NULL,
    [ProductId] [int] NOT NULL,
    [Quantity] [int] NOT NULL,
    [UnitCost] [decimal](18, 2) NOT NULL,
    [Discount] [decimal](18, 2) NOT NULL,
    [TaxAmount] [decimal](18, 2) NOT NULL,
    [TotalAmount] [decimal](18, 2) NOT NULL,
    CONSTRAINT [PK_PurchaseItem] PRIMARY KEY CLUSTERED
    (
        [PurchaseItemId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[PurchaseItem] ADD CONSTRAINT [DF_PurchaseItem_Discount] DEFAULT ((0.00)) FOR [Discount];
ALTER TABLE [dbo].[PurchaseItem] ADD CONSTRAINT [DF_PurchaseItem_TaxAmount] DEFAULT ((0.00)) FOR [TaxAmount];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[PurchasePayment]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[PurchasePayment] (
    [PurchasePaymentId] [bigint] IDENTITY(1, 1) NOT NULL,
    [PurchaseId] [bigint] NOT NULL,
    [PaymentMethodId] [int] NOT NULL,
    [Amount] [decimal](18, 2) NOT NULL,
    [TransactionReference] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [PaymentDate] [datetime2](7) NOT NULL,
    [Notes] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [CreatedBy] [int] NULL,
    CONSTRAINT [PK_PurchasePayment] PRIMARY KEY CLUSTERED
    (
        [PurchasePaymentId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[PurchasePayment] ADD CONSTRAINT [DF_PurchasePayment_PaymentDate] DEFAULT (sysutcdatetime()) FOR [PaymentDate];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesInvoiceItem]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesInvoiceItem] (
    [SalesInvoiceItemId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesInvoiceId] [bigint] NOT NULL,
    [ProductId] [int] NOT NULL,
    [Quantity] [int] NOT NULL,
    [UnitPrice] [decimal](18, 2) NOT NULL,
    [Discount] [decimal](18, 2) NOT NULL,
    [TaxAmount] [decimal](18, 2) NOT NULL,
    [TotalAmount] [decimal](18, 2) NOT NULL,
    CONSTRAINT [PK_SalesInvoiceItem] PRIMARY KEY CLUSTERED
    (
        [SalesInvoiceItemId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesInvoiceItem] ADD CONSTRAINT [DF_SalesInvoiceItem_Discount] DEFAULT ((0.00)) FOR [Discount];
ALTER TABLE [dbo].[SalesInvoiceItem] ADD CONSTRAINT [DF_SalesInvoiceItem_TaxAmount] DEFAULT ((0.00)) FOR [TaxAmount];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesPayment]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesPayment] (
    [SalesPaymentId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesInvoiceId] [bigint] NOT NULL,
    [PaymentMethodId] [int] NOT NULL,
    [Amount] [decimal](18, 2) NOT NULL,
    [TransactionReference] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [PaymentDate] [datetime2](7) NOT NULL,
    [CreatedBy] [int] NULL,
    CONSTRAINT [PK_SalesPayment] PRIMARY KEY CLUSTERED
    (
        [SalesPaymentId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesPayment] ADD CONSTRAINT [DF_SalesPayment_Date] DEFAULT (sysutcdatetime()) FOR [PaymentDate];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesReturn]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[SalesReturn] (
    [SalesReturnId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesInvoiceId] [bigint] NOT NULL,
    [CustomerId] [bigint] NULL,
    [ReturnDate] [datetime2](7) NOT NULL,
    [Reason] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [RefundAmount] [decimal](18, 2) NOT NULL,
    [Status] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [CreatedBy] [int] NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_SalesReturn] PRIMARY KEY CLUSTERED
    (
        [SalesReturnId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesReturn] ADD CONSTRAINT [DF_SalesReturn_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[SalesReturn] ADD CONSTRAINT [DF_SalesReturn_Date] DEFAULT (sysutcdatetime()) FOR [ReturnDate];
ALTER TABLE [dbo].[SalesReturn] ADD CONSTRAINT [DF_SalesReturn_Refund] DEFAULT ((0.00)) FOR [RefundAmount];
ALTER TABLE [dbo].[SalesReturn] ADD CONSTRAINT [DF_SalesReturn_Status] DEFAULT ('Approved') FOR [Status];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[StockBalance]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[StockBalance] (
    [StockBalanceId] [bigint] IDENTITY(1, 1) NOT NULL,
    [ProductId] [int] NOT NULL,
    [WarehouseId] [bigint] NOT NULL,
    [QuantityOnHand] [int] NOT NULL,
    [QuantityReserved] [int] NOT NULL,
    [ReorderLevel] [int] NOT NULL,
    [LastUpdated] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_StockBalance] PRIMARY KEY CLUSTERED
    (
        [StockBalanceId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY],
    CONSTRAINT [UQ_StockBalance_Product_Warehouse] UNIQUE NONCLUSTERED
    (
        [ProductId] ASC,
        [WarehouseId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[StockBalance] ADD CONSTRAINT [DF_StockBalance_LastUpdated] DEFAULT (sysutcdatetime()) FOR [LastUpdated];
ALTER TABLE [dbo].[StockBalance] ADD CONSTRAINT [DF_StockBalance_OnHand] DEFAULT ((0)) FOR [QuantityOnHand];
ALTER TABLE [dbo].[StockBalance] ADD CONSTRAINT [DF_StockBalance_Reorder] DEFAULT ((5)) FOR [ReorderLevel];
ALTER TABLE [dbo].[StockBalance] ADD CONSTRAINT [DF_StockBalance_Reserved] DEFAULT ((0)) FOR [QuantityReserved];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[StockMovement]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[StockMovement] (
    [StockMovementId] [bigint] IDENTITY(1, 1) NOT NULL,
    [WarehouseId] [bigint] NOT NULL,
    [MovementType] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [ReferenceType] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [ReferenceId] [bigint] NOT NULL,
    [MovementDate] [datetime2](7) NOT NULL,
    [Notes] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [CreatedBy] [int] NULL,
    CONSTRAINT [PK_StockMovement] PRIMARY KEY CLUSTERED
    (
        [StockMovementId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[StockMovement] ADD CONSTRAINT [DF_StockMovement_Date] DEFAULT (sysutcdatetime()) FOR [MovementDate];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[DeviceUnit]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[DeviceUnit] (
    [DeviceUnitId] [bigint] IDENTITY(1, 1) NOT NULL,
    [ProductId] [int] NOT NULL,
    [PurchaseItemId] [bigint] NULL,
    [IMEI1] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IMEI2] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [SerialNumber] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [WarehouseId] [bigint] NOT NULL,
    [CurrentStatus] [int] NOT NULL,
    [WarrantyStartDate] [datetime2](7) NULL,
    [WarrantyEndDate] [datetime2](7) NULL,
    [CreatedDate] [datetime2](7) NOT NULL,
    [CostPrice] [decimal](18, 2) NULL,
    [Notes] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    CONSTRAINT [PK_DeviceUnit] PRIMARY KEY CLUSTERED
    (
        [DeviceUnitId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UQ_DeviceUnit_IMEI1] ON [dbo].[DeviceUnit] (
    [IMEI1] ASC
)
WHERE ([IMEI1] IS NOT NULL AND [IMEI1]<>'')
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY];
GO
CREATE UNIQUE NONCLUSTERED INDEX [UQ_DeviceUnit_IMEI2] ON [dbo].[DeviceUnit] (
    [IMEI2] ASC
)
WHERE ([IMEI2] IS NOT NULL AND [IMEI2]<>'')
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY];
GO
ALTER TABLE [dbo].[DeviceUnit] ADD CONSTRAINT [DF_DeviceUnit_CreatedDate] DEFAULT (sysutcdatetime()) FOR [CreatedDate];
ALTER TABLE [dbo].[DeviceUnit] ADD CONSTRAINT [DF_DeviceUnit_CurrentStatus] DEFAULT ((1)) FOR [CurrentStatus];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesExchange]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesExchange] (
    [ExchangeId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesReturnId] [bigint] NOT NULL,
    [NewSalesInvoiceId] [bigint] NOT NULL,
    [ExchangeDifference] [decimal](18, 2) NOT NULL,
    [ExchangeDate] [datetime2](7) NOT NULL,
    CONSTRAINT [PK_SalesExchange] PRIMARY KEY CLUSTERED
    (
        [ExchangeId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesExchange] ADD CONSTRAINT [DF_SalesExchange_Date] DEFAULT (sysutcdatetime()) FOR [ExchangeDate];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesReturnItem]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesReturnItem] (
    [SalesReturnItemId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesReturnId] [bigint] NOT NULL,
    [SalesInvoiceItemId] [bigint] NULL,
    [ProductId] [int] NOT NULL,
    [Quantity] [int] NOT NULL,
    [ReturnCondition] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [RefundAmount] [decimal](18, 2) NOT NULL,
    CONSTRAINT [PK_SalesReturnItem] PRIMARY KEY CLUSTERED
    (
        [SalesReturnItemId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesReturnItem] ADD CONSTRAINT [DF_SalesReturnItem_Condition] DEFAULT ('Good') FOR [ReturnCondition];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesReturnPayment]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesReturnPayment] (
    [ReturnPaymentId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesReturnId] [bigint] NOT NULL,
    [PaymentMethodId] [int] NOT NULL,
    [Amount] [decimal](18, 2) NOT NULL,
    [PaymentDate] [datetime2](7) NOT NULL,
    [CreatedBy] [int] NULL,
    CONSTRAINT [PK_SalesReturnPayment] PRIMARY KEY CLUSTERED
    (
        [ReturnPaymentId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesReturnPayment] ADD CONSTRAINT [DF_SalesReturnPayment_Date] DEFAULT (sysutcdatetime()) FOR [PaymentDate];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[StockMovementItem]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[StockMovementItem] (
    [StockMovementItemId] [bigint] IDENTITY(1, 1) NOT NULL,
    [StockMovementId] [bigint] NOT NULL,
    [ProductId] [int] NOT NULL,
    [QuantityIn] [int] NOT NULL,
    [QuantityOut] [int] NOT NULL,
    [UnitCost] [decimal](18, 2) NOT NULL,
    CONSTRAINT [PK_StockMovementItem] PRIMARY KEY CLUSTERED
    (
        [StockMovementItemId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[StockMovementItem] ADD CONSTRAINT [DF_StockMovementItem_In] DEFAULT ((0)) FOR [QuantityIn];
ALTER TABLE [dbo].[StockMovementItem] ADD CONSTRAINT [DF_StockMovementItem_Out] DEFAULT ((0)) FOR [QuantityOut];
ALTER TABLE [dbo].[StockMovementItem] ADD CONSTRAINT [DF_StockMovementItem_UnitCost] DEFAULT ((0.00)) FOR [UnitCost];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesItemSerial]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesItemSerial] (
    [SalesItemSerialId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesInvoiceItemId] [bigint] NOT NULL,
    [DeviceUnitId] [bigint] NOT NULL,
    [IsReturned] [bit] NOT NULL,
    CONSTRAINT [PK_SalesItemSerial] PRIMARY KEY CLUSTERED
    (
        [SalesItemSerialId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[SalesItemSerial] ADD CONSTRAINT [DF_SalesItemSerial_IsReturned] DEFAULT ((0)) FOR [IsReturned];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[SalesReturnSerial]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[SalesReturnSerial] (
    [ReturnSerialId] [bigint] IDENTITY(1, 1) NOT NULL,
    [SalesReturnItemId] [bigint] NOT NULL,
    [DeviceUnitId] [bigint] NOT NULL,
    CONSTRAINT [PK_SalesReturnSerial] PRIMARY KEY CLUSTERED
    (
        [ReturnSerialId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[StockMovementSerial]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[StockMovementSerial] (
    [MovementSerialId] [bigint] IDENTITY(1, 1) NOT NULL,
    [StockMovementItemId] [bigint] NOT NULL,
    [DeviceUnitId] [bigint] NOT NULL,
    CONSTRAINT [PK_StockMovementSerial] PRIMARY KEY CLUSTERED
    (
        [MovementSerialId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[WarrantyClaim]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[WarrantyClaim] (
    [WarrantyClaimId] [bigint] IDENTITY(1, 1) NOT NULL,
    [DeviceUnitId] [bigint] NOT NULL,
    [CustomerId] [bigint] NULL,
    [SalesInvoiceItemId] [bigint] NULL,
    [ClaimDate] [datetime2](7) NOT NULL,
    [IssueDescription] [nvarchar](MAX) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Status] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [CreatedBy] [int] NULL,
    CONSTRAINT [PK_WarrantyClaim] PRIMARY KEY CLUSTERED
    (
        [WarrantyClaimId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[WarrantyClaim] ADD CONSTRAINT [DF_WarrantyClaim_Date] DEFAULT (sysutcdatetime()) FOR [ClaimDate];
ALTER TABLE [dbo].[WarrantyClaim] ADD CONSTRAINT [DF_WarrantyClaim_Status] DEFAULT ('Pending') FOR [Status];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[RepairJob]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[RepairJob] (
    [RepairJobId] [bigint] IDENTITY(1, 1) NOT NULL,
    [WarrantyClaimId] [bigint] NULL,
    [CustomerId] [bigint] NULL,
    [DeviceUnitId] [bigint] NULL,
    [DeviceModelName] [nvarchar](150) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [IMEIOrSerial] [nvarchar](100) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [ReceivedDate] [datetime2](7) NOT NULL,
    [ProblemDescription] [nvarchar](MAX) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [EstimatedCost] [decimal](18, 2) NOT NULL,
    [RepairCost] [decimal](18, 2) NOT NULL,
    [Status] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [CompletedDate] [datetime2](7) NULL,
    [DeliveredDate] [datetime2](7) NULL,
    [TechnicianNotes] [nvarchar](MAX) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [CreatedBy] [int] NULL,
    CONSTRAINT [PK_RepairJob] PRIMARY KEY CLUSTERED
    (
        [RepairJobId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[RepairJob] ADD CONSTRAINT [DF_RepairJob_Estimated] DEFAULT ((0.00)) FOR [EstimatedCost];
ALTER TABLE [dbo].[RepairJob] ADD CONSTRAINT [DF_RepairJob_ReceivedDate] DEFAULT (sysutcdatetime()) FOR [ReceivedDate];
ALTER TABLE [dbo].[RepairJob] ADD CONSTRAINT [DF_RepairJob_RepairCost] DEFAULT ((0.00)) FOR [RepairCost];
ALTER TABLE [dbo].[RepairJob] ADD CONSTRAINT [DF_RepairJob_Status] DEFAULT ('Received') FOR [Status];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[RepairJobPart]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE [dbo].[RepairJobPart] (
    [RepairJobPartId] [bigint] IDENTITY(1, 1) NOT NULL,
    [RepairJobId] [bigint] NOT NULL,
    [ProductId] [int] NOT NULL,
    [Quantity] [int] NOT NULL,
    [UnitCost] [decimal](18, 2) NOT NULL,
    [TotalCost] [decimal](18, 2) NOT NULL,
    CONSTRAINT [PK_RepairJobPart] PRIMARY KEY CLUSTERED
    (
        [RepairJobPartId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[RepairJobPart] ADD CONSTRAINT [DF_RepairJobPart_Qty] DEFAULT ((1)) FOR [Quantity];
GO

-- ----------------------------------------------------------------------------
-- Table: [dbo].[RepairStatusHistory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET ANSI_PADDING ON;
GO
CREATE TABLE [dbo].[RepairStatusHistory] (
    [HistoryId] [bigint] IDENTITY(1, 1) NOT NULL,
    [RepairJobId] [bigint] NOT NULL,
    [PreviousStatus] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [NewStatus] [nvarchar](50) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
    [Remarks] [nvarchar](500) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
    [ChangedAt] [datetime2](7) NOT NULL,
    [ChangedBy] [int] NULL,
    CONSTRAINT [PK_RepairStatusHistory] PRIMARY KEY CLUSTERED
    (
        [HistoryId] ASC
    ) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY];
GO
ALTER TABLE [dbo].[RepairStatusHistory] ADD CONSTRAINT [DF_RepairHistory_ChangedAt] DEFAULT (sysutcdatetime()) FOR [ChangedAt];
GO

-- ============================================================================
-- 3. INSERT ALL EXISTING TABLE DATA
-- ============================================================================
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

-- Data for [dbo].[Brand] (6 row(s))
SET IDENTITY_INSERT [dbo].[Brand] ON;
INSERT INTO [dbo].[Brand] ([BrandId], [BrandName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (1, 'Apple', 0, 0, CAST(N'2026-11-05T15:41:02.680' AS DATETIME), 1, N'/uploads/brands/70375f3ed46f44ef94c4ee5ff9d4db70_639294702626339479.png', N'/uploads/brands/70375f3ed46f44ef94c4ee5ff9d4db70_639294702626339479.png');
INSERT INTO [dbo].[Brand] ([BrandId], [BrandName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (2, 'Samsung', 1, 0, CAST(N'2026-11-05T17:18:57.860' AS DATETIME), 1, N'/uploads/brands/d7f3dd3ad3ca4096b6cbeacc62683309_639294761378288911.jpg', N'/uploads/brands/d7f3dd3ad3ca4096b6cbeacc62683309_639294761378288911.jpg');
INSERT INTO [dbo].[Brand] ([BrandId], [BrandName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (3, 'One Plus', 1, 0, CAST(N'2026-11-05T17:19:48.220' AS DATETIME), 1, N'/uploads/brands/861bb27fc67a498b94d0efa8c0d53e28_639294761881964816.png', N'/uploads/brands/861bb27fc67a498b94d0efa8c0d53e28_639294761881964816.png');
INSERT INTO [dbo].[Brand] ([BrandId], [BrandName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (4, 'Vivo', 1, 0, CAST(N'2026-11-05T17:20:08.963' AS DATETIME), 1, N'/uploads/brands/ef3fbccc679e495e8e6be8a1869a1c7d_639294762089471410.jpg', N'/uploads/brands/ef3fbccc679e495e8e6be8a1869a1c7d_639294762089471410.jpg');
INSERT INTO [dbo].[Brand] ([BrandId], [BrandName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (5, 'Realme', 1, 0, CAST(N'2026-11-05T17:20:51.307' AS DATETIME), 1, N'/uploads/brands/fcf61f2c52cc4fbdaf4ebaebe503a224_639294762723829092.png', N'/uploads/brands/fcf61f2c52cc4fbdaf4ebaebe503a224_639294762723829092.png');
INSERT INTO [dbo].[Brand] ([BrandId], [BrandName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (1002, 'Test brand', 1, 0, CAST(N'2026-11-27T17:45:06.403' AS DATETIME), 2, N'/uploads/brands/60db6b1a5cdd4a2a9bd60041b7f94dc4_639313785063760614.jpg', N'/uploads/brands/60db6b1a5cdd4a2a9bd60041b7f94dc4_639313785063760614.jpg');
SET IDENTITY_INSERT [dbo].[Brand] OFF;
GO

DBCC CHECKIDENT (N'dbo.Brand', RESEED, 2001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Category] (5 row(s))
SET IDENTITY_INSERT [dbo].[Category] ON;
INSERT INTO [dbo].[Category] ([CategoryId], [CategoryName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (1, 'Smartphones', 1, 0, CAST(N'2026-11-05T15:42:15.427' AS DATETIME), 1, N'/uploads/categories/14e4dbc7583e4a4e9637eca2851937d7_639294703354028734.webp', N'/uploads/categories/14e4dbc7583e4a4e9637eca2851937d7_639294703354028734.webp');
INSERT INTO [dbo].[Category] ([CategoryId], [CategoryName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (2, 'iPhones', 1, 0, CAST(N'2026-11-05T17:26:20.420' AS DATETIME), 1, N'/uploads/categories/8afd7c36a37c4222b0f688c6cfdccc78_639294765799812932.jpg', N'/uploads/categories/8afd7c36a37c4222b0f688c6cfdccc78_639294765799812932.jpg');
INSERT INTO [dbo].[Category] ([CategoryId], [CategoryName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (3, 'Gaming Smartphones', 1, 0, CAST(N'2026-11-05T17:29:24.547' AS DATETIME), 1, N'/uploads/categories/3a8a10c24eb1448082452d55f0407191_639294767645267385.jpg', N'/uploads/categories/3a8a10c24eb1448082452d55f0407191_639294767645267385.jpg');
INSERT INTO [dbo].[Category] ([CategoryId], [CategoryName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (4, 'Foldable Smartphones', 1, 0, CAST(N'2026-11-05T17:30:25.820' AS DATETIME), 1, N'/uploads/categories/eea1eb0fe2b143219aacb6681c50aaaf_639294769245625752.webp', N'/uploads/categories/eea1eb0fe2b143219aacb6681c50aaaf_639294769245625752.webp');
INSERT INTO [dbo].[Category] ([CategoryId], [CategoryName], [IsActive], [IsDelete], [CreatedDate], [UserId], [ImageUrl], [Image]) VALUES (1002, 'Test Category', 1, 0, CAST(N'2026-11-27T17:45:24.567' AS DATETIME), 2, N'/uploads/categories/8f5feaac69ab47c883e7645b63a91805_639313785245163977.png', N'/uploads/categories/8f5feaac69ab47c883e7645b63a91805_639313785245163977.png');
SET IDENTITY_INSERT [dbo].[Category] OFF;
GO

DBCC CHECKIDENT (N'dbo.Category', RESEED, 2001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Company] (1 row(s))
SET IDENTITY_INSERT [dbo].[Company] ON;
INSERT INTO [dbo].[Company] ([CompanyId], [CompanyName], [GSTNumber], [Address], [Phone], [Email], [LogoPath], [IsActive], [CreatedDate]) VALUES (1, N'SmartCell Mobile Store', N'27AABCU9603R1ZM', N'Shop No. 12, Main Market Road', N'+91 98765 43210', N'support@smartcell.com', N'/images/logo.png', 1, CAST(N'2026-11-05T10:29:46.6058036' AS DATETIME2(7)));
SET IDENTITY_INSERT [dbo].[Company] OFF;
GO

DBCC CHECKIDENT (N'dbo.Company', RESEED, 1) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Customer] (3 row(s))
SET IDENTITY_INSERT [dbo].[Customer] ON;
INSERT INTO [dbo].[Customer] ([CustomerId], [CustomerName], [Phone], [Email], [GSTNumber], [Address], [OpeningBalance], [CurrentBalance], [IsActive], [IsDelete], [CreatedDate], [UserId]) VALUES (1, N'Vijay Sharma', N'989801122', N'vijay.sharma@example.com', N'24AAAPS9876Q1Z2', N'12, Shanti Kunj Society, Satellite, Ahmedabad', 20.00, 0.00, 0, 0, CAST(N'2026-11-05T16:25:10.3800000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Customer] ([CustomerId], [CustomerName], [Phone], [Email], [GSTNumber], [Address], [OpeningBalance], [CurrentBalance], [IsActive], [IsDelete], [CreatedDate], [UserId]) VALUES (3, N'Umesh', N'9876543210', N'umesh23@gmail.com', NULL, NULL, 0.00, 0.00, 0, 0, CAST(N'2026-11-05T17:02:10.1666667' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Customer] ([CustomerId], [CustomerName], [Phone], [Email], [GSTNumber], [Address], [OpeningBalance], [CurrentBalance], [IsActive], [IsDelete], [CreatedDate], [UserId]) VALUES (10002, N'Demo12', N'7845965214', NULL, NULL, NULL, 0.00, 200.00, 1, 0, CAST(N'2026-11-27T17:32:16.6200000' AS DATETIME2(7)), 2);
SET IDENTITY_INSERT [dbo].[Customer] OFF;
GO

DBCC CHECKIDENT (N'dbo.Customer', RESEED, 20003) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[ExpenseCategory] (9 row(s))
SET IDENTITY_INSERT [dbo].[ExpenseCategory] ON;
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (1, N'Shop Rent', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (2, N'Electricity Bill', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (3, N'Staff Salary', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (4, N'Internet & Telephony', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (5, N'Transportation & Courier', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (6, N'Packaging & Bags', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (7, N'Office Supplies & Tea', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (8, N'Equipment Maintenance', 1);
INSERT INTO [dbo].[ExpenseCategory] ([ExpenseCategoryId], [CategoryName], [IsActive]) VALUES (9, N'Other', 1);
SET IDENTITY_INSERT [dbo].[ExpenseCategory] OFF;
GO

DBCC CHECKIDENT (N'dbo.ExpenseCategory', RESEED, 1010) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[PaymentMethod] (42 row(s))
SET IDENTITY_INSERT [dbo].[PaymentMethod] ON;
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (1, N'Cash', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (2, N'UPI', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (3, N'Google Pay', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (4, N'PhonePe', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (5, N'Paytm', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (6, N'Credit/Debit Card', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (7, N'Bank Transfer', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (8, N'Customer Credit', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (9, N'Cash', 0, 2, 1);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (10, N'UPI', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (11, N'Google Pay', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (12, N'PhonePe', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (13, N'Paytm', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (14, N'Credit/Debit Card', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (15, N'Bank Transfer', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (16, N'Customer Credit', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (17, N'Cash', 0, 2, 1);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (18, N'Cash', 1, 2, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (19, N'Cash', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (20, N'UPI', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (21, N'Google Pay', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (22, N'PhonePe', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (23, N'Paytm', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (24, N'Credit/Debit Card', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (25, N'Bank Transfer', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (26, N'Customer Credit', 1, 3, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (27, N'Cash', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (28, N'UPI', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (29, N'Google Pay', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (30, N'PhonePe', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (31, N'Paytm', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (32, N'Credit/Debit Card', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (33, N'Bank Transfer', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (34, N'Customer Credit', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (35, N'TEst', 0, 1, 1);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (38, N'TestMode_9178', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (39, N'TestMode_3952', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (40, N'TestMode_2771', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (41, N'TestMode_1595', 1, 1, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (42, N'TestMode_1610', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (43, N'TestMode_4452', 1, 9, 0);
INSERT INTO [dbo].[PaymentMethod] ([PaymentMethodId], [MethodName], [IsActive], [UserId], [IsDelete]) VALUES (44, N'TestMode_2767', 1, 9, 0);
SET IDENTITY_INSERT [dbo].[PaymentMethod] OFF;
GO

DBCC CHECKIDENT (N'dbo.PaymentMethod', RESEED, 1035) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Product] (3 row(s))
SET IDENTITY_INSERT [dbo].[Product] ON;
INSERT INTO [dbo].[Product] ([ProductId], [Name], [Price], [Size], [IsActive], [IsDelete], [CreatedBY], [CreatedDate], [ModifiedBy], [ModifiedDate], [CategoryId], [BrandId], [UserId], [ImageUrl], [Image], [ProductModelId], [SKU], [Barcode], [RAM], [Storage], [Color], [MRP], [SellingPrice], [WarrantyMonths], [TrackIMEI], [ImagePath]) VALUES (1, 'iphone 16 ', '89900', '', 1, 0, 1, CAST(N'2026-11-05T15:44:34.920' AS DATETIME), NULL, NULL, 1, 1, 1, N'/uploads/products/a043fb71734d481896a96112b35ef5ee_639294704718369161.webp', N'/uploads/products/a043fb71734d481896a96112b35ef5ee_639294704718369161.webp', NULL, N'APL-IP16-256-BLU', N'8901234567890', N'8 GB', N'256 GB', N'Ultramarine Blue', 89900.00, 89900.00, 12, 1, NULL);
INSERT INTO [dbo].[Product] ([ProductId], [Name], [Price], [Size], [IsActive], [IsDelete], [CreatedBY], [CreatedDate], [ModifiedBy], [ModifiedDate], [CategoryId], [BrandId], [UserId], [ImageUrl], [Image], [ProductModelId], [SKU], [Barcode], [RAM], [Storage], [Color], [MRP], [SellingPrice], [WarrantyMonths], [TrackIMEI], [ImagePath]) VALUES (2, 'One Plus Nord CE 3  Lite 5g', '20000', '', 1, 0, 1, CAST(N'2026-11-05T17:42:41.310' AS DATETIME), NULL, NULL, 1, 3, 1, N'/uploads/products/5aa1992b596947e195b855d8ffa8dcda_639294775612739407.webp', N'/uploads/products/5aa1992b596947e195b855d8ffa8dcda_639294775612739407.webp', NULL, NULL, NULL, N'8 GB', N'128 GB', N'Pastel Lime', 20000.00, 20000.00, 12, 1, N'/uploads/products/5aa1992b596947e195b855d8ffa8dcda_639294775612739407.webp');
INSERT INTO [dbo].[Product] ([ProductId], [Name], [Price], [Size], [IsActive], [IsDelete], [CreatedBY], [CreatedDate], [ModifiedBy], [ModifiedDate], [CategoryId], [BrandId], [UserId], [ImageUrl], [Image], [ProductModelId], [SKU], [Barcode], [RAM], [Storage], [Color], [MRP], [SellingPrice], [WarrantyMonths], [TrackIMEI], [ImagePath]) VALUES (1002, 'Test Product', '15000', '', 1, 0, 2, CAST(N'2026-11-27T17:46:14.237' AS DATETIME), NULL, NULL, 1002, 1002, 2, N'/uploads/products/6163381304ae496e9aec372edd203d1a_639313785739436051.jpg', N'/uploads/products/6163381304ae496e9aec372edd203d1a_639313785739436051.jpg', NULL, NULL, NULL, N'8 GB', N'128 GB', N'Teal', 14500.00, 15000.00, 12, 1, N'/uploads/products/6163381304ae496e9aec372edd203d1a_639313785739436051.jpg');
SET IDENTITY_INSERT [dbo].[Product] OFF;
GO

DBCC CHECKIDENT (N'dbo.Product', RESEED, 2001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Role] (6 row(s))
SET IDENTITY_INSERT [dbo].[Role] ON;
INSERT INTO [dbo].[Role] ([RoleId], [RoleName], [Description], [IsActive]) VALUES (1, N'Super Admin', N'Full system access and master configuration', 1);
INSERT INTO [dbo].[Role] ([RoleId], [RoleName], [Description], [IsActive]) VALUES (2, N'Shop Owner', N'Owner level access to all branches, financials and reports', 1);
INSERT INTO [dbo].[Role] ([RoleId], [RoleName], [Description], [IsActive]) VALUES (3, N'Store Manager', N'Daily operational manager for sales, purchases and repairs', 1);
INSERT INTO [dbo].[Role] ([RoleId], [RoleName], [Description], [IsActive]) VALUES (4, N'Sales Executive', N'POS billing, sales invoices and IMEI validation', 1);
INSERT INTO [dbo].[Role] ([RoleId], [RoleName], [Description], [IsActive]) VALUES (5, N'Technician', N'Service, warranty and phone repair jobs', 1);
INSERT INTO [dbo].[Role] ([RoleId], [RoleName], [Description], [IsActive]) VALUES (6, N'Accountant', N'Purchases, expenses and financial reports', 1);
SET IDENTITY_INSERT [dbo].[Role] OFF;
GO

DBCC CHECKIDENT (N'dbo.Role', RESEED, 10001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Supplier] (3 row(s))
SET IDENTITY_INSERT [dbo].[Supplier] ON;
INSERT INTO [dbo].[Supplier] ([SupplierId], [SupplierName], [ContactPerson], [Phone], [Email], [GSTNumber], [Address], [OpeningBalance], [CurrentBalance], [IsActive], [IsDelete], [CreatedDate], [UserId]) VALUES (3, N'Gujarat LTD', N'Rajesh Kumar ', N'1238521269', N'chandu12@gmail.com', NULL, N'Anand vihar  , Delhi', 251.00, 75000.00, 0, 1, CAST(N'2026-11-05T17:46:45.9233333' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Supplier] ([SupplierId], [SupplierName], [ContactPerson], [Phone], [Email], [GSTNumber], [Address], [OpeningBalance], [CurrentBalance], [IsActive], [IsDelete], [CreatedDate], [UserId]) VALUES (10002, N'TELECOM', N'Milan', N'14141414141', NULL, NULL, N'Surat', 5000.00, 5000.00, 1, 0, CAST(N'2026-11-27T17:48:53.4266667' AS DATETIME2(7)), 2);
INSERT INTO [dbo].[Supplier] ([SupplierId], [SupplierName], [ContactPerson], [Phone], [Email], [GSTNumber], [Address], [OpeningBalance], [CurrentBalance], [IsActive], [IsDelete], [CreatedDate], [UserId]) VALUES (20002, N'English', N'USA', N'4521968523', N'english@gmail.com', NULL, N'Test', 0.00, 0.00, 1, 0, CAST(N'2026-11-30T17:28:27.6000000' AS DATETIME2(7)), 2);
SET IDENTITY_INSERT [dbo].[Supplier] OFF;
GO

DBCC CHECKIDENT (N'dbo.Supplier', RESEED, 30001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Users] (3 row(s))
SET IDENTITY_INSERT [dbo].[Users] ON;
INSERT INTO [dbo].[Users] ([UserId], [Username], [UserPassword], [MobileNumber], [IsDelete], [CreatedDate], [LastLoginDate]) VALUES (1, N'Ashish@123', N'$2a$12$Xrbc51FAj9Ux9Rwk6pziReAVqWnzyyE2pcSTkR8TDx08yrF.xHq/G', N'9876543210', 0, CAST(N'2026-10-10T12:06:11.093' AS DATETIME), CAST(N'2026-11-30T17:46:13.870' AS DATETIME));
INSERT INTO [dbo].[Users] ([UserId], [Username], [UserPassword], [MobileNumber], [IsDelete], [CreatedDate], [LastLoginDate]) VALUES (2, N'Test', N'$2a$12$c6vf8UrKg1ijrjLIILT15OFfnu1wBKJhQY0nqAYguNCjs4m4RQEtm', N'8574321485', 0, CAST(N'2026-10-10T13:05:08.120' AS DATETIME), CAST(N'2026-12-01T14:45:35.777' AS DATETIME));
INSERT INTO [dbo].[Users] ([UserId], [Username], [UserPassword], [MobileNumber], [IsDelete], [CreatedDate], [LastLoginDate]) VALUES (9, N'__verify_browser__', N'$2a$11$GD5fpgBORIYEMxprAb3.q.lFdDcxsvYzb0uhg9TAoFtJNaL.hrSKK', N'9999999998', 0, CAST(N'2026-11-30T14:45:31.257' AS DATETIME), CAST(N'2026-11-30T17:51:24.370' AS DATETIME));
SET IDENTITY_INSERT [dbo].[Users] OFF;
GO

DBCC CHECKIDENT (N'dbo.Users', RESEED, 9) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Branch] (1 row(s))
SET IDENTITY_INSERT [dbo].[Branch] ON;
INSERT INTO [dbo].[Branch] ([BranchId], [CompanyId], [BranchName], [BranchCode], [Address], [Phone], [Email], [IsActive], [CreatedDate]) VALUES (1, 1, N'Main Showroom Branch', N'HQ-01', N'Shop No. 12, Main Market Road', N'+91 98765 43210', N'hq@smartcell.com', 1, CAST(N'2026-11-05T10:29:46.6125273' AS DATETIME2(7)));
SET IDENTITY_INSERT [dbo].[Branch] OFF;
GO

DBCC CHECKIDENT (N'dbo.Branch', RESEED, 1) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Expense] (11 row(s))
SET IDENTITY_INSERT [dbo].[Expense] ON;
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (4, 2, 1, CAST(N'2026-09-03T00:00:00.0000000' AS DATETIME2(7)), 1500.00, N'Electricity Bill', 2, 1, CAST(N'2026-11-06T11:30:48.5633333' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (10002, 2, 1, CAST(N'2026-11-03T00:00:00.0000000' AS DATETIME2(7)), 1300.00, N'Electricity  Bill', 3, 1, CAST(N'2026-11-20T18:02:09.2600000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20002, 1, 1, CAST(N'2026-11-23T00:00:00.0000000' AS DATETIME2(7)), 20000.00, N'Rent for shop', 1, 1, CAST(N'2026-11-23T14:16:00.7466667' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20003, 4, 1, CAST(N'2026-09-10T00:00:00.0000000' AS DATETIME2(7)), 1000.00, N'Other', 1, 1, CAST(N'2026-11-23T14:16:35.5400000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20004, 7, 1, CAST(N'2026-10-23T00:00:00.0000000' AS DATETIME2(7)), 500.00, N'Other', 1, 1, CAST(N'2026-11-23T14:18:02.2100000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20005, 7, 1, CAST(N'2026-10-23T00:00:00.0000000' AS DATETIME2(7)), 500.00, N'Other', 1, 1, CAST(N'2026-11-23T14:18:02.2100000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20006, 3, 1, CAST(N'2026-11-28T00:00:00.0000000' AS DATETIME2(7)), 10000.00, N'Salary', 18, 2, CAST(N'2026-11-28T12:15:39.3600000' AS DATETIME2(7)), 2);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20007, 1, 1, CAST(N'2026-10-15T00:00:00.0000000' AS DATETIME2(7)), 5000.00, N'Rent', 13, 2, CAST(N'2026-11-28T12:16:31.5433333' AS DATETIME2(7)), 2);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20008, 9, 1, CAST(N'2026-09-15T00:00:00.0000000' AS DATETIME2(7)), 20.00, N'test', 12, 2, CAST(N'2026-11-28T12:17:47.7133333' AS DATETIME2(7)), 2);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20009, 9, 1, CAST(N'2026-11-28T00:00:00.0000000' AS DATETIME2(7)), 5555.00, N'ftrgzerd', 14, 2, CAST(N'2026-11-28T15:15:09.8400000' AS DATETIME2(7)), 2);
INSERT INTO [dbo].[Expense] ([ExpenseId], [ExpenseCategoryId], [BranchId], [ExpenseDate], [Amount], [Description], [PaymentMethodId], [CreatedBy], [CreatedDate], [UserId]) VALUES (20010, 3, 1, CAST(N'2026-10-15T00:00:00.0000000' AS DATETIME2(7)), 20500.00, N'gyhjfy', 15, 2, CAST(N'2026-11-28T15:15:45.5633333' AS DATETIME2(7)), 2);
SET IDENTITY_INSERT [dbo].[Expense] OFF;
GO

DBCC CHECKIDENT (N'dbo.Expense', RESEED, 30011) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Purchase] (8 row(s))
SET IDENTITY_INSERT [dbo].[Purchase] ON;
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (1, 3, 1, N'PUR-20261105-635', CAST(N'2026-11-05T00:00:00.0000000' AS DATETIME2(7)), 42000.00, 0.00, 0.00, 42000.00, 2000.00, 40000.00, N'Received', NULL, 1, CAST(N'2026-11-05T17:49:14.6133333' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (2, 10002, 1, N'PUR-20261127-769', CAST(N'2026-11-27T00:00:00.0000000' AS DATETIME2(7)), 30000.00, 0.00, 0.00, 30000.00, 30000.00, 0.00, N'Received', N'1,00,000 Pending ', 2, CAST(N'2026-11-27T17:51:42.6900000' AS DATETIME2(7)), 2);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (10002, 3, 1, N'PUR-20261128-186', CAST(N'2026-11-28T00:00:00.0000000' AS DATETIME2(7)), 40000.00, 0.00, 0.00, 40000.00, 5000.00, 35000.00, N'Received', NULL, 1, CAST(N'2026-11-28T12:23:52.1933333' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (20003, 10002, 1, N'PUR-TEST-138', CAST(N'2026-11-30T00:00:00.0000000' AS DATETIME2(7)), 30000.00, 0.00, 0.00, 30000.00, 30000.00, 0.00, N'Received', NULL, 1, CAST(N'2026-11-30T17:14:50.0100000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (20004, 10002, 1, N'PUR-TEST-138', CAST(N'2026-11-30T00:00:00.0000000' AS DATETIME2(7)), 30000.00, 0.00, 0.00, 30000.00, 30000.00, 0.00, N'Received', NULL, 1, CAST(N'2026-11-30T17:15:25.1066667' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (20005, 10002, 1, N'PUR-TEST-126', CAST(N'2026-11-30T00:00:00.0000000' AS DATETIME2(7)), 30000.00, 0.00, 0.00, 30000.00, 30000.00, 0.00, N'Received', NULL, 9, CAST(N'2026-11-30T17:24:19.9600000' AS DATETIME2(7)), 9);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (20006, 10002, 1, N'PUR-TEST-500', CAST(N'2026-11-30T00:00:00.0000000' AS DATETIME2(7)), 30000.00, 0.00, 0.00, 30000.00, 30000.00, 0.00, N'Received', NULL, 9, CAST(N'2026-11-30T17:42:48.1266667' AS DATETIME2(7)), 9);
INSERT INTO [dbo].[Purchase] ([PurchaseId], [SupplierId], [BranchId], [InvoiceNumber], [PurchaseDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (20007, 10002, 1, N'PUR-TEST-695', CAST(N'2026-11-30T00:00:00.0000000' AS DATETIME2(7)), 30000.00, 0.00, 0.00, 30000.00, 30000.00, 0.00, N'Received', NULL, 9, CAST(N'2026-11-30T17:51:25.8400000' AS DATETIME2(7)), 9);
SET IDENTITY_INSERT [dbo].[Purchase] OFF;
GO

DBCC CHECKIDENT (N'dbo.Purchase', RESEED, 30001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[SalesInvoice] (8 row(s))
SET IDENTITY_INSERT [dbo].[SalesInvoice] ON;
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (3, 1, NULL, N'INV-20261130-8691', CAST(N'2026-11-30T17:04:36.0766667' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 1, CAST(N'2026-11-30T17:04:36.0766667' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (4, 1, NULL, N'INV-20261130-3058', CAST(N'2026-11-30T17:12:54.4233333' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 1, CAST(N'2026-11-30T17:12:54.4233333' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (5, 1, NULL, N'INV-20261130-4086', CAST(N'2026-11-30T17:13:45.0866667' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 1, CAST(N'2026-11-30T17:13:45.0866667' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (6, 1, NULL, N'INV-20261130-1477', CAST(N'2026-11-30T17:14:49.8900000' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 1, CAST(N'2026-11-30T17:14:49.8900000' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (7, 1, NULL, N'INV-20261130-3740', CAST(N'2026-11-30T17:15:25.0233333' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 1, CAST(N'2026-11-30T17:15:25.0233333' AS DATETIME2(7)), 1);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (8, 1, NULL, N'INV-20261130-7653', CAST(N'2026-11-30T17:24:19.8700000' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 9, CAST(N'2026-11-30T17:24:19.8700000' AS DATETIME2(7)), 9);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (9, 1, NULL, N'INV-20261130-5201', CAST(N'2026-11-30T17:42:48.0133333' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 9, CAST(N'2026-11-30T17:42:48.0133333' AS DATETIME2(7)), 9);
INSERT INTO [dbo].[SalesInvoice] ([SalesInvoiceId], [BranchId], [CustomerId], [InvoiceNumber], [InvoiceDate], [SubTotal], [Discount], [TaxAmount], [GrandTotal], [PaidAmount], [DueAmount], [Status], [Notes], [CreatedBy], [CreatedDate], [UserId]) VALUES (10, 1, NULL, N'INV-20261130-4953', CAST(N'2026-11-30T17:51:25.7266667' AS DATETIME2(7)), 15000.00, 0.00, 0.00, 15000.00, 15000.00, 0.00, N'Completed', NULL, 9, CAST(N'2026-11-30T17:51:25.7266667' AS DATETIME2(7)), 9);
SET IDENTITY_INSERT [dbo].[SalesInvoice] OFF;
GO

DBCC CHECKIDENT (N'dbo.SalesInvoice', RESEED, 10001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[Warehouse] (1 row(s))
SET IDENTITY_INSERT [dbo].[Warehouse] ON;
INSERT INTO [dbo].[Warehouse] ([WarehouseId], [BranchId], [WarehouseName], [Location], [IsActive], [CreatedDate]) VALUES (1, 1, N'Main Showroom Inventory', N'Display & Main Stock Room', 1, CAST(N'2026-11-05T10:29:46.6273446' AS DATETIME2(7)));
SET IDENTITY_INSERT [dbo].[Warehouse] OFF;
GO

DBCC CHECKIDENT (N'dbo.Warehouse', RESEED, 1) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[PurchaseItem] (9 row(s))
SET IDENTITY_INSERT [dbo].[PurchaseItem] ON;
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (1, 1, 2, 2, 1000.00, 0.00, 0.00, 2000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (2, 1, 2, 2, 20000.00, 0.00, 0.00, 40000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (10002, 2, 1002, 2, 15000.00, 0.00, 0.00, 30000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (20002, 10002, 2, 2, 20000.00, 0.00, 0.00, 40000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (30002, 20003, 1, 2, 15000.00, 0.00, 0.00, 30000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (30003, 20004, 1, 2, 15000.00, 0.00, 0.00, 30000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (30004, 20005, 1, 2, 15000.00, 0.00, 0.00, 30000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (30005, 20006, 1, 2, 15000.00, 0.00, 0.00, 30000.00);
INSERT INTO [dbo].[PurchaseItem] ([PurchaseItemId], [PurchaseId], [ProductId], [Quantity], [UnitCost], [Discount], [TaxAmount], [TotalAmount]) VALUES (30006, 20007, 1, 2, 15000.00, 0.00, 0.00, 30000.00);
SET IDENTITY_INSERT [dbo].[PurchaseItem] OFF;
GO

DBCC CHECKIDENT (N'dbo.PurchaseItem', RESEED, 40001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[SalesInvoiceItem] (8 row(s))
SET IDENTITY_INSERT [dbo].[SalesInvoiceItem] ON;
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (1, 3, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (2, 4, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (3, 5, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (4, 6, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (5, 7, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (6, 8, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (7, 9, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
INSERT INTO [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId], [SalesInvoiceId], [ProductId], [Quantity], [UnitPrice], [Discount], [TaxAmount], [TotalAmount]) VALUES (8, 10, 1, 1, 15000.00, 0.00, 0.00, 15000.00);
SET IDENTITY_INSERT [dbo].[SalesInvoiceItem] OFF;
GO

DBCC CHECKIDENT (N'dbo.SalesInvoiceItem', RESEED, 10001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[SalesPayment] (8 row(s))
SET IDENTITY_INSERT [dbo].[SalesPayment] ON;
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (1, 3, 1, 15000.00, NULL, CAST(N'2026-11-30T17:04:36.1033333' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (2, 4, 1, 15000.00, NULL, CAST(N'2026-11-30T17:12:54.4400000' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (3, 5, 1, 15000.00, NULL, CAST(N'2026-11-30T17:13:45.0900000' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (4, 6, 1, 15000.00, NULL, CAST(N'2026-11-30T17:14:49.9100000' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (5, 7, 1, 15000.00, NULL, CAST(N'2026-11-30T17:15:25.0333333' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (6, 8, 1, 15000.00, NULL, CAST(N'2026-11-30T17:24:19.8800000' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (7, 9, 1, 15000.00, NULL, CAST(N'2026-11-30T17:42:48.0300000' AS DATETIME2(7)), NULL);
INSERT INTO [dbo].[SalesPayment] ([SalesPaymentId], [SalesInvoiceId], [PaymentMethodId], [Amount], [TransactionReference], [PaymentDate], [CreatedBy]) VALUES (8, 10, 1, 15000.00, NULL, CAST(N'2026-11-30T17:51:25.7400000' AS DATETIME2(7)), NULL);
SET IDENTITY_INSERT [dbo].[SalesPayment] OFF;
GO

DBCC CHECKIDENT (N'dbo.SalesPayment', RESEED, 10001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[StockBalance] (3 row(s))
SET IDENTITY_INSERT [dbo].[StockBalance] ON;
INSERT INTO [dbo].[StockBalance] ([StockBalanceId], [ProductId], [WarehouseId], [QuantityOnHand], [QuantityReserved], [ReorderLevel], [LastUpdated]) VALUES (1, 1, 1, 6, 0, 5, CAST(N'2026-11-05T10:55:10.4127514' AS DATETIME2(7)));
INSERT INTO [dbo].[StockBalance] ([StockBalanceId], [ProductId], [WarehouseId], [QuantityOnHand], [QuantityReserved], [ReorderLevel], [LastUpdated]) VALUES (2, 2, 1, 6, 0, 5, CAST(N'2026-11-05T12:19:14.6401593' AS DATETIME2(7)));
INSERT INTO [dbo].[StockBalance] ([StockBalanceId], [ProductId], [WarehouseId], [QuantityOnHand], [QuantityReserved], [ReorderLevel], [LastUpdated]) VALUES (10002, 1002, 1, 2, 0, 5, CAST(N'2026-11-27T12:21:42.8244349' AS DATETIME2(7)));
SET IDENTITY_INSERT [dbo].[StockBalance] OFF;
GO

DBCC CHECKIDENT (N'dbo.StockBalance', RESEED, 20001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[DeviceUnit] (11 row(s))
SET IDENTITY_INSERT [dbo].[DeviceUnit] ON;
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (1, 1, NULL, N'354892110293841', N'354892110293842', N'C39XYZ001APL', 1, 3, CAST(N'2026-11-30T17:51:25.7400000' AS DATETIME2(7)), CAST(N'2027-11-30T17:51:25.7400000' AS DATETIME2(7)), CAST(N'2026-11-05T16:25:10.4100000' AS DATETIME2(7)), 78000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (2, 1, NULL, N'354892110293843', N'354892110293844', N'C39XYZ002APL', 1, 1, CAST(N'2026-11-05T16:25:10.4100000' AS DATETIME2(7)), NULL, CAST(N'2026-11-05T16:25:10.4100000' AS DATETIME2(7)), 78000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (3, 1, NULL, N'354892110293845', N'354892110293846', N'C39XYZ003APL', 1, 1, CAST(N'2026-11-05T16:25:10.4100000' AS DATETIME2(7)), NULL, CAST(N'2026-11-05T16:25:10.4100000' AS DATETIME2(7)), 78000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (4, 2, 1, N'354892110293745', NULL, NULL, 1, 1, CAST(N'2026-11-05T17:49:14.6533333' AS DATETIME2(7)), NULL, CAST(N'2026-11-05T17:49:14.6533333' AS DATETIME2(7)), 1000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (5, 2, 1, N'354894521698532', NULL, NULL, 1, 1, CAST(N'2026-11-05T17:49:14.6533333' AS DATETIME2(7)), NULL, CAST(N'2026-11-05T17:49:14.6533333' AS DATETIME2(7)), 1000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (6, 2, 2, N'354892110293345', NULL, NULL, 1, 1, CAST(N'2026-11-05T17:49:14.6633333' AS DATETIME2(7)), NULL, CAST(N'2026-11-05T17:49:14.6633333' AS DATETIME2(7)), 20000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (7, 2, 2, N'354892110456325', NULL, NULL, 1, 1, CAST(N'2026-11-05T17:49:14.6666667' AS DATETIME2(7)), NULL, CAST(N'2026-11-05T17:49:14.6666667' AS DATETIME2(7)), 20000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (10002, 1002, 10002, N'4141414141414141414', NULL, NULL, 1, 1, CAST(N'2026-11-27T17:51:42.8466667' AS DATETIME2(7)), NULL, CAST(N'2026-11-27T17:51:42.8466667' AS DATETIME2(7)), 15000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (10003, 1002, 10002, N'141414142254424252525252', NULL, NULL, 1, 1, CAST(N'2026-11-27T17:51:42.8533333' AS DATETIME2(7)), NULL, CAST(N'2026-11-27T17:51:42.8533333' AS DATETIME2(7)), 15000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (20002, 2, 20002, N'4444646465464654654', NULL, NULL, 1, 1, CAST(N'2026-11-28T12:23:52.2300000' AS DATETIME2(7)), NULL, CAST(N'2026-11-28T12:23:52.2300000' AS DATETIME2(7)), 20000.00, NULL);
INSERT INTO [dbo].[DeviceUnit] ([DeviceUnitId], [ProductId], [PurchaseItemId], [IMEI1], [IMEI2], [SerialNumber], [WarehouseId], [CurrentStatus], [WarrantyStartDate], [WarrantyEndDate], [CreatedDate], [CostPrice], [Notes]) VALUES (20003, 2, 20002, N'5655656565656565654', NULL, NULL, 1, 1, CAST(N'2026-11-28T12:23:52.2366667' AS DATETIME2(7)), NULL, CAST(N'2026-11-28T12:23:52.2366667' AS DATETIME2(7)), 20000.00, NULL);
SET IDENTITY_INSERT [dbo].[DeviceUnit] OFF;
GO

DBCC CHECKIDENT (N'dbo.DeviceUnit', RESEED, 30001) WITH NO_INFOMSGS;
GO

-- Data for [dbo].[SalesItemSerial] (8 row(s))
SET IDENTITY_INSERT [dbo].[SalesItemSerial] ON;
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (1, 1, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (2, 2, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (3, 3, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (4, 4, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (5, 5, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (6, 6, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (7, 7, 1, 0);
INSERT INTO [dbo].[SalesItemSerial] ([SalesItemSerialId], [SalesInvoiceItemId], [DeviceUnitId], [IsReturned]) VALUES (8, 8, 1, 0);
SET IDENTITY_INSERT [dbo].[SalesItemSerial] OFF;
GO

DBCC CHECKIDENT (N'dbo.SalesItemSerial', RESEED, 10001) WITH NO_INFOMSGS;
GO

-- ============================================================================
-- 4. CREATE FOREIGN KEY CONSTRAINTS
-- ============================================================================

ALTER TABLE [dbo].[Branch] WITH CHECK ADD CONSTRAINT [FK_Branch_Company] FOREIGN KEY ([CompanyId])
REFERENCES [dbo].[Company] ([CompanyId]);
ALTER TABLE [dbo].[Branch] CHECK CONSTRAINT [FK_Branch_Company];
GO
ALTER TABLE [dbo].[DeviceUnit] WITH CHECK ADD CONSTRAINT [FK_DeviceUnit_PurchaseItem] FOREIGN KEY ([PurchaseItemId])
REFERENCES [dbo].[PurchaseItem] ([PurchaseItemId]);
ALTER TABLE [dbo].[DeviceUnit] CHECK CONSTRAINT [FK_DeviceUnit_PurchaseItem];
GO
ALTER TABLE [dbo].[DeviceUnit] WITH CHECK ADD CONSTRAINT [FK_DeviceUnit_Warehouse] FOREIGN KEY ([WarehouseId])
REFERENCES [dbo].[Warehouse] ([WarehouseId]);
ALTER TABLE [dbo].[DeviceUnit] CHECK CONSTRAINT [FK_DeviceUnit_Warehouse];
GO
ALTER TABLE [dbo].[Expense] WITH CHECK ADD CONSTRAINT [FK_Expense_Branch] FOREIGN KEY ([BranchId])
REFERENCES [dbo].[Branch] ([BranchId]);
ALTER TABLE [dbo].[Expense] CHECK CONSTRAINT [FK_Expense_Branch];
GO
ALTER TABLE [dbo].[Expense] WITH CHECK ADD CONSTRAINT [FK_Expense_Category] FOREIGN KEY ([ExpenseCategoryId])
REFERENCES [dbo].[ExpenseCategory] ([ExpenseCategoryId]);
ALTER TABLE [dbo].[Expense] CHECK CONSTRAINT [FK_Expense_Category];
GO
ALTER TABLE [dbo].[Expense] WITH CHECK ADD CONSTRAINT [FK_Expense_Method] FOREIGN KEY ([PaymentMethodId])
REFERENCES [dbo].[PaymentMethod] ([PaymentMethodId]);
ALTER TABLE [dbo].[Expense] CHECK CONSTRAINT [FK_Expense_Method];
GO
ALTER TABLE [dbo].[ProductSpecification] WITH CHECK ADD CONSTRAINT [FK_ProductSpecification_Model] FOREIGN KEY ([ProductModelId])
REFERENCES [dbo].[ProductModel] ([ProductModelId]);
ALTER TABLE [dbo].[ProductSpecification] CHECK CONSTRAINT [FK_ProductSpecification_Model];
GO
ALTER TABLE [dbo].[Purchase] WITH CHECK ADD CONSTRAINT [FK_Purchase_Branch] FOREIGN KEY ([BranchId])
REFERENCES [dbo].[Branch] ([BranchId]);
ALTER TABLE [dbo].[Purchase] CHECK CONSTRAINT [FK_Purchase_Branch];
GO
ALTER TABLE [dbo].[Purchase] WITH CHECK ADD CONSTRAINT [FK_Purchase_Supplier] FOREIGN KEY ([SupplierId])
REFERENCES [dbo].[Supplier] ([SupplierId]);
ALTER TABLE [dbo].[Purchase] CHECK CONSTRAINT [FK_Purchase_Supplier];
GO
ALTER TABLE [dbo].[PurchaseItem] WITH CHECK ADD CONSTRAINT [FK_PurchaseItem_Purchase] FOREIGN KEY ([PurchaseId])
REFERENCES [dbo].[Purchase] ([PurchaseId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[PurchaseItem] CHECK CONSTRAINT [FK_PurchaseItem_Purchase];
GO
ALTER TABLE [dbo].[PurchasePayment] WITH CHECK ADD CONSTRAINT [FK_PurchasePayment_Method] FOREIGN KEY ([PaymentMethodId])
REFERENCES [dbo].[PaymentMethod] ([PaymentMethodId]);
ALTER TABLE [dbo].[PurchasePayment] CHECK CONSTRAINT [FK_PurchasePayment_Method];
GO
ALTER TABLE [dbo].[PurchasePayment] WITH CHECK ADD CONSTRAINT [FK_PurchasePayment_Purchase] FOREIGN KEY ([PurchaseId])
REFERENCES [dbo].[Purchase] ([PurchaseId]);
ALTER TABLE [dbo].[PurchasePayment] CHECK CONSTRAINT [FK_PurchasePayment_Purchase];
GO
ALTER TABLE [dbo].[RepairJob] WITH CHECK ADD CONSTRAINT [FK_RepairJob_Customer] FOREIGN KEY ([CustomerId])
REFERENCES [dbo].[Customer] ([CustomerId]);
ALTER TABLE [dbo].[RepairJob] CHECK CONSTRAINT [FK_RepairJob_Customer];
GO
ALTER TABLE [dbo].[RepairJob] WITH CHECK ADD CONSTRAINT [FK_RepairJob_Unit] FOREIGN KEY ([DeviceUnitId])
REFERENCES [dbo].[DeviceUnit] ([DeviceUnitId]);
ALTER TABLE [dbo].[RepairJob] CHECK CONSTRAINT [FK_RepairJob_Unit];
GO
ALTER TABLE [dbo].[RepairJob] WITH CHECK ADD CONSTRAINT [FK_RepairJob_Warranty] FOREIGN KEY ([WarrantyClaimId])
REFERENCES [dbo].[WarrantyClaim] ([WarrantyClaimId]);
ALTER TABLE [dbo].[RepairJob] CHECK CONSTRAINT [FK_RepairJob_Warranty];
GO
ALTER TABLE [dbo].[RepairJobPart] WITH CHECK ADD CONSTRAINT [FK_RepairJobPart_Job] FOREIGN KEY ([RepairJobId])
REFERENCES [dbo].[RepairJob] ([RepairJobId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[RepairJobPart] CHECK CONSTRAINT [FK_RepairJobPart_Job];
GO
ALTER TABLE [dbo].[RepairStatusHistory] WITH CHECK ADD CONSTRAINT [FK_RepairStatusHistory_Job] FOREIGN KEY ([RepairJobId])
REFERENCES [dbo].[RepairJob] ([RepairJobId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[RepairStatusHistory] CHECK CONSTRAINT [FK_RepairStatusHistory_Job];
GO
ALTER TABLE [dbo].[RolePermission] WITH CHECK ADD CONSTRAINT [FK_RolePermission_Permission] FOREIGN KEY ([PermissionId])
REFERENCES [dbo].[Permission] ([PermissionId]);
ALTER TABLE [dbo].[RolePermission] CHECK CONSTRAINT [FK_RolePermission_Permission];
GO
ALTER TABLE [dbo].[RolePermission] WITH CHECK ADD CONSTRAINT [FK_RolePermission_Role] FOREIGN KEY ([RoleId])
REFERENCES [dbo].[Role] ([RoleId]);
ALTER TABLE [dbo].[RolePermission] CHECK CONSTRAINT [FK_RolePermission_Role];
GO
ALTER TABLE [dbo].[SalesExchange] WITH CHECK ADD CONSTRAINT [FK_SalesExchange_Invoice] FOREIGN KEY ([NewSalesInvoiceId])
REFERENCES [dbo].[SalesInvoice] ([SalesInvoiceId]);
ALTER TABLE [dbo].[SalesExchange] CHECK CONSTRAINT [FK_SalesExchange_Invoice];
GO
ALTER TABLE [dbo].[SalesExchange] WITH CHECK ADD CONSTRAINT [FK_SalesExchange_Return] FOREIGN KEY ([SalesReturnId])
REFERENCES [dbo].[SalesReturn] ([SalesReturnId]);
ALTER TABLE [dbo].[SalesExchange] CHECK CONSTRAINT [FK_SalesExchange_Return];
GO
ALTER TABLE [dbo].[SalesInvoice] WITH CHECK ADD CONSTRAINT [FK_SalesInvoice_Branch] FOREIGN KEY ([BranchId])
REFERENCES [dbo].[Branch] ([BranchId]);
ALTER TABLE [dbo].[SalesInvoice] CHECK CONSTRAINT [FK_SalesInvoice_Branch];
GO
ALTER TABLE [dbo].[SalesInvoice] WITH CHECK ADD CONSTRAINT [FK_SalesInvoice_Customer] FOREIGN KEY ([CustomerId])
REFERENCES [dbo].[Customer] ([CustomerId]);
ALTER TABLE [dbo].[SalesInvoice] CHECK CONSTRAINT [FK_SalesInvoice_Customer];
GO
ALTER TABLE [dbo].[SalesInvoiceItem] WITH CHECK ADD CONSTRAINT [FK_SalesInvoiceItem_Invoice] FOREIGN KEY ([SalesInvoiceId])
REFERENCES [dbo].[SalesInvoice] ([SalesInvoiceId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[SalesInvoiceItem] CHECK CONSTRAINT [FK_SalesInvoiceItem_Invoice];
GO
ALTER TABLE [dbo].[SalesItemSerial] WITH CHECK ADD CONSTRAINT [FK_SalesItemSerial_Item] FOREIGN KEY ([SalesInvoiceItemId])
REFERENCES [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[SalesItemSerial] CHECK CONSTRAINT [FK_SalesItemSerial_Item];
GO
ALTER TABLE [dbo].[SalesItemSerial] WITH CHECK ADD CONSTRAINT [FK_SalesItemSerial_Unit] FOREIGN KEY ([DeviceUnitId])
REFERENCES [dbo].[DeviceUnit] ([DeviceUnitId]);
ALTER TABLE [dbo].[SalesItemSerial] CHECK CONSTRAINT [FK_SalesItemSerial_Unit];
GO
ALTER TABLE [dbo].[SalesPayment] WITH CHECK ADD CONSTRAINT [FK_SalesPayment_Invoice] FOREIGN KEY ([SalesInvoiceId])
REFERENCES [dbo].[SalesInvoice] ([SalesInvoiceId]);
ALTER TABLE [dbo].[SalesPayment] CHECK CONSTRAINT [FK_SalesPayment_Invoice];
GO
ALTER TABLE [dbo].[SalesPayment] WITH CHECK ADD CONSTRAINT [FK_SalesPayment_Method] FOREIGN KEY ([PaymentMethodId])
REFERENCES [dbo].[PaymentMethod] ([PaymentMethodId]);
ALTER TABLE [dbo].[SalesPayment] CHECK CONSTRAINT [FK_SalesPayment_Method];
GO
ALTER TABLE [dbo].[SalesReturn] WITH CHECK ADD CONSTRAINT [FK_SalesReturn_Customer] FOREIGN KEY ([CustomerId])
REFERENCES [dbo].[Customer] ([CustomerId]);
ALTER TABLE [dbo].[SalesReturn] CHECK CONSTRAINT [FK_SalesReturn_Customer];
GO
ALTER TABLE [dbo].[SalesReturn] WITH CHECK ADD CONSTRAINT [FK_SalesReturn_Invoice] FOREIGN KEY ([SalesInvoiceId])
REFERENCES [dbo].[SalesInvoice] ([SalesInvoiceId]);
ALTER TABLE [dbo].[SalesReturn] CHECK CONSTRAINT [FK_SalesReturn_Invoice];
GO
ALTER TABLE [dbo].[SalesReturnItem] WITH CHECK ADD CONSTRAINT [FK_SalesReturnItem_InvoiceItem] FOREIGN KEY ([SalesInvoiceItemId])
REFERENCES [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId]);
ALTER TABLE [dbo].[SalesReturnItem] CHECK CONSTRAINT [FK_SalesReturnItem_InvoiceItem];
GO
ALTER TABLE [dbo].[SalesReturnItem] WITH CHECK ADD CONSTRAINT [FK_SalesReturnItem_Return] FOREIGN KEY ([SalesReturnId])
REFERENCES [dbo].[SalesReturn] ([SalesReturnId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[SalesReturnItem] CHECK CONSTRAINT [FK_SalesReturnItem_Return];
GO
ALTER TABLE [dbo].[SalesReturnPayment] WITH CHECK ADD CONSTRAINT [FK_SalesReturnPayment_Method] FOREIGN KEY ([PaymentMethodId])
REFERENCES [dbo].[PaymentMethod] ([PaymentMethodId]);
ALTER TABLE [dbo].[SalesReturnPayment] CHECK CONSTRAINT [FK_SalesReturnPayment_Method];
GO
ALTER TABLE [dbo].[SalesReturnPayment] WITH CHECK ADD CONSTRAINT [FK_SalesReturnPayment_Return] FOREIGN KEY ([SalesReturnId])
REFERENCES [dbo].[SalesReturn] ([SalesReturnId]);
ALTER TABLE [dbo].[SalesReturnPayment] CHECK CONSTRAINT [FK_SalesReturnPayment_Return];
GO
ALTER TABLE [dbo].[SalesReturnSerial] WITH CHECK ADD CONSTRAINT [FK_SalesReturnSerial_Item] FOREIGN KEY ([SalesReturnItemId])
REFERENCES [dbo].[SalesReturnItem] ([SalesReturnItemId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[SalesReturnSerial] CHECK CONSTRAINT [FK_SalesReturnSerial_Item];
GO
ALTER TABLE [dbo].[SalesReturnSerial] WITH CHECK ADD CONSTRAINT [FK_SalesReturnSerial_Unit] FOREIGN KEY ([DeviceUnitId])
REFERENCES [dbo].[DeviceUnit] ([DeviceUnitId]);
ALTER TABLE [dbo].[SalesReturnSerial] CHECK CONSTRAINT [FK_SalesReturnSerial_Unit];
GO
ALTER TABLE [dbo].[StockBalance] WITH CHECK ADD CONSTRAINT [FK_StockBalance_Warehouse] FOREIGN KEY ([WarehouseId])
REFERENCES [dbo].[Warehouse] ([WarehouseId]);
ALTER TABLE [dbo].[StockBalance] CHECK CONSTRAINT [FK_StockBalance_Warehouse];
GO
ALTER TABLE [dbo].[StockMovement] WITH CHECK ADD CONSTRAINT [FK_StockMovement_Warehouse] FOREIGN KEY ([WarehouseId])
REFERENCES [dbo].[Warehouse] ([WarehouseId]);
ALTER TABLE [dbo].[StockMovement] CHECK CONSTRAINT [FK_StockMovement_Warehouse];
GO
ALTER TABLE [dbo].[StockMovementItem] WITH CHECK ADD CONSTRAINT [FK_StockMovementItem_Movement] FOREIGN KEY ([StockMovementId])
REFERENCES [dbo].[StockMovement] ([StockMovementId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[StockMovementItem] CHECK CONSTRAINT [FK_StockMovementItem_Movement];
GO
ALTER TABLE [dbo].[StockMovementSerial] WITH CHECK ADD CONSTRAINT [FK_StockMovementSerial_Item] FOREIGN KEY ([StockMovementItemId])
REFERENCES [dbo].[StockMovementItem] ([StockMovementItemId]) ON DELETE CASCADE;
ALTER TABLE [dbo].[StockMovementSerial] CHECK CONSTRAINT [FK_StockMovementSerial_Item];
GO
ALTER TABLE [dbo].[StockMovementSerial] WITH CHECK ADD CONSTRAINT [FK_StockMovementSerial_Unit] FOREIGN KEY ([DeviceUnitId])
REFERENCES [dbo].[DeviceUnit] ([DeviceUnitId]);
ALTER TABLE [dbo].[StockMovementSerial] CHECK CONSTRAINT [FK_StockMovementSerial_Unit];
GO
ALTER TABLE [dbo].[UserRole] WITH CHECK ADD CONSTRAINT [FK_UserRole_Role] FOREIGN KEY ([RoleId])
REFERENCES [dbo].[Role] ([RoleId]);
ALTER TABLE [dbo].[UserRole] CHECK CONSTRAINT [FK_UserRole_Role];
GO
ALTER TABLE [dbo].[Warehouse] WITH CHECK ADD CONSTRAINT [FK_Warehouse_Branch] FOREIGN KEY ([BranchId])
REFERENCES [dbo].[Branch] ([BranchId]);
ALTER TABLE [dbo].[Warehouse] CHECK CONSTRAINT [FK_Warehouse_Branch];
GO
ALTER TABLE [dbo].[WarrantyClaim] WITH CHECK ADD CONSTRAINT [FK_WarrantyClaim_Customer] FOREIGN KEY ([CustomerId])
REFERENCES [dbo].[Customer] ([CustomerId]);
ALTER TABLE [dbo].[WarrantyClaim] CHECK CONSTRAINT [FK_WarrantyClaim_Customer];
GO
ALTER TABLE [dbo].[WarrantyClaim] WITH CHECK ADD CONSTRAINT [FK_WarrantyClaim_InvoiceItem] FOREIGN KEY ([SalesInvoiceItemId])
REFERENCES [dbo].[SalesInvoiceItem] ([SalesInvoiceItemId]);
ALTER TABLE [dbo].[WarrantyClaim] CHECK CONSTRAINT [FK_WarrantyClaim_InvoiceItem];
GO
ALTER TABLE [dbo].[WarrantyClaim] WITH CHECK ADD CONSTRAINT [FK_WarrantyClaim_Unit] FOREIGN KEY ([DeviceUnitId])
REFERENCES [dbo].[DeviceUnit] ([DeviceUnitId]);
ALTER TABLE [dbo].[WarrantyClaim] CHECK CONSTRAINT [FK_WarrantyClaim_Unit];
GO

-- ============================================================================
-- 5. CREATE VIEWS, FUNCTIONS, STORED PROCEDURES, AND TRIGGERS
-- ============================================================================

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[AddBrand]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 8. AddBrand
CREATE   PROCEDURE dbo.AddBrand
    @BrandName VARCHAR(100)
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
        SET IsDelete = 0, IsActive = 1, CreatedDate = GETDATE()
        WHERE BrandName = @BrandName;
    END
    ELSE
    BEGIN
        INSERT INTO dbo.Brand (BrandName, IsActive, IsDelete, CreatedDate)
        VALUES (@BrandName, 1, 0, GETDATE());
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[AddCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 3. AddCategory
CREATE   PROCEDURE dbo.AddCategory
    @CategoryName VARCHAR(100)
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
        SET IsDelete = 0, IsActive = 1, CreatedDate = GETDATE()
        WHERE CategoryName = @CategoryName;
    END
    ELSE
    BEGIN
        INSERT INTO dbo.Category (CategoryName, IsActive, IsDelete, CreatedDate)
        VALUES (@CategoryName, 1, 0, GETDATE());
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[AddProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE PROCEDURE dbo.AddProduct	
(
	@Name  AS VARCHAR(256),
	@Price AS DECIMAL(18,4),
	@Size AS VARCHAR(64)
)
AS 
BEGIN
	INSERT INTO dbo.Product
	(	
		Name,
		Price, 
		Size, 
		CreatedBY,
		UserId
	)
	VALUES
	(
		@Name, -- Name - varchar(500)
		@Price, -- Price - decimal(18, 2)
		@Size, -- Size - varchar(100)
		1,
		1
	);
END
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[DeleteBrand]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 10. DeleteBrand
CREATE   PROCEDURE dbo.DeleteBrand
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[DeleteCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 5. DeleteCategory
CREATE   PROCEDURE dbo.DeleteCategory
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[DeleteProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 3. Create or Alter DeleteProduct (Soft Delete)
CREATE   PROCEDURE dbo.DeleteProduct
    @ProductId INT,
    @ModifiedBy INT = 1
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
        IsActive = 0,
        ModifiedBy = ISNULL(@ModifiedBy, 1),
        ModifiedDate = GETDATE()
    WHERE ProductId = @ProductId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetBrandById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 7. GetBrandById
CREATE   PROCEDURE dbo.GetBrandById
    @BrandId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT BrandId, BrandName, IsActive, CreatedDate
    FROM dbo.Brand
    WHERE BrandId = @BrandId AND IsDelete = 0;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetBrands]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- ==========================================================
-- BRAND STORED PROCEDURES
-- ==========================================================

-- 6. GetBrands
CREATE   PROCEDURE dbo.GetBrands
AS
BEGIN
    SET NOCOUNT ON;
    SELECT BrandId, BrandName, IsActive, CreatedDate
    FROM dbo.Brand
    WHERE IsDelete = 0
    ORDER BY BrandName ASC;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetCategories]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO
-- ==========================================================
-- CATEGORY STORED PROCEDURES
-- ==========================================================

-- 1. GetCategories
CREATE   PROCEDURE dbo.GetCategories
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryId, CategoryName, IsActive, CreatedDate
    FROM dbo.Category
    WHERE IsDelete = 0
    ORDER BY CategoryName ASC;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetCategoryById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 2. GetCategoryById
CREATE   PROCEDURE dbo.GetCategoryById
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryId, CategoryName, IsActive, CreatedDate
    FROM dbo.Category
    WHERE CategoryId = @CategoryId AND IsDelete = 0;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 7. Update GetProduct Stored Procedure
CREATE   PROCEDURE dbo.GetProduct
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
        p.Size,
        p.CreatedDate,
        p.CategoryId,
        p.BrandId
    INTO #TempProduct
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE p.IsActive = 1  
      AND p.IsDelete = 0 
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
        Size,
        CreatedDate,
        CategoryId,
        BrandId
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetProduct1]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE PROCEDURE dbo.GetProduct1
(
	@PageNo INT,
	@PageSize INT,
    @SearchText VARCHAR(100) = NULL
)
AS
BEGIN
	SELECT 
		ProductId, 
		Name, 
		Price, 
		Size, 
		CreatedDate, 
		CategoryId, 
		BrandId, 
		UserId 
	FROM 
		dbo.Product
	WHERE	
		IsActive = 1 AND
        (
			@SearchText IS NULL 
			OR [Name] LIKE '%' + @SearchText + '%'
		)
	ORDER BY ProductId
	OFFSET (@PageNo - 1 ) * @PageSize ROW
	FETCH NEXT @PageSize ROWS ONLY;
END
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[GetProductById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO
-- 1. Create or Alter GetProductById
CREATE   PROCEDURE dbo.GetProductById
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
        p.Size,
        p.CreatedDate
    FROM dbo.Product p
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    WHERE p.ProductId = @ProductId
      AND p.IsDelete = 0;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteBrand]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteBrand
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteCategory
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteCustomer]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteCustomer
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
        BEGIN TRY
            DELETE FROM dbo.Customer 
            WHERE CustomerId = @Id
              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
            SELECT CAST(@@ROWCOUNT AS INT) AS Result;
        END TRY
        BEGIN CATCH
            UPDATE dbo.Customer 
            SET IsDelete = 1, IsActive = 0 
            WHERE CustomerId = @Id
              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
            SELECT CAST(@@ROWCOUNT AS INT) AS Result;
        END CATCH
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteExpense]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteExpense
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteExpenseCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteExpenseCategory
    @ExpenseCategoryId INT,
    @Success BIT OUTPUT,
    @Message NVARCHAR(250) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;
    SET @Message = '';

    IF NOT EXISTS (SELECT 1 FROM dbo.ExpenseCategory WHERE ExpenseCategoryId = @ExpenseCategoryId)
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

    DELETE FROM dbo.ExpenseCategory WHERE ExpenseCategoryId = @ExpenseCategoryId;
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeletePaymentMethod]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeletePaymentMethod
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

    -- Check usage strictly for the currently logged-in user's records only
    DECLARE @UsedCount INT = 0;
    SELECT @UsedCount = 
        (SELECT COUNT(1)
         FROM dbo.Expense e
         WHERE e.PaymentMethodId = @PaymentMethodId
           AND ISNULL(e.UserId, ISNULL(e.CreatedBy, 1)) = @OwnerUserId) +
        (SELECT COUNT(1)
         FROM dbo.SalesPayment sp
         LEFT JOIN dbo.SalesInvoice si ON sp.SalesInvoiceId = si.SalesInvoiceId
         WHERE sp.PaymentMethodId = @PaymentMethodId
           AND ISNULL(si.UserId, ISNULL(si.CreatedBy, 1)) = @OwnerUserId) +
        (SELECT COUNT(1)
         FROM dbo.SalesReturnPayment srp
         LEFT JOIN dbo.SalesReturn sr ON srp.SalesReturnId = sr.SalesReturnId
         LEFT JOIN dbo.SalesInvoice si ON sr.SalesInvoiceId = si.SalesInvoiceId
         WHERE srp.PaymentMethodId = @PaymentMethodId
           AND ISNULL(srp.CreatedBy, ISNULL(sr.CreatedBy, ISNULL(si.UserId, 1))) = @OwnerUserId) +
        (SELECT COUNT(1)
         FROM dbo.PurchasePayment pp
         LEFT JOIN dbo.Purchase p ON pp.PurchaseId = p.PurchaseId
         WHERE pp.PaymentMethodId = @PaymentMethodId
           AND ISNULL(p.UserId, ISNULL(p.CreatedBy, 1)) = @OwnerUserId);

    IF @UsedCount > 0
    BEGIN
        SET @Message = 'Cannot delete this payment mode because it is used by ' + CAST(@UsedCount AS NVARCHAR(20)) + ' existing record(s).';
        RETURN;
    END

    UPDATE dbo.PaymentMethod
    SET IsDelete = 1,
        IsActive = 0
    WHERE PaymentMethodId = @PaymentMethodId
      AND ISNULL(UserId, 1) = @OwnerUserId
      AND ISNULL(IsDelete, 0) = 0;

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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteProduct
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_DeleteSupplier]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_DeleteSupplier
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
        BEGIN TRY
            DELETE FROM dbo.Supplier 
            WHERE SupplierId = @Id
              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
            SELECT CAST(@@ROWCOUNT AS INT) AS Result;
        END TRY
        BEGIN CATCH
            UPDATE dbo.Supplier 
            SET IsDelete = 1, IsActive = 0 
            WHERE SupplierId = @Id
              AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId);
            SELECT CAST(@@ROWCOUNT AS INT) AS Result;
        END CATCH
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_EnsureUserPaymentMethods]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_EnsureUserPaymentMethods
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetActiveBrandCount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetActiveBrandCount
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetActiveCategoryCount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetActiveCategoryCount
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetActiveProductCount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetActiveProductCount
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetAvailableDevicesForProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetAvailableDevicesForProduct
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
    JOIN dbo.Product p ON du.ProductId = p.ProductId
    WHERE du.ProductId = @ProductId AND du.CurrentStatus = 1
      AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId)
    ORDER BY du.DeviceUnitId ASC;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetBrandById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetBrandById
    @BrandId INT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        b.BrandId,
        b.BrandName,
        (CASE 
            WHEN COL_LENGTH('dbo.Brand', 'Image') IS NOT NULL AND b.[Image] IS NOT NULL THEN b.[Image]
            WHEN COL_LENGTH('dbo.Brand', 'ImageUrl') IS NOT NULL AND b.ImageUrl IS NOT NULL THEN b.ImageUrl
            ELSE NULL 
        END) AS [Image],
        (CASE 
            WHEN COL_LENGTH('dbo.Brand', 'Image') IS NOT NULL AND b.[Image] IS NOT NULL THEN b.[Image]
            WHEN COL_LENGTH('dbo.Brand', 'ImageUrl') IS NOT NULL AND b.ImageUrl IS NOT NULL THEN b.ImageUrl
            ELSE NULL 
        END) AS ImageUrl,
        (CASE WHEN COL_LENGTH('dbo.Brand', 'IsActive') IS NOT NULL THEN ISNULL(b.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN b.UserId ELSE 1 END) AS UserId,
        b.CreatedDate
    FROM dbo.Brand b
    WHERE b.BrandId = @BrandId
      AND (CASE WHEN COL_LENGTH('dbo.Brand', 'IsDelete') IS NOT NULL THEN ISNULL(b.IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Brand', 'UserId') IS NOT NULL THEN ISNULL(b.UserId, 1) ELSE 1 END) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetBrands]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetBrands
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
        (CASE 
            WHEN COL_LENGTH('dbo.Brand', 'Image') IS NOT NULL AND b.[Image] IS NOT NULL THEN b.[Image]
            WHEN COL_LENGTH('dbo.Brand', 'ImageUrl') IS NOT NULL AND b.ImageUrl IS NOT NULL THEN b.ImageUrl
            ELSE NULL 
        END) AS [Image],
        (CASE 
            WHEN COL_LENGTH('dbo.Brand', 'Image') IS NOT NULL AND b.[Image] IS NOT NULL THEN b.[Image]
            WHEN COL_LENGTH('dbo.Brand', 'ImageUrl') IS NOT NULL AND b.ImageUrl IS NOT NULL THEN b.ImageUrl
            ELSE NULL 
        END) AS ImageUrl,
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetCategories]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetCategories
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
        (CASE 
            WHEN COL_LENGTH('dbo.Category', 'Image') IS NOT NULL AND c.[Image] IS NOT NULL THEN c.[Image]
            WHEN COL_LENGTH('dbo.Category', 'ImageUrl') IS NOT NULL AND c.ImageUrl IS NOT NULL THEN c.ImageUrl
            ELSE NULL 
        END) AS [Image],
        (CASE 
            WHEN COL_LENGTH('dbo.Category', 'Image') IS NOT NULL AND c.[Image] IS NOT NULL THEN c.[Image]
            WHEN COL_LENGTH('dbo.Category', 'ImageUrl') IS NOT NULL AND c.ImageUrl IS NOT NULL THEN c.ImageUrl
            ELSE NULL 
        END) AS ImageUrl,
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetCategoryById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetCategoryById
    @CategoryId INT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        c.CategoryId,
        c.CategoryName,
        (CASE 
            WHEN COL_LENGTH('dbo.Category', 'Image') IS NOT NULL AND c.[Image] IS NOT NULL THEN c.[Image]
            WHEN COL_LENGTH('dbo.Category', 'ImageUrl') IS NOT NULL AND c.ImageUrl IS NOT NULL THEN c.ImageUrl
            ELSE NULL 
        END) AS [Image],
        (CASE 
            WHEN COL_LENGTH('dbo.Category', 'Image') IS NOT NULL AND c.[Image] IS NOT NULL THEN c.[Image]
            WHEN COL_LENGTH('dbo.Category', 'ImageUrl') IS NOT NULL AND c.ImageUrl IS NOT NULL THEN c.ImageUrl
            ELSE NULL 
        END) AS ImageUrl,
        (CASE WHEN COL_LENGTH('dbo.Category', 'IsActive') IS NOT NULL THEN ISNULL(c.IsActive, 1) ELSE 1 END) AS IsActive,
        (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN c.UserId ELSE 1 END) AS UserId,
        c.CreatedDate
    FROM dbo.Category c
    WHERE c.CategoryId = @CategoryId
      AND (CASE WHEN COL_LENGTH('dbo.Category', 'IsDelete') IS NOT NULL THEN ISNULL(c.IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Category', 'UserId') IS NOT NULL THEN ISNULL(c.UserId, 1) ELSE 1 END) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetCustomerById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetCustomerById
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetCustomerByPhone]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetCustomerByPhone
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetCustomerCount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetCustomerCount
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetCustomers]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetCustomers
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetDeviceByIMEI]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetDeviceByIMEI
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
    JOIN dbo.Product p ON du.ProductId = p.ProductId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Warehouse w ON du.WarehouseId = w.WarehouseId
    WHERE (du.IMEI1 = LTRIM(RTRIM(@IMEI)) OR du.IMEI2 = LTRIM(RTRIM(@IMEI)) OR du.SerialNumber = LTRIM(RTRIM(@IMEI)))
      AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetDeviceUnitById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetDeviceUnitById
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
    JOIN dbo.Product p ON du.ProductId = p.ProductId
    LEFT JOIN dbo.Brand b ON p.BrandId = b.BrandId
    LEFT JOIN dbo.Category c ON p.CategoryId = c.CategoryId
    LEFT JOIN dbo.Warehouse w ON du.WarehouseId = w.WarehouseId
    WHERE du.DeviceUnitId = @DeviceUnitId
      AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetDeviceUnits]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetDeviceUnits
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
    JOIN dbo.Product p ON du.ProductId = p.ProductId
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetExpenseById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetExpenseById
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetExpenseCategories]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetExpenseCategories
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ExpenseCategoryId, CategoryName, IsActive 
    FROM dbo.ExpenseCategory 
    ORDER BY CategoryName ASC;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetExpenseCategoryById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetExpenseCategoryById
    @ExpenseCategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ExpenseCategoryId, CategoryName, IsActive 
    FROM dbo.ExpenseCategory 
    WHERE ExpenseCategoryId = @ExpenseCategoryId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetExpenses]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetExpenses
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetInStockDeviceCount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetInStockDeviceCount
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(1) 
    FROM dbo.DeviceUnit du
    JOIN dbo.Product p ON du.ProductId = p.ProductId
    WHERE du.CurrentStatus = 1
      AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetPaymentMethodById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetPaymentMethodById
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetPaymentMethods]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetPaymentMethods
    @UserId INT = 1
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @EffectiveUserId INT = ISNULL(@UserId, 1);
    EXEC dbo.sp_EnsureUserPaymentMethods @UserId = @EffectiveUserId;

    SELECT PaymentMethodId, MethodName, IsActive, UserId
    FROM dbo.PaymentMethod
    WHERE ISNULL(IsDelete, 0) = 0
      AND IsActive = 1
      AND ISNULL(UserId, 1) = @EffectiveUserId
    ORDER BY PaymentMethodId ASC;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetProductById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetProductById
    @ProductId INT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        p.ProductId,
        p.[Name],
        (CASE 
            WHEN COL_LENGTH('dbo.Product', 'Image') IS NOT NULL AND p.[Image] IS NOT NULL THEN p.[Image]
            WHEN COL_LENGTH('dbo.Product', 'ImageUrl') IS NOT NULL AND p.ImageUrl IS NOT NULL THEN p.ImageUrl
            WHEN COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL AND p.ImagePath IS NOT NULL THEN p.ImagePath
            ELSE NULL 
        END) AS [Image],
        (CASE 
            WHEN COL_LENGTH('dbo.Product', 'Image') IS NOT NULL AND p.[Image] IS NOT NULL THEN p.[Image]
            WHEN COL_LENGTH('dbo.Product', 'ImageUrl') IS NOT NULL AND p.ImageUrl IS NOT NULL THEN p.ImageUrl
            WHEN COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL AND p.ImagePath IS NOT NULL THEN p.ImagePath
            ELSE NULL 
        END) AS ImageUrl,
        (CASE 
            WHEN COL_LENGTH('dbo.Product', 'Image') IS NOT NULL AND p.[Image] IS NOT NULL THEN p.[Image]
            WHEN COL_LENGTH('dbo.Product', 'ImageUrl') IS NOT NULL AND p.ImageUrl IS NOT NULL THEN p.ImageUrl
            WHEN COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL AND p.ImagePath IS NOT NULL THEN p.ImagePath
            ELSE NULL 
        END) AS ImagePath,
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
        p.ProductModelId,
        pm.ModelName,
        ISNULL((SELECT SUM(sb.QuantityOnHand) FROM dbo.StockBalance sb WHERE sb.ProductId = p.ProductId), 0) AS StockQuantity,
        p.Size,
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
    LEFT JOIN dbo.ProductModel pm ON p.ProductModelId = pm.ProductModelId
    WHERE p.ProductId = @ProductId
      AND (CASE WHEN COL_LENGTH('dbo.Product', 'IsDelete') IS NOT NULL THEN ISNULL(p.IsDelete, 0) ELSE 0 END) = 0
      AND (@UserId IS NULL OR (CASE WHEN COL_LENGTH('dbo.Product', 'UserId') IS NOT NULL THEN ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) ELSE ISNULL(p.CreatedBY, 1) END) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetProducts]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetProducts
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
    LEFT JOIN dbo.ProductModel pm ON p.ProductModelId = pm.ProductModelId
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
        (CASE 
            WHEN COL_LENGTH('dbo.Product', 'Image') IS NOT NULL AND p.[Image] IS NOT NULL THEN p.[Image]
            WHEN COL_LENGTH('dbo.Product', 'ImageUrl') IS NOT NULL AND p.ImageUrl IS NOT NULL THEN p.ImageUrl
            WHEN COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL AND p.ImagePath IS NOT NULL THEN p.ImagePath
            ELSE NULL 
        END) AS [Image],
        (CASE 
            WHEN COL_LENGTH('dbo.Product', 'Image') IS NOT NULL AND p.[Image] IS NOT NULL THEN p.[Image]
            WHEN COL_LENGTH('dbo.Product', 'ImageUrl') IS NOT NULL AND p.ImageUrl IS NOT NULL THEN p.ImageUrl
            WHEN COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL AND p.ImagePath IS NOT NULL THEN p.ImagePath
            ELSE NULL 
        END) AS ImageUrl,
        (CASE 
            WHEN COL_LENGTH('dbo.Product', 'Image') IS NOT NULL AND p.[Image] IS NOT NULL THEN p.[Image]
            WHEN COL_LENGTH('dbo.Product', 'ImageUrl') IS NOT NULL AND p.ImageUrl IS NOT NULL THEN p.ImageUrl
            WHEN COL_LENGTH('dbo.Product', 'ImagePath') IS NOT NULL AND p.ImagePath IS NOT NULL THEN p.ImagePath
            ELSE NULL 
        END) AS ImagePath,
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
        p.ProductModelId,
        pm.ModelName,
        ISNULL((SELECT SUM(sb.QuantityOnHand) FROM dbo.StockBalance sb WHERE sb.ProductId = p.ProductId), 0) AS StockQuantity,
        p.Size,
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
    LEFT JOIN dbo.ProductModel pm ON p.ProductModelId = pm.ProductModelId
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetPurchaseById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetPurchaseById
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
    JOIN dbo.Product pr ON pi.ProductId = pr.ProductId
    WHERE pi.PurchaseId = @PurchaseId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetPurchases]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetPurchases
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetRecentSalesInvoices]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetRecentSalesInvoices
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetSalesInvoiceById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetSalesInvoiceById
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
    JOIN dbo.Product p ON sii.ProductId = p.ProductId
    LEFT JOIN dbo.SalesItemSerial sis ON sii.SalesInvoiceItemId = sis.SalesInvoiceItemId
    LEFT JOIN dbo.DeviceUnit du ON sis.DeviceUnitId = du.DeviceUnitId
    WHERE sii.SalesInvoiceId = @InvoiceId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetSalesInvoices]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetSalesInvoices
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetSupplierById]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetSupplierById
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
        OpeningBalance,
        CurrentBalance,
        IsActive,
        UserId,
        CreatedDate
    FROM dbo.Supplier
    WHERE SupplierId = @Id
      AND (@UserId IS NULL OR ISNULL(UserId, 1) = @UserId)
      AND (CASE WHEN COL_LENGTH('dbo.Supplier', 'IsDelete') IS NOT NULL THEN ISNULL(IsDelete, 0) ELSE 0 END) = 0;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetSupplierCount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetSupplierCount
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetSuppliers]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetSuppliers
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
        OpeningBalance,
        CurrentBalance,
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetTodaySalesAmount]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetTodaySalesAmount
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetTotalStockValue]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetTotalStockValue
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ISNULL(SUM(ISNULL(du.CostPrice, CAST(p.Price AS DECIMAL(18,2)))), 0)
    FROM dbo.DeviceUnit du
    JOIN dbo.Product p ON du.ProductId = p.ProductId
    WHERE du.CurrentStatus = 1
      AND (@UserId IS NULL OR ISNULL(p.UserId, ISNULL(p.CreatedBY, 1)) = @UserId);
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_GetUserForLogin]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_GetUserForLogin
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_RecordSalesPayment]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_RecordSalesPayment
    @SalesInvoiceId BIGINT,
    @PaymentMethodId INT,
    @Amount DECIMAL(18,2),
    @TransactionReference NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.SalesPayment (SalesInvoiceId, PaymentMethodId, Amount, TransactionReference, PaymentDate)
    VALUES (@SalesInvoiceId, @PaymentMethodId, @Amount, @TransactionReference, GETDATE());
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_RegisterUser]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_RegisterUser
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
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveBrand]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveBrand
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
                    [Image] = COALESCE(@Image, [Image]),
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
            INSERT INTO dbo.Brand (BrandName, [Image], ImageUrl, IsActive, IsDelete, UserId, CreatedDate)
            VALUES (@TrimmedName, @Image, @Image, @IsActive, 0, @UserId, GETDATE());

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
            [Image] = COALESCE(@Image, [Image]),
            ImageUrl = COALESCE(@Image, ImageUrl),
            IsActive = @IsActive
        WHERE BrandId = @BrandId
          AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

        SET @Success = CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END;
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveCategory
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
                    [Image] = COALESCE(@Image, [Image]),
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
            INSERT INTO dbo.Category (CategoryName, [Image], ImageUrl, IsActive, IsDelete, UserId, CreatedDate)
            VALUES (@TrimmedName, @Image, @Image, @IsActive, 0, @UserId, GETDATE());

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
            [Image] = COALESCE(@Image, [Image]),
            ImageUrl = COALESCE(@Image, ImageUrl),
            IsActive = @IsActive
        WHERE CategoryId = @CategoryId
          AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

        SET @Success = CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END;
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveCustomer]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveCustomer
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveDeviceUnit]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveDeviceUnit
    @ProductId INT,
    @PurchaseItemId BIGINT,
    @IMEI1 NVARCHAR(100),
    @IMEI2 NVARCHAR(100) = NULL,
    @CostPrice DECIMAL(18,2)
AS
BEGIN
    SET NOCOUNT ON;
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveExpense]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveExpense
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveExpenseCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveExpenseCategory
    @ExpenseCategoryId INT = 0,
    @CategoryName NVARCHAR(100),
    @IsActive BIT = 1,
    @NewId INT OUTPUT,
    @Success BIT OUTPUT,
    @Message NVARCHAR(250) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @NewId = @ExpenseCategoryId;
    SET @Success = 0;
    SET @Message = '';

    DECLARE @TrimmedName NVARCHAR(100) = LTRIM(RTRIM(@CategoryName));
    IF LEN(@TrimmedName) = 0
    BEGIN
        SET @Message = 'Category Name is required.';
        RETURN;
    END

    IF EXISTS (
        SELECT 1 FROM dbo.ExpenseCategory
        WHERE LOWER(LTRIM(RTRIM(CategoryName))) = LOWER(@TrimmedName)
          AND ExpenseCategoryId <> @ExpenseCategoryId
    )
    BEGIN
        SET @Message = 'Expense category ''' + @TrimmedName + ''' already exists.';
        RETURN;
    END

    IF @ExpenseCategoryId <= 0
    BEGIN
        INSERT INTO dbo.ExpenseCategory (CategoryName, IsActive)
        VALUES (@TrimmedName, @IsActive);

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
        UPDATE dbo.ExpenseCategory
        SET CategoryName = @TrimmedName,
            IsActive = @IsActive
        WHERE ExpenseCategoryId = @ExpenseCategoryId;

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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SavePaymentMethod]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SavePaymentMethod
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

    DECLARE @TrimmedName NVARCHAR(100) = LTRIM(RTRIM(@MethodName));
    IF LEN(@TrimmedName) = 0
    BEGIN
        SET @Message = 'Payment Mode name is required.';
        RETURN;
    END

    DECLARE @OwnerUserId INT = ISNULL(@UserId, 1);

    IF @PaymentMethodId > 0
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

    IF @PaymentMethodId <= 0
    BEGIN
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveProduct
    @ProductId INT = 0,
    @Name NVARCHAR(250),
    @Image NVARCHAR(MAX) = NULL,
    @BrandId INT = NULL,
    @CategoryId INT = NULL,
    @Price DECIMAL(18,2) = 0,
    @MRP DECIMAL(18,2) = NULL,
    @SellingPrice DECIMAL(18,2) = NULL,
    @Size NVARCHAR(50) = NULL,
    @RAM NVARCHAR(50) = NULL,
    @Storage NVARCHAR(50) = NULL,
    @Color NVARCHAR(50) = NULL,
    @SKU NVARCHAR(100) = NULL,
    @Barcode NVARCHAR(100) = NULL,
    @WarrantyMonths INT = 12,
    @TrackIMEI BIT = 0,
    @ProductModelId INT = NULL,
    @IsActive BIT = 1,
    @UserId INT = 1,
    @Success BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Success = 0;

    DECLARE @EffectivePrice DECIMAL(18,2) = CASE WHEN @Price > 0 THEN @Price ELSE ISNULL(@SellingPrice, 0) END;
    DECLARE @EffectiveSellingPrice DECIMAL(18,2) = ISNULL(@SellingPrice, CASE WHEN @Price > 0 THEN @Price ELSE NULL END);
    DECLARE @EffectiveMRP DECIMAL(18,2) = ISNULL(@MRP, @EffectiveSellingPrice);

    IF @ProductId <= 0
    BEGIN
        INSERT INTO dbo.Product (
            [Name], [Image], ImageUrl, ImagePath, BrandId, CategoryId, 
            Price, MRP, SellingPrice, Size, RAM, Storage, Color, SKU, Barcode, 
            WarrantyMonths, TrackIMEI, ProductModelId,
            IsActive, IsDelete, UserId, CreatedBY, CreatedDate
        )
        VALUES (
            @Name, @Image, @Image, @Image, @BrandId, @CategoryId,
            @EffectivePrice, @EffectiveMRP, @EffectiveSellingPrice, @Size, @RAM, @Storage, @Color, @SKU, @Barcode,
            ISNULL(@WarrantyMonths, 12), @TrackIMEI, @ProductModelId,
            @IsActive, 0, @UserId, @UserId, GETDATE()
        );

        SET @Success = CASE WHEN SCOPE_IDENTITY() > 0 THEN 1 ELSE 0 END;
    END
    ELSE
    BEGIN
        UPDATE dbo.Product
        SET [Name] = @Name,
            [Image] = COALESCE(@Image, [Image]),
            ImageUrl = COALESCE(@Image, ImageUrl),
            ImagePath = COALESCE(@Image, ImagePath),
            BrandId = @BrandId,
            CategoryId = @CategoryId,
            Price = @EffectivePrice,
            MRP = @EffectiveMRP,
            SellingPrice = @EffectiveSellingPrice,
            Size = @Size,
            RAM = @RAM,
            Storage = @Storage,
            Color = @Color,
            SKU = @SKU,
            Barcode = @Barcode,
            WarrantyMonths = ISNULL(@WarrantyMonths, 12),
            TrackIMEI = @TrackIMEI,
            ProductModelId = @ProductModelId,
            IsActive = @IsActive
        WHERE ProductId = @ProductId
          AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);

        SET @Success = CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END;
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SavePurchaseHeader]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SavePurchaseHeader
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SavePurchaseItemAndStock]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SavePurchaseItemAndStock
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveSalesInvoiceHeader]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveSalesInvoiceHeader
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveSalesInvoiceItem]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveSalesInvoiceItem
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_SaveSupplier]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_SaveSupplier
    @SupplierId BIGINT = 0,
    @SupplierName NVARCHAR(150),
    @ContactPerson NVARCHAR(100) = NULL,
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
    IF @SupplierId <= 0
    BEGIN
        INSERT INTO dbo.Supplier (SupplierName, ContactPerson, Phone, Email, GSTNumber, Address, OpeningBalance, CurrentBalance, IsActive, IsDelete, UserId, CreatedDate)
        VALUES (@SupplierName, @ContactPerson, @Phone, @Email, @GSTNumber, @Address, @OpeningBalance, @OpeningBalance, @IsActive, 0, @UserId, GETDATE());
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
            OpeningBalance = @OpeningBalance,
            CurrentBalance = ISNULL(CurrentBalance, @OpeningBalance),
            IsActive = @IsActive
        WHERE SupplierId = @SupplierId
          AND (@UserId IS NULL OR ISNULL(UserId, @UserId) = @UserId);
        SELECT @SupplierId AS SupplierId;
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_ToggleBrandStatus]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_ToggleBrandStatus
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_ToggleCategoryStatus]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_ToggleCategoryStatus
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_ToggleCustomerStatus]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_ToggleCustomerStatus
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_ToggleProductStatus]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_ToggleProductStatus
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_ToggleSupplierStatus]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_ToggleSupplierStatus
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_UpdateCustomerBalance]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_UpdateCustomerBalance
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_UpdateDeviceStatus]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_UpdateDeviceStatus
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

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_UpdateSupplierBalance]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_UpdateSupplierBalance
    @SupplierId BIGINT,
    @DueAmount DECIMAL(18,2)
AS
BEGIN
    SET NOCOUNT ON;
    IF @DueAmount > 0
    BEGIN
        UPDATE dbo.Supplier
        SET CurrentBalance = CurrentBalance + @DueAmount
        WHERE SupplierId = @SupplierId;
    END
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[sp_UpdateUserLastLogin]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE   PROCEDURE dbo.sp_UpdateUserLastLogin
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users 
    SET LastLoginDate = GETDATE() 
    WHERE UserId = @UserId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[UpdateBrand]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 9. UpdateBrand
CREATE   PROCEDURE dbo.UpdateBrand
    @BrandId INT,
    @BrandName VARCHAR(100)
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
    SET BrandName = @BrandName
    WHERE BrandId = @BrandId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[UpdateCategory]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 4. UpdateCategory
CREATE   PROCEDURE dbo.UpdateCategory
    @CategoryId INT,
    @CategoryName VARCHAR(100)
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
    SET CategoryName = @CategoryName
    WHERE CategoryId = @CategoryId;
END;
GO

-- ----------------------------------------------------------------------------
-- SQL_STORED_PROCEDURE: [dbo].[UpdateProduct]
-- ----------------------------------------------------------------------------
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER OFF;
GO

-- 2. Create or Alter UpdateProduct
CREATE   PROCEDURE dbo.UpdateProduct
    @ProductId INT,
    @Name VARCHAR(500),
    @BrandId INT,
    @CategoryId INT,
    @Price DECIMAL(18,2),
    @Size VARCHAR(100) = NULL,
    @ModifiedBy INT = 1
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
        Size = NULLIF(LTRIM(RTRIM(@Size)), ''),
        ModifiedBy = ISNULL(@ModifiedBy, 1),
        ModifiedDate = GETDATE()
    WHERE ProductId = @ProductId;
END;
GO

-- ============================================================================
-- RESTORE COMPLETE
-- ============================================================================
PRINT N'Database [Product] restored successfully: 39 tables, 46 foreign keys, 83 programmable objects, 157 total rows inserted.';
GO
SET NOEXEC OFF;
GO
