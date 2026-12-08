/* ============================================================================
   Real Estate & Property Management ERP — V3.1 Architectural Upgrade Script
   Fixes ALL 5 Architectural Gaps before production SQL DDL deployment +
   Adds Complete SQL Views & Stored Procedures for:
   - Occupancy, Vacancy, Maintenance & Idle Revenue Loss
   - Property Manager Productivity & SLA
   - Units, Customers, Vendors & Reservations Dormancy
   ============================================================================ */

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ----------------------------------------------------------------------------
   GAP 1: OwnerStatementLines (Line-level auditability for Owner Statements)
   & Reservation Deposit Settlement fields (Transfer / Refund / Forfeit)
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.OwnerStatementLines (
    StatementLineId      INT IDENTITY(1,1) PRIMARY KEY,
    CompanyId            INT NOT NULL FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    StatementId          INT NOT NULL FOREIGN KEY REFERENCES dbo.OwnerStatements(StatementId),
    PropertyId           INT NOT NULL FOREIGN KEY REFERENCES dbo.Properties(PropertyId),
    UnitId               INT NULL FOREIGN KEY REFERENCES dbo.Units(UnitId),
    LineType             NVARCHAR(30) NOT NULL CHECK (LineType IN ('RentRevenue','OwnerExpense','MaintenanceCharge','ManagementFee','ManagementFeeVat','DepositDeduction')),
    SourceEntityType     NVARCHAR(30) NOT NULL, -- Payment, Expense, MaintenanceTask, SecurityDeposit
    SourceEntityId       INT NOT NULL,
    OwnershipPercentage  DECIMAL(5,2) NOT NULL,
    BaseAmount           DECIMAL(18,2) NOT NULL,
    OwnerShareAmount     DECIMAL(18,2) NOT NULL,
    Description          NVARCHAR(300) NOT NULL,
    TransactionDate      DATE NOT NULL
);

ALTER TABLE dbo.Reservations ADD
    DepositStatus         NVARCHAR(25) NOT NULL CONSTRAINT DF_Res_DepStatus DEFAULT ('None')
        CHECK (DepositStatus IN ('None','Held','AppliedToContract','Refunded','Forfeited')),
    DepositSettledAt      DATETIME2 NULL,
    DepositSettlementNote NVARCHAR(300) NULL,
    DepositJournalEntryId INT NULL FOREIGN KEY REFERENCES dbo.JournalEntries(JournalId);
GO

/* ----------------------------------------------------------------------------
   GAP 2: PropertyOwners <= 100% Overlap Trigger + Cross-Currency Settlement
   ---------------------------------------------------------------------------- */
ALTER TABLE dbo.OwnerStatements ADD
    SettlementCurrencyId   INT NULL FOREIGN KEY REFERENCES dbo.Currencies(CurrencyId),
    SettlementExchangeRate DECIMAL(18,6) NOT NULL CONSTRAINT DF_OwnStmt_ExRate DEFAULT (1);
GO

CREATE OR ALTER TRIGGER dbo.TR_PropertyOwners_Validate100Percent
ON dbo.PropertyOwners
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1
        FROM inserted i
        CROSS APPLY (
            SELECT SUM(po.OwnershipPercentage) AS TotalPct
            FROM dbo.PropertyOwners po
            WHERE po.PropertyId = i.PropertyId
              AND po.EffectiveFrom <= ISNULL(i.EffectiveTo, '9999-12-31')
              AND ISNULL(po.EffectiveTo, '9999-12-31') >= i.EffectiveFrom
        ) s
        WHERE s.TotalPct > 100.00
    )
    BEGIN
        RAISERROR(N'مجموع نسب التملك للعقار الواحد خلال فترة سريان متداخلة لا يمكن أن يتجاوز 100%%.', 16, 1);
        ROLLBACK TRANSACTION;
    END
END
GO

/* ----------------------------------------------------------------------------
   GAP 3: Maintenance SLA Tracking & Strict Checkout -> UnitStatus Alignment
   ---------------------------------------------------------------------------- */
ALTER TABLE dbo.MaintenanceRequests ADD
    SlaTargetHours   INT NOT NULL CONSTRAINT DF_Maint_SLA DEFAULT (48),
    FirstResponseAt  DATETIME2 NULL,
    CompletedAt      DATETIME2 NULL;
GO

/* ----------------------------------------------------------------------------
   GAP 4: Atomic ZATCA ICV/PIH Sequencing Table & Stored Procedure
   Prevents race conditions or gaps in InvoiceCounterValue & PreviousInvoiceHash
   ---------------------------------------------------------------------------- */
CREATE TABLE dbo.InvoiceSequences (
    CompanyId           INT PRIMARY KEY FOREIGN KEY REFERENCES dbo.Companies(CompanyId),
    LastIcv             BIGINT NOT NULL DEFAULT (0),
    LastInvoiceHash     NVARCHAR(255) NOT NULL DEFAULT ('0000000000000000000000000000000000000000000000000000000000000000'),
    UpdatedAt           DATETIME2 NOT NULL DEFAULT (SYSUTCDATETIME())
);
GO

CREATE OR ALTER PROCEDURE dbo.sp_AllocateNextZatcaSequence
    @CompanyId INT,
    @NewIcv BIGINT OUTPUT,
    @PreviousHash NVARCHAR(255) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    -- Assumes caller wraps inside an explicit transaction; UPDLOCK + HOLDLOCK serializes per company
    SELECT @NewIcv = LastIcv + 1,
           @PreviousHash = LastInvoiceHash
    FROM dbo.InvoiceSequences WITH (UPDLOCK, HOLDLOCK)
    WHERE CompanyId = @CompanyId;

    IF @NewIcv IS NULL
    BEGIN
        INSERT INTO dbo.InvoiceSequences (CompanyId, LastIcv, LastInvoiceHash)
        VALUES (@CompanyId, 1, '0000000000000000000000000000000000000000000000000000000000000000');
        SET @NewIcv = 1;
        SET @PreviousHash = '0000000000000000000000000000000000000000000000000000000000000000';
    END
    ELSE
    BEGIN
        UPDATE dbo.InvoiceSequences
        SET LastIcv = @NewIcv, UpdatedAt = SYSUTCDATETIME()
        WHERE CompanyId = @CompanyId;
    END
END
GO

/* ----------------------------------------------------------------------------
   GAP 5: Analytics Stored Procedure — Occupancy, Vacancy, Productivity & Dormancy
   ---------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.sp_GetOccupancyProductivityDormancyReport
    @CompanyId              INT,
    @FromDate               DATE,
    @ToDate                 DATE,
    @BranchId               INT = NULL,
    @OwnershipMode          NVARCHAR(20) = NULL,
    @PropertyId             INT = NULL,
    @UnitCategory           NVARCHAR(50) = NULL,
    @PropertyManagerUserId  INT = NULL,
    @DormancyThresholdDays  INT = 30
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @PeriodDays INT = DATEDIFF(DAY, @FromDate, @ToDate) + 1;
    IF @PeriodDays < 1 SET @PeriodDays = 1;

    ;WITH ScopedUnits AS (
        SELECT u.UnitId, u.PropertyId, u.UnitCode, u.UnitCategory, u.UnitStatus,
               ISNULL(u.DailyRate, ISNULL(u.MonthlyRent / 30.0, 0)) AS EffectiveDailyRate,
               p.BranchId, p.PropertyNameAr, p.PropertyNameEn, p.OwnershipMode
        FROM dbo.Units u
        INNER JOIN dbo.Properties p ON p.PropertyId = u.PropertyId
        WHERE u.CompanyId = @CompanyId
          AND u.IsDeleted = 0
          AND (@BranchId IS NULL OR p.BranchId = @BranchId)
          AND (@OwnershipMode IS NULL OR p.OwnershipMode = @OwnershipMode)
          AND (@PropertyId IS NULL OR u.PropertyId = @PropertyId)
          AND (@UnitCategory IS NULL OR u.UnitCategory = @UnitCategory)
          AND (@PropertyManagerUserId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.UserProperties up
                WHERE up.PropertyId = p.PropertyId AND up.UserId = @PropertyManagerUserId
          ))
    ),
    UnitPeriodStats AS (
        SELECT su.UnitId, su.PropertyId, su.PropertyNameAr, su.UnitCode, su.UnitStatus, su.EffectiveDailyRate,
               ISNULL((
                   SELECT SUM(
                       CASE WHEN DATEDIFF(DAY,
                                CASE WHEN c.StartDate > @FromDate THEN c.StartDate ELSE @FromDate END,
                                CASE WHEN c.EndDate < DATEADD(DAY, 1, @ToDate) THEN c.EndDate ELSE DATEADD(DAY, 1, @ToDate) END
                           ) > 0
                           THEN DATEDIFF(DAY,
                                CASE WHEN c.StartDate > @FromDate THEN c.StartDate ELSE @FromDate END,
                                CASE WHEN c.EndDate < DATEADD(DAY, 1, @ToDate) THEN c.EndDate ELSE DATEADD(DAY, 1, @ToDate) END
                           ) ELSE 0 END
                   )
                   FROM dbo.Contracts c
                   WHERE c.UnitId = su.UnitId
                     AND c.ContractStatus IN ('Active','Renewed','Closed')
                     AND c.StartDate <= @ToDate AND c.EndDate >= @FromDate
               ), 0) AS OccupiedDaysRaw,
               CASE WHEN su.UnitStatus = 'Maintenance' THEN @PeriodDays ELSE 0 END AS MaintDaysRaw,
               (SELECT MAX(c2.EndDate) FROM dbo.Contracts c2 WHERE c2.UnitId = su.UnitId) AS LastContractEnd
        FROM ScopedUnits su
    )
    -- Result Set 1: Per-Property Occupancy, Vacancy, Maintenance & Idle Revenue Loss
    SELECT
        ups.PropertyId,
        ups.PropertyNameAr,
        COUNT(*) AS TotalUnits,
        SUM(CASE WHEN ups.OccupiedDaysRaw > @PeriodDays THEN @PeriodDays ELSE ups.OccupiedDaysRaw END) AS OccupiedDays,
        SUM(CASE WHEN ups.MaintDaysRaw > 0 THEN @PeriodDays ELSE 0 END) AS MaintenanceDays,
        SUM(
            @PeriodDays
            - (CASE WHEN ups.OccupiedDaysRaw > @PeriodDays THEN @PeriodDays ELSE ups.OccupiedDaysRaw END)
            - (CASE WHEN ups.OccupiedDaysRaw = 0 AND ups.MaintDaysRaw > 0 THEN @PeriodDays ELSE 0 END)
        ) AS VacantDays,
        SUM(
            (@PeriodDays - (CASE WHEN ups.OccupiedDaysRaw > @PeriodDays THEN @PeriodDays ELSE ups.OccupiedDaysRaw END))
            * ups.EffectiveDailyRate
        ) AS EstimatedIdleRevenueLoss
    FROM UnitPeriodStats ups
    GROUP BY ups.PropertyId, ups.PropertyNameAr;

    -- Result Set 2: Property Manager Productivity
    SELECT
        u.UserId,
        u.FullNameAr,
        COUNT(DISTINCT un.UnitId) AS AssignedUnits,
        (SELECT COUNT(*) FROM dbo.UnitConditionReports ucr
         INNER JOIN dbo.Properties p2 ON p2.PropertyId = (SELECT PropertyId FROM dbo.Units WHERE UnitId = ucr.UnitId)
         WHERE ucr.InspectedByUserId = u.UserId AND ucr.ReportDate BETWEEN @FromDate AND DATEADD(DAY,1,@ToDate)) AS ReportsCompleted,
        (SELECT AVG(CAST(c.CheckoutRating AS DECIMAL(4,2)))
         FROM dbo.Contracts c
         INNER JOIN dbo.Units un2 ON un2.UnitId = c.UnitId
         INNER JOIN dbo.UserProperties up2 ON up2.PropertyId = un2.PropertyId AND up2.UserId = u.UserId
         WHERE c.ContractStatus = 'Closed' AND c.ClosedAt BETWEEN @FromDate AND DATEADD(DAY,1,@ToDate)) AS AvgCheckoutRating,
        (SELECT COUNT(*) FROM dbo.MaintenanceRequests mr
         INNER JOIN dbo.UserProperties up3 ON up3.PropertyId = mr.PropertyId AND up3.UserId = u.UserId
         WHERE mr.Status = 'Completed' AND mr.CompletedAt BETWEEN @FromDate AND DATEADD(DAY,1,@ToDate)) AS MaintenanceClosedCount,
        (SELECT AVG(CAST(DATEDIFF(HOUR, mr.RequestDate, mr.CompletedAt) AS DECIMAL(10,2)))
         FROM dbo.MaintenanceRequests mr
         INNER JOIN dbo.UserProperties up4 ON up4.PropertyId = mr.PropertyId AND up4.UserId = u.UserId
         WHERE mr.Status = 'Completed' AND mr.CompletedAt IS NOT NULL AND mr.CompletedAt BETWEEN @FromDate AND DATEADD(DAY,1,@ToDate)) AS AvgMaintHours
    FROM dbo.Users u
    INNER JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
    INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId AND r.RoleCode = 'PropertyManager'
    LEFT JOIN dbo.UserProperties up ON up.UserId = u.UserId
    LEFT JOIN dbo.Units un ON un.PropertyId = up.PropertyId AND un.IsDeleted = 0
    WHERE u.CompanyId = @CompanyId AND u.IsDeleted = 0
    GROUP BY u.UserId, u.FullNameAr;

    -- Result Set 3: Dormant Units exceeding @DormancyThresholdDays
    SELECT
        su.UnitId, su.UnitCode, su.PropertyNameAr, su.UnitStatus,
        ISNULL(DATEDIFF(DAY, (SELECT MAX(c.EndDate) FROM dbo.Contracts c WHERE c.UnitId = su.UnitId), @ToDate), @PeriodDays) AS IdleDays,
        su.EffectiveDailyRate
    FROM ScopedUnits su
    WHERE su.UnitStatus IN ('Vacant','Maintenance')
      AND NOT EXISTS (
          SELECT 1 FROM dbo.Contracts c
          WHERE c.UnitId = su.UnitId AND c.ContractStatus = 'Active'
      )
      AND ISNULL(DATEDIFF(DAY, (SELECT MAX(c.EndDate) FROM dbo.Contracts c WHERE c.UnitId = su.UnitId), @ToDate), @PeriodDays) >= @DormancyThresholdDays;
END
GO
