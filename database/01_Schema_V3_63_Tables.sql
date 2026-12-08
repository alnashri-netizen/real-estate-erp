/* ============================================================================
   Real Estate & Property Management ERP — Unified Master Schema (V3.0)
   Target Engine: Microsoft SQL Server 2019+ (T-SQL)
   Includes: 63 Tables, RowVersion Concurrency, CompanyId Multi-Tenancy,
             ZATCA Phase 2, Ejar Integration, PII Encryption Columns,
             Critical Indexes, and Partitioning Setup.
   ============================================================================ */

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ----------------------------------------------------------------------------
   0. Partitioning Infrastructure for High-Volume Logs
   ---------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.partition_functions WHERE name = 'PF_MonthlyLogs')
BEGIN
    CREATE PARTITION FUNCTION PF_MonthlyLogs (DATETIME2)
    AS RANGE RIGHT FOR VALUES (
        '2026-01-01', '2026-07-01', '2027-01-01', '2027-07-01', '2028-01-01'
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.partition_schemes WHERE name = 'PS_MonthlyLogs')
BEGIN
    CREATE PARTITION SCHEME PS_MonthlyLogs
    AS PARTITION PF_MonthlyLogs ALL TO ([PRIMARY]);
END
GO

/* ----------------------------------------------------------------------------
   Group 1: Core Reference (Currencies, Languages, Companies, Branches)
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.Currencies (
    CurrencyId      INT IDENTITY(1,1) PRIMARY KEY,
    CurrencyCode    NVARCHAR(10) NOT NULL UNIQUE,
    CurrencyNameAr  NVARCHAR(60) NOT NULL,
    CurrencyNameEn  NVARCHAR(60) NOT NULL,
    ExchangeRate    DECIMAL(18,6) NOT NULL CONSTRAINT DF_Currencies_Rate DEFAULT (1),
    IsBaseCurrency  BIT NOT NULL CONSTRAINT DF_Currencies_Base DEFAULT (0),
    CreatedAt       DATETIME2 NOT NULL CONSTRAINT DF_Currencies_CreatedAt DEFAULT (SYSUTCDATETIME()),
    IsDeleted       BIT NOT NULL CONSTRAINT DF_Currencies_IsDeleted DEFAULT (0)
);

CREATE TABLE dbo.Languages (
    LanguageCode    NVARCHAR(10) PRIMARY KEY,
    NameAr          NVARCHAR(50) NOT NULL,
    NameEn          NVARCHAR(50) NOT NULL,
    DirectionCode   NVARCHAR(3) NOT NULL CHECK (DirectionCode IN ('rtl', 'ltr')),
    IsEnabled       BIT NOT NULL DEFAULT (1)
);

CREATE TABLE dbo.Companies (
    CompanyId       INT IDENTITY(1,1) PRIMARY KEY,
    CompanyCode     NVARCHAR(20) NOT NULL UNIQUE,
    CompanyNameAr   NVARCHAR(200) NOT NULL,
    CompanyNameEn   NVARCHAR(200) NOT NULL,
    CommercialNo    NVARCHAR(50) NULL,
    TaxNumber       NVARCHAR(50) NULL,
    BaseCurrencyId  INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    Phone           NVARCHAR(30) NULL,
    Email           NVARCHAR(150) NULL,
    Address         NVARCHAR(300) NULL,
    LogoUrl         NVARCHAR(500) NULL,
    Status          TINYINT NOT NULL DEFAULT (1),
    CreatedAt       DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    CreatedBy       INT NULL,
    UpdatedAt       DATETIME2 NULL,
    UpdatedBy       INT NULL,
    IsDeleted       BIT NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.Branches (
    BranchId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchCode      NVARCHAR(20) NOT NULL,
    BranchNameAr    NVARCHAR(150) NOT NULL,
    BranchNameEn    NVARCHAR(150) NOT NULL,
    ManagerName     NVARCHAR(150) NULL,
    Phone           NVARCHAR(30) NULL,
    Email           NVARCHAR(150) NULL,
    Address         NVARCHAR(300) NULL,
    Latitude        DECIMAL(10,7) NULL,
    Longitude       DECIMAL(10,7) NULL,
    Status          TINYINT NOT NULL DEFAULT (1),
    CreatedAt       DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted       BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Branches_Company_Code UNIQUE (CompanyId, BranchCode)
);

/* ----------------------------------------------------------------------------
   Group 2: Accounting Foundation (ChartOfAccounts, CostCenters, FiscalPeriods, Taxes, BankAccounts)
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.ChartOfAccounts (
    AccountId       INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    AccountCode     NVARCHAR(40) NOT NULL,
    AccountNameAr   NVARCHAR(150) NOT NULL,
    AccountNameEn   NVARCHAR(150) NOT NULL,
    ParentAccountId INT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId),
    AccountType     NVARCHAR(20) NOT NULL CHECK (AccountType IN ('Assets','Liabilities','Equity','Revenue','Expenses')),
    LevelNo         INT NOT NULL,
    IsPosting       BIT NOT NULL DEFAULT (1),
    CreatedAt       DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted       BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_COA_Company_Code UNIQUE (CompanyId, AccountCode)
);

CREATE TABLE dbo.CostCenters (
    CostCenterId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    CostCenterCode      NVARCHAR(30) NOT NULL,
    CostCenterNameAr    NVARCHAR(150) NOT NULL,
    CostCenterNameEn    NVARCHAR(150) NOT NULL,
    ParentCostCenterId  INT NULL FOREIGN KEY REFERENCES dbo.CostCenters(CostCenterId),
    Status              TINYINT NOT NULL DEFAULT (1),
    CreatedAt           DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted           BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_CostCenters_Company_Code UNIQUE (CompanyId, CostCenterCode)
);

CREATE TABLE dbo.FiscalPeriods (
    FiscalPeriodId  INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    FiscalYear      INT NOT NULL,
    PeriodName      NVARCHAR(50) NOT NULL,
    StartDate       DATE NOT NULL,
    EndDate         DATE NOT NULL,
    IsClosed        BIT NOT NULL DEFAULT (0),
    CONSTRAINT CK_FiscalPeriods_Dates CHECK (EndDate >= StartDate)
);

CREATE TABLE dbo.Taxes (
    TaxId           INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    TaxCode         NVARCHAR(30) NOT NULL,
    TaxNameAr       NVARCHAR(100) NOT NULL,
    TaxNameEn       NVARCHAR(100) NOT NULL,
    TaxRate         DECIMAL(5,2) NOT NULL CHECK (TaxRate >= 0 AND TaxRate <= 100),
    TaxAccountId    INT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId),
    IsDeleted       BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Taxes_Company_Code UNIQUE (CompanyId, TaxCode)
);

CREATE TABLE dbo.BankAccounts (
    BankAccountId   INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    AccountCategory NVARCHAR(20) NOT NULL CHECK (AccountCategory IN ('Bank','CashBox')),
    BankName        NVARCHAR(150) NOT NULL,
    AccountNumber   NVARCHAR(60) NULL,
    IBANEncrypted   VARBINARY(256) NULL,
    CurrencyId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    LedgerAccountId INT NOT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId),
    CurrentBalance  DECIMAL(18,2) NOT NULL DEFAULT (0),
    CreatedAt       DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted       BIT NOT NULL DEFAULT (0)
);

/* ----------------------------------------------------------------------------
   Group 3: Security, Users, Roles, Permissions, Preferences
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.Users (
    UserId              INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    FullNameAr          NVARCHAR(150) NOT NULL,
    FullNameEn          NVARCHAR(150) NULL,
    Username            NVARCHAR(80) NOT NULL UNIQUE,
    Email               NVARCHAR(150) NOT NULL UNIQUE,
    PasswordHash        NVARCHAR(255) NOT NULL,
    NationalIdEncrypted VARBINARY(256) NULL,
    Nationality         NVARCHAR(80) NULL,
    PhoneNumber         NVARCHAR(30) NULL,
    FailedLoginCount    INT NOT NULL DEFAULT (0),
    LockoutEndAt        DATETIME2 NULL,
    PasswordUpdatedAt   DATETIME2 NULL,
    IsActive            BIT NOT NULL DEFAULT (1),
    CreatedAt           DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted           BIT NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.Roles (
    RoleId          INT IDENTITY(1,1) PRIMARY KEY,
    RoleCode        NVARCHAR(50) NOT NULL UNIQUE,
    RoleNameAr      NVARCHAR(100) NOT NULL,
    RoleNameEn      NVARCHAR(100) NOT NULL,
    Description     NVARCHAR(300) NULL,
    IsSystemRole    BIT NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.Permissions (
    PermissionId        INT IDENTITY(1,1) PRIMARY KEY,
    PermissionCode      NVARCHAR(100) NOT NULL UNIQUE,
    PermissionNameAr    NVARCHAR(150) NOT NULL,
    PermissionNameEn    NVARCHAR(150) NOT NULL,
    ModuleCode          NVARCHAR(50) NOT NULL
);

CREATE TABLE dbo.UserRoles (
    UserRoleId  INT IDENTITY(1,1) PRIMARY KEY,
    UserId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    RoleId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Roles(RoleId),
    CONSTRAINT UQ_UserRoles UNIQUE (UserId, RoleId)
);

CREATE TABLE dbo.RolePermissions (
    RolePermissionId INT IDENTITY(1,1) PRIMARY KEY,
    RoleId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Roles(RoleId),
    PermissionId     INT NOT NULL FOREIGN KEY REFERENCES dbo.Permissions(PermissionId),
    CONSTRAINT UQ_RolePermissions UNIQUE (RoleId, PermissionId)
);

CREATE TABLE dbo.UserBranches (
    UserBranchId INT IDENTITY(1,1) PRIMARY KEY,
    UserId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    BranchId     INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    CONSTRAINT UQ_UserBranches UNIQUE (UserId, BranchId)
);

CREATE TABLE dbo.UserPreferences (
    UserId          INT PRIMARY KEY FOREIGN KEY REFERENCES dbo.Users(UserId),
    LanguageCode    NVARCHAR(10) NOT NULL FOREIGN KEY REFERENCES dbo.Languages(LanguageCode) DEFAULT ('ar'),
    DirectionCode   NVARCHAR(3) NOT NULL DEFAULT ('rtl'),
    ThemeCode       NVARCHAR(20) NOT NULL DEFAULT ('Light'),
    CalendarType    NVARCHAR(20) NOT NULL DEFAULT ('Gregorian'),
    DateFormat      NVARCHAR(30) NOT NULL DEFAULT ('yyyy-MM-dd'),
    TimeZone        NVARCHAR(60) NOT NULL DEFAULT ('Asia/Riyadh')
);

/* ----------------------------------------------------------------------------
   Group 4: Owners, Properties, Units, Seasonal Pricing
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.Owners (
    OwnerId             INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    OwnerCode           NVARCHAR(30) NOT NULL,
    OwnerType           NVARCHAR(20) NOT NULL CHECK (OwnerType IN ('Individual','Company','Partnership')),
    FullNameAr          NVARCHAR(200) NOT NULL,
    FullNameEn          NVARCHAR(200) NULL,
    IdOrRegEncrypted    VARBINARY(256) NOT NULL,
    IdOrRegHash         BINARY(32) NOT NULL,
    TaxNumber           NVARCHAR(50) NULL,
    Mobile              NVARCHAR(30) NOT NULL,
    SecondaryPhone      NVARCHAR(30) NULL,
    Email               NVARCHAR(150) NULL,
    BankName            NVARCHAR(120) NULL,
    IBANEncrypted       VARBINARY(256) NULL,
    IBANMasked          NVARCHAR(30) NULL,
    ManagementFeeType   NVARCHAR(20) NOT NULL CHECK (ManagementFeeType IN ('Percentage','Fixed')),
    ManagementFeeValue  DECIMAL(18,2) NOT NULL DEFAULT (0),
    PayoutDayOfMonth    TINYINT NULL,
    LedgerAccountId     INT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId),
    Status              TINYINT NOT NULL DEFAULT (1),
    CreatedAt           DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted           BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Owners_Company_Code UNIQUE (CompanyId, OwnerCode),
    CONSTRAINT UQ_Owners_Company_IdHash UNIQUE (CompanyId, IdOrRegHash)
);

CREATE TABLE dbo.Properties (
    PropertyId       INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    PropertyCode     NVARCHAR(30) NOT NULL,
    PropertyNameAr   NVARCHAR(200) NOT NULL,
    PropertyNameEn   NVARCHAR(200) NOT NULL,
    OwnershipMode    NVARCHAR(20) NOT NULL CHECK (OwnershipMode IN ('Managed','CompanyOwned')),
    PropertyType     NVARCHAR(30) NOT NULL,
    PropertyActivity NVARCHAR(30) NOT NULL,
    Country          NVARCHAR(80) NOT NULL,
    Region           NVARCHAR(100) NOT NULL,
    City             NVARCHAR(100) NOT NULL,
    District         NVARCHAR(100) NOT NULL,
    Address          NVARCHAR(300) NULL,
    DeedNumber       NVARCHAR(80) NULL,
    Latitude         DECIMAL(10,7) NULL,
    Longitude        DECIMAL(10,7) NULL,
    GoogleMapUrl     NVARCHAR(500) NULL,
    LocationQRCode   NVARCHAR(500) NULL,
    CurrentValue     DECIMAL(18,2) NULL,
    CostCenterId     INT NULL FOREIGN KEY REFERENCES dbo.CostCenters(CostCenterId),
    Status           TINYINT NOT NULL DEFAULT (1),
    CreatedAt        DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted        BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Properties_Company_Code UNIQUE (CompanyId, PropertyCode)
);

CREATE TABLE dbo.PropertyOwners (
    PropertyOwnerId     INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    PropertyId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    OwnerId             INT NOT NULL FOREIGN KEY REFERENCES dbo.Owners(OwnerId),
    OwnershipPercentage DECIMAL(5,2) NOT NULL CHECK (OwnershipPercentage > 0 AND OwnershipPercentage <= 100),
    CustomMgmtFeeType   NVARCHAR(20) NULL,
    CustomMgmtFeeValue  DECIMAL(18,2) NULL,
    EffectiveFrom       DATE NOT NULL,
    EffectiveTo         DATE NULL,
    IsPrimaryContact    BIT NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.UserProperties (
    UserPropertyId   INT IDENTITY(1,1) PRIMARY KEY,
    UserId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    PropertyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    IsPrimaryManager BIT NOT NULL DEFAULT (1),
    AssignedFrom     DATE NOT NULL,
    AssignedTo       DATE NULL
);

CREATE TABLE dbo.Units (
    UnitId             INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    PropertyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    UnitCode           NVARCHAR(40) NOT NULL,
    UnitNumber         NVARCHAR(30) NOT NULL,
    FloorNo            NVARCHAR(20) NULL,
    UnitCategory       NVARCHAR(50) NOT NULL,
    Area               DECIMAL(10,2) NULL,
    Bedrooms           INT NOT NULL DEFAULT (0),
    Bathrooms          INT NOT NULL DEFAULT (0),
    ParkingCount       INT NOT NULL DEFAULT (0),
    ElectricityMeterNo NVARCHAR(60) NULL,
    WaterMeterNo       NVARCHAR(60) NULL,
    DailyRate          DECIMAL(18,2) NULL,
    WeeklyRate         DECIMAL(18,2) NULL,
    MonthlyRent        DECIMAL(18,2) NULL,
    AnnualRent         DECIMAL(18,2) NULL,
    DefaultDeposit     DECIMAL(18,2) NOT NULL DEFAULT (0),
    CostCenterId       INT NULL FOREIGN KEY REFERENCES dbo.CostCenters(CostCenterId),
    UnitStatus         NVARCHAR(25) NOT NULL DEFAULT ('Vacant') CHECK (UnitStatus IN ('Vacant','Reserved','Occupied','Maintenance')),
    RowVersion         ROWVERSION NOT NULL,
    CreatedAt          DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted          BIT NOT NULL DEFAULT (0)
);

CREATE UNIQUE NONCLUSTERED INDEX UQ_Units_Property_UnitNo
ON dbo.Units (PropertyId, UnitNumber) WHERE IsDeleted = 0;

CREATE TABLE dbo.SeasonalPricingRules (
    RuleId               INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId             INT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    PropertyId           INT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    UnitId               INT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    UnitCategory         NVARCHAR(50) NULL,
    RuleNameAr           NVARCHAR(150) NOT NULL,
    RuleNameEn           NVARCHAR(150) NOT NULL,
    StartDate            DATE NOT NULL,
    EndDate              DATE NOT NULL,
    DailyRateOverride    DECIMAL(18,2) NULL,
    WeeklyRateOverride   DECIMAL(18,2) NULL,
    PercentageAdjustment DECIMAL(6,2) NULL,
    MinStayDays          INT NOT NULL DEFAULT (1),
    Priority             INT NOT NULL DEFAULT (10),
    IsActive             BIT NOT NULL DEFAULT (1)
);

/* ----------------------------------------------------------------------------
   Group 5: Customers, Loyalty, PortalAccounts, Reservations, Contracts
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.Customers (
    CustomerId          INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    CustomerCode        NVARCHAR(30) NOT NULL,
    FullNameAr          NVARCHAR(200) NOT NULL,
    FullNameEn          NVARCHAR(200) NULL,
    NationalIdEncrypted VARBINARY(256) NULL,
    NationalIdHash      BINARY(32) NULL,
    IdExpiryDate        DATE NULL,
    PassportNoEncrypted VARBINARY(256) NULL,
    DateOfBirth         DATE NULL,
    Nationality         NVARCHAR(80) NULL,
    Mobile              NVARCHAR(30) NOT NULL,
    WhatsApp            NVARCHAR(30) NULL,
    WhatsAppOptIn       BIT NOT NULL DEFAULT (1),
    Email               NVARCHAR(150) NULL,
    PreferredLangCode   NVARCHAR(10) NOT NULL DEFAULT ('ar'),
    IsBlacklisted       BIT NOT NULL DEFAULT (0),
    BlacklistReason     NVARCHAR(500) NULL,
    LoyaltyTier         NVARCHAR(20) NOT NULL DEFAULT ('Standard') CHECK (LoyaltyTier IN ('Standard','Silver','Gold')),
    Status              TINYINT NOT NULL DEFAULT (1),
    CreatedAt           DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted           BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Customers_Company_Code UNIQUE (CompanyId, CustomerCode)
);

CREATE TABLE dbo.CustomerInternalNotes (
    NoteId          INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    CustomerId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    CreatedByUserId INT NOT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    Severity        NVARCHAR(20) NOT NULL CHECK (Severity IN ('Info','Alert','Warning')),
    NoteText        NVARCHAR(1000) NOT NULL,
    CreatedAt       DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME())
);

CREATE TABLE dbo.LoyaltyRules (
    LoyaltyRuleId     INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    TierCode          NVARCHAR(20) NOT NULL,
    TierNameAr        NVARCHAR(60) NOT NULL,
    TierNameEn        NVARCHAR(60) NOT NULL,
    MinCompletedVisits INT NOT NULL DEFAULT (0),
    MinTotalNights    INT NOT NULL DEFAULT (0),
    MinAvgRating      DECIMAL(3,2) NOT NULL DEFAULT (0),
    DiscountPercent   DECIMAL(5,2) NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.PortalAccounts (
    PortalAccountId   INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    PortalUserType    NVARCHAR(20) NOT NULL CHECK (PortalUserType IN ('Owner','Customer')),
    OwnerId           INT NULL FOREIGN KEY REFERENCES dbo.Owners(OwnerId),
    CustomerId        INT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    Username          NVARCHAR(80) NOT NULL UNIQUE,
    Email             NVARCHAR(150) NULL,
    PasswordHash      NVARCHAR(255) NOT NULL,
    PreferredLangCode NVARCHAR(10) NOT NULL DEFAULT ('ar'),
    LastLoginAt       DATETIME2 NULL,
    IsActive          BIT NOT NULL DEFAULT (1)
);

CREATE TABLE dbo.Reservations (
    ReservationId     INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    ReservationNo     NVARCHAR(40) NOT NULL,
    CustomerId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    UnitId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    StartDate         DATE NOT NULL,
    EndDate           DATE NOT NULL,
    HoldExpiresAt     DATETIME2 NOT NULL,
    ReservationAmount DECIMAL(18,2) NOT NULL DEFAULT (0),
    Status            NVARCHAR(25) NOT NULL CHECK (Status IN ('Pending','Confirmed','ConvertedToContract','Cancelled','Expired')),
    Notes             NVARCHAR(500) NULL,
    RowVersion        ROWVERSION NOT NULL,
    CreatedAt         DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    IsDeleted         BIT NOT NULL DEFAULT (0),
    CONSTRAINT CK_Reservations_Dates CHECK (EndDate > StartDate)
);

CREATE NONCLUSTERED INDEX IX_Reservations_OverlapCheck
ON dbo.Reservations (UnitId, Status, StartDate, EndDate, HoldExpiresAt);

CREATE TABLE dbo.Contracts (
    ContractId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    ContractNo        NVARCHAR(50) NOT NULL,
    ParentContractId  INT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    ReservationId     INT NULL FOREIGN KEY REFERENCES dbo.Reservations(ReservationId),
    CustomerId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    UnitId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    EjarContractNo    NVARCHAR(60) NULL,
    EjarDocumentedAt  DATETIME2 NULL,
    EjarStatus        NVARCHAR(30) NULL,
    EjarNetworkFee    DECIMAL(18,2) NOT NULL DEFAULT (0),
    EjarFeeBorneBy    NVARCHAR(20) NULL,
    RentalType        NVARCHAR(20) NOT NULL CHECK (RentalType IN ('Daily','Weekly','Monthly','Annual')),
    PaymentCycle      NVARCHAR(20) NOT NULL,
    StartDate         DATE NOT NULL,
    EndDate           DATE NOT NULL,
    DurationDays      INT NOT NULL,
    CurrencyId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    SubtotalAmount    DECIMAL(18,2) NOT NULL,
    DiscountAmount    DECIMAL(18,2) NOT NULL DEFAULT (0),
    TaxId             INT NULL FOREIGN KEY REFERENCES dbo.Taxes(TaxId),
    VatRate           DECIMAL(5,2) NOT NULL DEFAULT (0),
    VatAmount         DECIMAL(18,2) NOT NULL DEFAULT (0),
    ContractAmount    DECIMAL(18,2) NOT NULL,
    DepositAmount     DECIMAL(18,2) NOT NULL DEFAULT (0),
    ContractStatus    NVARCHAR(25) NOT NULL CHECK (ContractStatus IN ('Draft','Active','Renewed','Closed','Terminated')),
    CheckoutRating    TINYINT NULL CHECK (CheckoutRating BETWEEN 1 AND 5),
    ExitUnitCondition NVARCHAR(30) NULL,
    ClosedAt          DATETIME2 NULL,
    ClosedByUserId    INT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    RowVersion        ROWVERSION NOT NULL,
    CreatedAt         DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    CreatedBy         INT NULL,
    IsDeleted         BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Contracts_Company_No UNIQUE (CompanyId, ContractNo),
    CONSTRAINT CK_Contracts_Dates CHECK (EndDate > StartDate)
);

CREATE NONCLUSTERED INDEX IX_Contracts_OverlapCheck
ON dbo.Contracts (UnitId, ContractStatus, StartDate, EndDate) INCLUDE (CompanyId);

CREATE TABLE dbo.UnitConditionReports (
    ReportId             INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    ContractId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    UnitId               INT NOT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    ReportType           NVARCHAR(20) NOT NULL CHECK (ReportType IN ('CheckIn','CheckOut')),
    ReportDate           DATETIME2 NOT NULL,
    ElectricityReading   DECIMAL(12,2) NULL,
    WaterReading         DECIMAL(12,2) NULL,
    ChecklistSummaryJson NVARCHAR(MAX) NULL,
    OverallCondition     NVARCHAR(30) NOT NULL,
    Notes                NVARCHAR(MAX) NULL,
    SignedByName         NVARCHAR(150) NULL,
    SignatureFileUrl     NVARCHAR(500) NULL,
    InspectedByUserId    INT NOT NULL FOREIGN KEY REFERENCES dbo.Users(UserId)
);

/* ----------------------------------------------------------------------------
   Group 6: Accounting Entries, Journals & Invoices, CreditNotes, UtilityReadings
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.JournalEntries (
    JournalId         INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    FiscalPeriodId    INT NOT NULL FOREIGN KEY REFERENCES dbo.FiscalPeriods(FiscalPeriodId),
    JournalNo         NVARCHAR(50) NOT NULL,
    JournalDate       DATE NOT NULL,
    Description       NVARCHAR(400) NOT NULL,
    ReferenceType     NVARCHAR(40) NULL,
    ReferenceId       INT NULL,
    ReversedJournalId INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    Posted            BIT NOT NULL DEFAULT (0),
    CreatedAt         DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_JournalEntries_Company_No UNIQUE (CompanyId, JournalNo)
);

CREATE TABLE dbo.JournalDetails (
    JournalDetailId INT IDENTITY(1,1) PRIMARY KEY,
    JournalId       INT NOT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    AccountId       INT NOT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId),
    CostCenterId    INT NULL FOREIGN KEY REFERENCES dbo.CostCenters(CostCenterId),
    CurrencyId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    ExchangeRate    DECIMAL(18,6) NOT NULL DEFAULT (1),
    ForeignDebit    DECIMAL(18,2) NOT NULL DEFAULT (0),
    ForeignCredit   DECIMAL(18,2) NOT NULL DEFAULT (0),
    Debit           DECIMAL(18,2) NOT NULL DEFAULT (0),
    Credit          DECIMAL(18,2) NOT NULL DEFAULT (0),
    Notes           NVARCHAR(300) NULL
);

CREATE TABLE dbo.Invoices (
    InvoiceId           INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    ContractId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    CustomerId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    InvoiceNo           NVARCHAR(50) NOT NULL,
    InvoiceType         NVARCHAR(25) NOT NULL CHECK (InvoiceType IN ('StandardTax','Simplified')),
    InvoiceUUID         UNIQUEIDENTIFIER NOT NULL,
    InvoiceCounterValue BIGINT NOT NULL,
    InvoiceHash         NVARCHAR(255) NULL,
    PreviousInvoiceHash NVARCHAR(255) NULL,
    CryptographicStamp  NVARCHAR(MAX) NULL,
    ZatcaStatus         NVARCHAR(30) NOT NULL DEFAULT ('Pending'),
    ZatcaSubmittedAt    DATETIME2 NULL,
    ZatcaResponseJson   NVARCHAR(MAX) NULL,
    InvoiceDate         DATETIME2 NOT NULL,
    DueDate             DATE NOT NULL,
    CurrencyId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    ExchangeRate        DECIMAL(18,6) NOT NULL DEFAULT (1),
    Amount              DECIMAL(18,2) NOT NULL,
    TaxId               INT NULL FOREIGN KEY REFERENCES dbo.Taxes(TaxId),
    TaxAmount           DECIMAL(18,2) NOT NULL DEFAULT (0),
    TotalAmount         DECIMAL(18,2) NOT NULL,
    PaidAmount          DECIMAL(18,2) NOT NULL DEFAULT (0),
    QRCodeData          NVARCHAR(MAX) NULL,
    JournalEntryId      INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    Status              NVARCHAR(25) NOT NULL,
    RowVersion          ROWVERSION NOT NULL,
    IsDeleted           BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Invoices_Company_No UNIQUE (CompanyId, InvoiceNo)
);

CREATE TABLE dbo.ContractPaymentSchedules (
    ScheduleId    INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId     INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    ContractId    INT NOT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    InstallmentNo INT NOT NULL,
    DueDate       DATE NOT NULL,
    Amount        DECIMAL(18,2) NOT NULL,
    TaxAmount     DECIMAL(18,2) NOT NULL DEFAULT (0),
    TotalAmount   DECIMAL(18,2) NOT NULL,
    InvoiceId     INT NULL FOREIGN KEY REFERENCES dbo.Invoices(InvoiceId),
    Status        NVARCHAR(25) NOT NULL DEFAULT ('Pending'),
    RowVersion    ROWVERSION NOT NULL
);

CREATE TABLE dbo.InvoiceLines (
    InvoiceLineId INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceId     INT NOT NULL FOREIGN KEY REFERENCES dbo.Invoices(InvoiceId),
    LineType      NVARCHAR(30) NOT NULL,
    Description   NVARCHAR(300) NOT NULL,
    Quantity      DECIMAL(10,2) NOT NULL DEFAULT (1),
    UnitPrice     DECIMAL(18,2) NOT NULL,
    TaxRate       DECIMAL(5,2) NOT NULL DEFAULT (0),
    TaxAmount     DECIMAL(18,2) NOT NULL DEFAULT (0),
    LineTotal     DECIMAL(18,2) NOT NULL
);

CREATE TABLE dbo.UtilityReadings (
    ReadingId       INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    UnitId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    ContractId      INT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    UtilityType     NVARCHAR(20) NOT NULL CHECK (UtilityType IN ('Electricity','Water','Gas')),
    MeterNo         NVARCHAR(60) NOT NULL,
    ReadingDate     DATE NOT NULL,
    PreviousReading DECIMAL(12,2) NOT NULL,
    CurrentReading  DECIMAL(12,2) NOT NULL,
    ConsumedUnits   AS (CurrentReading - PreviousReading) PERSISTED,
    UnitTariff      DECIMAL(18,4) NOT NULL,
    TotalCharge     DECIMAL(18,2) NOT NULL,
    IsBilled        BIT NOT NULL DEFAULT (0),
    InvoiceLineId   INT NULL FOREIGN KEY REFERENCES dbo.InvoiceLines(InvoiceLineId)
);

CREATE TABLE dbo.CreditNotes (
    CreditNoteId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    OriginalInvoiceId   INT NOT NULL FOREIGN KEY REFERENCES dbo.Invoices(InvoiceId),
    CreditNoteNo        NVARCHAR(50) NOT NULL,
    CreditNoteUUID      UNIQUEIDENTIFIER NOT NULL,
    InvoiceCounterValue BIGINT NOT NULL,
    CreditNoteHash      NVARCHAR(255) NULL,
    PreviousInvoiceHash NVARCHAR(255) NULL,
    CryptographicStamp  NVARCHAR(MAX) NULL,
    QRCodeData          NVARCHAR(MAX) NULL,
    ZatcaStatus         NVARCHAR(30) NOT NULL DEFAULT ('Pending'),
    IssueDate           DATETIME2 NOT NULL,
    Reason              NVARCHAR(300) NOT NULL,
    Amount              DECIMAL(18,2) NOT NULL,
    TaxAmount           DECIMAL(18,2) NOT NULL DEFAULT (0),
    TotalAmount         DECIMAL(18,2) NOT NULL,
    JournalEntryId      INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    CONSTRAINT UQ_CreditNotes_Company_No UNIQUE (CompanyId, CreditNoteNo)
);

CREATE TABLE dbo.CreditNoteLines (
    CreditNoteLineId      INT IDENTITY(1,1) PRIMARY KEY,
    CreditNoteId          INT NOT NULL FOREIGN KEY REFERENCES dbo.CreditNotes(CreditNoteId),
    OriginalInvoiceLineId INT NULL FOREIGN KEY REFERENCES dbo.InvoiceLines(InvoiceLineId),
    Description           NVARCHAR(300) NOT NULL,
    Quantity              DECIMAL(10,2) NOT NULL DEFAULT (1),
    UnitPrice             DECIMAL(18,2) NOT NULL,
    TaxRate               DECIMAL(5,2) NOT NULL DEFAULT (0),
    TaxAmount             DECIMAL(18,2) NOT NULL DEFAULT (0),
    LineTotal             DECIMAL(18,2) NOT NULL
);

CREATE TABLE dbo.DeferredRevenueSchedules (
    DeferredScheduleId INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    ContractId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    InvoiceId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Invoices(InvoiceId),
    RecognitionMonth   DATE NOT NULL,
    FiscalPeriodId     INT NOT NULL FOREIGN KEY REFERENCES dbo.FiscalPeriods(FiscalPeriodId),
    RecognizedAmount   DECIMAL(18,2) NOT NULL,
    Status             NVARCHAR(20) NOT NULL DEFAULT ('Scheduled'),
    JournalEntryId     INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId)
);

/* ----------------------------------------------------------------------------
   Group 7: Payments, Deposits, OwnerStatements, Vendors, Maintenance, Expenses
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.Payments (
    PaymentId      INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    ContractId     INT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    ReservationId  INT NULL FOREIGN KEY REFERENCES dbo.Reservations(ReservationId),
    VoucherNo      NVARCHAR(50) NOT NULL,
    PaymentType    NVARCHAR(25) NOT NULL,
    PaymentDate    DATETIME2 NOT NULL,
    CurrencyId     INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    ExchangeRate   DECIMAL(18,6) NOT NULL DEFAULT (1),
    Amount         DECIMAL(18,2) NOT NULL,
    PaymentMethod  NVARCHAR(30) NOT NULL,
    BankAccountId  INT NULL FOREIGN KEY REFERENCES dbo.BankAccounts(BankAccountId),
    ReferenceNo    NVARCHAR(80) NULL,
    PaymentStatus  NVARCHAR(25) NOT NULL,
    JournalEntryId INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    RowVersion     ROWVERSION NOT NULL,
    CONSTRAINT UQ_Payments_Company_Voucher UNIQUE (CompanyId, VoucherNo)
);

CREATE TABLE dbo.PaymentAllocations (
    AllocationId    INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    PaymentId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Payments(PaymentId),
    InvoiceId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Invoices(InvoiceId),
    AllocatedAmount DECIMAL(18,2) NOT NULL CHECK (AllocatedAmount > 0),
    RowVersion      ROWVERSION NOT NULL
);

CREATE TABLE dbo.SecurityDeposits (
    DepositId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    ContractId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    ParentDepositId  INT NULL FOREIGN KEY REFERENCES dbo.SecurityDeposits(DepositId),
    CustomerId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    DepositAmount    DECIMAL(18,2) NOT NULL,
    ReceivedDate     DATE NOT NULL,
    SettledDate      DATE NULL,
    RefundedAmount   DECIMAL(18,2) NOT NULL DEFAULT (0),
    DeductedAmount   DECIMAL(18,2) NOT NULL DEFAULT (0),
    SettlementStatus NVARCHAR(30) NOT NULL,
    SettlementReason NVARCHAR(50) NULL,
    JournalEntryId   INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    RowVersion       ROWVERSION NOT NULL
);

CREATE TABLE dbo.OwnerStatements (
    StatementId           INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId             INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId              INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    OwnerId               INT NOT NULL FOREIGN KEY REFERENCES dbo.Owners(OwnerId),
    PropertyId            INT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    StatementNo           NVARCHAR(50) NOT NULL,
    PeriodStart           DATE NOT NULL,
    PeriodEnd             DATE NOT NULL,
    GrossCollectedRevenue DECIMAL(18,2) NOT NULL,
    OwnerBorneExpenses    DECIMAL(18,2) NOT NULL DEFAULT (0),
    ManagementFeeDeducted DECIMAL(18,2) NOT NULL DEFAULT (0),
    ManagementFeeVat      DECIMAL(18,2) NOT NULL DEFAULT (0),
    NetPayableToOwner     DECIMAL(18,2) NOT NULL,
    PayoutStatus          NVARCHAR(20) NOT NULL,
    PaidDate              DATE NULL,
    BankAccountId         INT NULL FOREIGN KEY REFERENCES dbo.BankAccounts(BankAccountId),
    TransferReference     NVARCHAR(100) NULL,
    JournalEntryId        INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    RowVersion            ROWVERSION NOT NULL,
    CONSTRAINT UQ_OwnerStatements_Company_No UNIQUE (CompanyId, StatementNo)
);

CREATE TABLE dbo.Vendors (
    VendorId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    VendorCode      NVARCHAR(30) NOT NULL,
    VendorNameAr    NVARCHAR(200) NOT NULL,
    VendorNameEn    NVARCHAR(200) NULL,
    Specialty       NVARCHAR(100) NULL,
    Mobile          NVARCHAR(30) NOT NULL,
    Email           NVARCHAR(150) NULL,
    TaxNumber       NVARCHAR(50) NULL,
    LedgerAccountId INT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId),
    Status          TINYINT NOT NULL DEFAULT (1),
    IsDeleted       BIT NOT NULL DEFAULT (0),
    CONSTRAINT UQ_Vendors_Company_Code UNIQUE (CompanyId, VendorCode)
);

CREATE TABLE dbo.MaintenanceRequests (
    RequestId              INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId              INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId               INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    RequestNo              NVARCHAR(40) NOT NULL,
    PropertyId             INT NOT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    UnitId                 INT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    ContractId             INT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    CustomerId             INT NULL FOREIGN KEY REFERENCES dbo.Customers(CustomerId),
    RequestSource          NVARCHAR(30) NOT NULL,
    RequestType            NVARCHAR(60) NOT NULL,
    Priority               NVARCHAR(20) NOT NULL,
    Description            NVARCHAR(MAX) NOT NULL,
    RequestDate            DATETIME2 NOT NULL,
    ExpectedCompletionDate DATE NULL,
    Status                 NVARCHAR(25) NOT NULL
);

CREATE TABLE dbo.MaintenanceTasks (
    TaskId                INT IDENTITY(1,1) PRIMARY KEY,
    RequestId             INT NOT NULL FOREIGN KEY REFERENCES dbo.MaintenanceRequests(RequestId),
    WorkOrderNo           NVARCHAR(40) NULL,
    VendorId              INT NULL FOREIGN KEY REFERENCES dbo.Vendors(VendorId),
    AssignedToUserId      INT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    QuotedAmount          DECIMAL(18,2) NULL,
    QuoteApprovedByUserId INT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    StartDate             DATETIME2 NULL,
    EndDate               DATETIME2 NULL,
    Cost                  DECIMAL(18,2) NOT NULL DEFAULT (0),
    TaxAmount             DECIMAL(18,2) NOT NULL DEFAULT (0),
    ChargeTo              NVARCHAR(30) NOT NULL CHECK (ChargeTo IN ('Owner','Company','CustomerDeposit')),
    Status                NVARCHAR(25) NOT NULL
);

CREATE TABLE dbo.ExpenseCategories (
    ExpenseCategoryId INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    CategoryNameAr    NVARCHAR(120) NOT NULL,
    CategoryNameEn    NVARCHAR(120) NOT NULL,
    DefaultAccountId  INT NULL FOREIGN KEY REFERENCES dbo.ChartOfAccounts(AccountId)
);

CREATE TABLE dbo.Expenses (
    ExpenseId         INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    PropertyId        INT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    UnitId            INT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    MaintenanceTaskId INT NULL FOREIGN KEY REFERENCES dbo.MaintenanceTasks(TaskId),
    VendorId          INT NULL FOREIGN KEY REFERENCES dbo.Vendors(VendorId),
    ExpenseCategoryId INT NOT NULL FOREIGN KEY REFERENCES dbo.ExpenseCategories(ExpenseCategoryId),
    BorneBy           NVARCHAR(30) NOT NULL CHECK (BorneBy IN ('Owner','Company')),
    ExpenseDate       DATE NOT NULL,
    DueDate           DATE NULL,
    CurrencyId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    ExchangeRate      DECIMAL(18,6) NOT NULL DEFAULT (1),
    Amount            DECIMAL(18,2) NOT NULL,
    TaxId             INT NULL FOREIGN KEY REFERENCES dbo.Taxes(TaxId),
    TaxAmount         DECIMAL(18,2) NOT NULL DEFAULT (0),
    TotalAmount       DECIMAL(18,2) NOT NULL,
    PaidAmount        DECIMAL(18,2) NOT NULL DEFAULT (0),
    PaymentStatus     NVARCHAR(25) NOT NULL CHECK (PaymentStatus IN ('Unpaid','PartiallyPaid','Paid')),
    ReferenceNumber   NVARCHAR(80) NULL,
    JournalEntryId    INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    IsDeleted         BIT NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.VendorPayments (
    VendorPaymentId INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    VendorId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Vendors(VendorId),
    VoucherNo       NVARCHAR(50) NOT NULL,
    PaymentDate     DATETIME2 NOT NULL,
    CurrencyId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    ExchangeRate    DECIMAL(18,6) NOT NULL DEFAULT (1),
    Amount          DECIMAL(18,2) NOT NULL,
    PaymentMethod   NVARCHAR(30) NOT NULL,
    BankAccountId   INT NOT NULL FOREIGN KEY REFERENCES dbo.BankAccounts(BankAccountId),
    ReferenceNo     NVARCHAR(80) NULL,
    Status          NVARCHAR(25) NOT NULL DEFAULT ('Completed'),
    JournalEntryId  INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    RowVersion      ROWVERSION NOT NULL
);

CREATE TABLE dbo.VendorPaymentAllocations (
    AllocationId    INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    VendorPaymentId INT NOT NULL FOREIGN KEY REFERENCES dbo.VendorPayments(VendorPaymentId),
    ExpenseId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Expenses(ExpenseId),
    AllocatedAmount DECIMAL(18,2) NOT NULL CHECK (AllocatedAmount > 0),
    RowVersion      ROWVERSION NOT NULL
);

CREATE TABLE dbo.PostDatedCheques (
    ChequeId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId       INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId        INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    Direction       NVARCHAR(20) NOT NULL CHECK (Direction IN ('Receivable','Payable')),
    ContractId      INT NULL FOREIGN KEY REFERENCES dbo.Contracts(ContractId),
    VendorId        INT NULL FOREIGN KEY REFERENCES dbo.Vendors(VendorId),
    ChequeNo        NVARCHAR(60) NOT NULL,
    BankName        NVARCHAR(120) NOT NULL,
    IssueDate       DATE NOT NULL,
    MaturityDate    DATE NOT NULL,
    CurrencyId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    Amount          DECIMAL(18,2) NOT NULL,
    Status          NVARCHAR(25) NOT NULL CHECK (Status IN ('Received','Deposited','Cleared','Bounced','Replaced','Cancelled')),
    PaymentId       INT NULL FOREIGN KEY REFERENCES dbo.Payments(PaymentId),
    VendorPaymentId INT NULL FOREIGN KEY REFERENCES dbo.VendorPayments(VendorPaymentId),
    JournalEntryId  INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId),
    RowVersion      ROWVERSION NOT NULL
);

CREATE TABLE dbo.BankReconciliations (
    ReconciliationId        INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId               INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    BranchId                INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchId),
    BankAccountId           INT NOT NULL FOREIGN KEY REFERENCES dbo.BankAccounts(BankAccountId),
    StatementDate           DATE NOT NULL,
    StatementStartDate      DATE NOT NULL,
    StatementEndDate        DATE NOT NULL,
    StatementOpeningBalance DECIMAL(18,2) NOT NULL,
    StatementClosingBalance DECIMAL(18,2) NOT NULL,
    BookClosingBalance      DECIMAL(18,2) NOT NULL,
    DifferenceAmount        DECIMAL(18,2) NOT NULL,
    Status                  NVARCHAR(20) NOT NULL DEFAULT ('Draft'),
    ReconciledByUserId      INT NOT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    ApprovedByUserId        INT NULL FOREIGN KEY REFERENCES dbo.Users(UserId),
    RowVersion              ROWVERSION NOT NULL
);

CREATE TABLE dbo.BankReconciliationLines (
    ReconciliationLineId INT IDENTITY(1,1) PRIMARY KEY,
    ReconciliationId     INT NOT NULL FOREIGN KEY REFERENCES dbo.BankReconciliations(ReconciliationId),
    JournalDetailId      INT NULL FOREIGN KEY REFERENCES dbo.JournalDetails(JournalDetailId),
    BankStatementRef     NVARCHAR(100) NULL,
    TransactionDate      DATE NOT NULL,
    Amount               DECIMAL(18,2) NOT NULL,
    IsMatched            BIT NOT NULL DEFAULT (0),
    MatchNotes           NVARCHAR(300) NULL
);

/* ----------------------------------------------------------------------------
   Group 8: Localization, Notifications, WhatsApp, Attachments, Logs & Backup
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.Translations (
    TranslationId INT IDENTITY(1,1) PRIMARY KEY,
    ResourceKey   NVARCHAR(120) NOT NULL UNIQUE,
    ArabicText    NVARCHAR(500) NOT NULL,
    EnglishText   NVARCHAR(500) NOT NULL,
    Category      NVARCHAR(60) NOT NULL
);

CREATE TABLE dbo.SystemMessages (
    MessageCode NVARCHAR(80) PRIMARY KEY,
    ArabicText  NVARCHAR(500) NOT NULL,
    EnglishText NVARCHAR(500) NOT NULL,
    MessageType NVARCHAR(20) NOT NULL
);

CREATE TABLE dbo.OfficialHolidays (
    HolidayId         INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId         INT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    HolidayDate       DATE NOT NULL,
    TitleAr           NVARCHAR(150) NOT NULL,
    TitleEn           NVARCHAR(150) NULL,
    IsRecurringAnnual BIT NOT NULL DEFAULT (0)
);

CREATE TABLE dbo.SystemSettings (
    SettingId    INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId    INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    SettingKey   NVARCHAR(100) NOT NULL,
    SettingValue NVARCHAR(500) NOT NULL,
    Description  NVARCHAR(300) NULL,
    CONSTRAINT UQ_SystemSettings UNIQUE (CompanyId, SettingKey)
);

CREATE TABLE dbo.NotificationTemplates (
    TemplateId       INT IDENTITY(1,1) PRIMARY KEY,
    TemplateCode     NVARCHAR(60) NOT NULL,
    LanguageCode     NVARCHAR(10) NOT NULL FOREIGN KEY REFERENCES dbo.Languages(LanguageCode),
    Channel          NVARCHAR(20) NOT NULL,
    Subject          NVARCHAR(200) NULL,
    Body             NVARCHAR(MAX) NOT NULL,
    MetaTemplateName NVARCHAR(100) NULL,
    IsActive         BIT NOT NULL DEFAULT (1)
);

CREATE TABLE dbo.NotificationsLogs (
    NotificationId  BIGINT IDENTITY(1,1),
    CompanyId       INT NOT NULL,
    ReferenceType   NVARCHAR(40) NOT NULL,
    ReferenceId     BIGINT NOT NULL,
    RecipientUserId INT NOT NULL,
    Channel         NVARCHAR(20) NOT NULL,
    AlertStage      NVARCHAR(40) NOT NULL,
    SentDateKey     DATE NOT NULL,
    MessageBody     NVARCHAR(1000) NOT NULL,
    SentAt          DATETIME2 NOT NULL,
    IsRead          BIT NOT NULL DEFAULT (0),
    CONSTRAINT PK_NotificationsLogs PRIMARY KEY CLUSTERED (NotificationId, SentAt)
) ON PS_MonthlyLogs(SentAt);

CREATE TABLE dbo.WhatsAppMessages (
    MessageId         BIGINT IDENTITY(1,1),
    CompanyId         INT NOT NULL,
    CustomerId        INT NULL,
    OwnerId           INT NULL,
    Mobile            NVARCHAR(30) NOT NULL,
    TemplateId        INT NULL,
    MessageBody       NVARCHAR(MAX) NOT NULL,
    ExternalMessageId NVARCHAR(120) NULL,
    SentDate          DATETIME2 NOT NULL,
    Status            NVARCHAR(25) NOT NULL,
    ErrorMessage      NVARCHAR(500) NULL,
    CONSTRAINT PK_WhatsAppMessages PRIMARY KEY CLUSTERED (MessageId, SentDate)
) ON PS_MonthlyLogs(SentDate);

CREATE TABLE dbo.AuditLogs (
    AuditLogId      BIGINT IDENTITY(1,1),
    CompanyId       INT NULL,
    BranchId        INT NULL,
    UserId          INT NULL,
    PortalAccountId INT NULL,
    Action          NVARCHAR(50) NOT NULL,
    EntityName      NVARCHAR(100) NOT NULL,
    EntityId        NVARCHAR(60) NOT NULL,
    OldValuesJson   NVARCHAR(MAX) NULL,
    NewValuesJson   NVARCHAR(MAX) NULL,
    IpAddress       NVARCHAR(45) NULL,
    CreatedAt       DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_AuditLogs PRIMARY KEY CLUSTERED (AuditLogId, CreatedAt)
) ON PS_MonthlyLogs(CreatedAt);

CREATE TABLE dbo.Attachments (
    AttachmentId       BIGINT IDENTITY(1,1) PRIMARY KEY,
    CompanyId          INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    EntityType         NVARCHAR(40) NOT NULL,
    EntityId           BIGINT NOT NULL,
    AttachmentCategory NVARCHAR(50) NOT NULL,
    FileName           NVARCHAR(255) NOT NULL,
    FileType           NVARCHAR(50) NOT NULL,
    FileSizeBytes      BIGINT NOT NULL,
    StoragePath        NVARCHAR(600) NOT NULL,
    ChecksumSHA256     NVARCHAR(64) NULL,
    IsConfidential     BIT NOT NULL DEFAULT (0),
    UploadedAt         DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME())
);

CREATE TABLE dbo.BackupSchedules (
    ScheduleId         INT IDENTITY(1,1) PRIMARY KEY,
    ScheduleName       NVARCHAR(120) NOT NULL,
    BackupType         NVARCHAR(25) NOT NULL CHECK (BackupType IN ('Full','Differential','TransactionLog','AttachmentsSync')),
    CronExpression     NVARCHAR(50) NOT NULL,
    LocalStoragePath   NVARCHAR(500) NOT NULL,
    CloudStorageTarget NVARCHAR(500) NULL,
    IsEncrypted        BIT NOT NULL DEFAULT (1),
    RetentionDays      INT NOT NULL DEFAULT (30),
    IsActive           BIT NOT NULL DEFAULT (1)
);

CREATE TABLE dbo.BackupLogs (
    BackupLogId       BIGINT IDENTITY(1,1) PRIMARY KEY,
    ScheduleId        INT NULL FOREIGN KEY REFERENCES dbo.BackupSchedules(ScheduleId),
    BackupType        NVARCHAR(25) NOT NULL,
    StartedAt         DATETIME2 NOT NULL,
    CompletedAt       DATETIME2 NULL,
    FilePath          NVARCHAR(600) NOT NULL,
    FileSizeMB        DECIMAL(12,2) NULL,
    ChecksumSHA256    NVARCHAR(64) NULL,
    IsVerifiedRestore BIT NOT NULL DEFAULT (0),
    Status            NVARCHAR(20) NOT NULL,
    ErrorMessage      NVARCHAR(MAX) NULL,
    TriggeredByUserId INT NULL FOREIGN KEY REFERENCES dbo.Users(UserId)
);
GO
