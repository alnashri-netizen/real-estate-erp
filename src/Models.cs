using System;
using System.Collections.Generic;

namespace RealEstateErp
{
    public class Company
    {
        public int CompanyId;
        public string CompanyCode;
        public string CompanyNameAr;
        public string CompanyNameEn;
        public string CommercialNo;
        public string TaxNumber;
        public int BaseCurrencyId = 1;
        public string Phone;
        public string Email;
        public string Address;
        public int Status = 1;
    }

    public class Branch
    {
        public int BranchId;
        public int CompanyId;
        public string BranchCode;
        public string BranchNameAr;
        public string BranchNameEn;
        public string ManagerName;
        public string Phone;
        public double Latitude;
        public double Longitude;
        public int Status = 1;
    }

    public class ErpUser
    {
        public int UserId;
        public int CompanyId;
        public string FullNameAr;
        public string FullNameEn;
        public string Username;
        public string Email;
        public string PasswordHash;
        public string RoleCode; // Admin, Accountant, Operator, PropertyManager
        public List<int> BranchIds = new List<int>();
        public List<int> PropertyIds = new List<int>();
        public string LanguageCode = "ar";
        public string DirectionCode = "rtl";
        public string ThemeCode = "Light";
        public string CalendarType = "Gregorian";
        public bool IsActive = true;
    }

    public class PortalAccount
    {
        public int PortalAccountId;
        public int CompanyId;
        public string PortalUserType; // Owner, Customer
        public int? OwnerId;
        public int? CustomerId;
        public string Username;
        public string PasswordHash;
        public string FullNameAr;
        public string FullNameEn;
        public string PreferredLangCode = "ar";
        public bool IsActive = true;
    }

    public class Owner
    {
        public int OwnerId;
        public int CompanyId;
        public string OwnerCode;
        public string OwnerType; // Individual, Company, Partnership
        public string FullNameAr;
        public string FullNameEn;
        public string IdOrRegEncrypted;
        public string IdOrRegMasked;
        public string TaxNumber;
        public string Mobile;
        public string Email;
        public string BankName;
        public string IBANEncrypted;
        public string IBANMasked;
        public string ManagementFeeType; // Percentage, Fixed
        public decimal ManagementFeeValue;
        public int PayoutDayOfMonth = 1;
        public int Status = 1;
        public string CreatedAt;
    }

    public class PropertyOwner
    {
        public int PropertyOwnerId;
        public int CompanyId;
        public int PropertyId;
        public int OwnerId;
        public decimal OwnershipPercentage;
        public string CustomMgmtFeeType;
        public decimal? CustomMgmtFeeValue;
        public bool IsPrimaryContact;
    }

    public class Property
    {
        public int PropertyId;
        public int CompanyId;
        public int BranchId;
        public string PropertyCode;
        public string PropertyNameAr;
        public string PropertyNameEn;
        public string OwnershipMode; // Managed, CompanyOwned
        public string PropertyType;  // Building, Villa, Complex, CommercialShop
        public string PropertyActivity; // Residential, Commercial, Administrative, Mixed
        public string Country;
        public string Region;
        public string City;
        public string District;
        public string Address;
        public string DeedNumber;
        public double Latitude;
        public double Longitude;
        public string GoogleMapUrl;
        public int CostCenterId;
        public int Status = 1;
    }

    public class Unit
    {
        public int UnitId;
        public int CompanyId;
        public int PropertyId;
        public string UnitCode;
        public string UnitNumber;
        public string FloorNo;
        public string UnitCategory;
        public decimal Area;
        public int Bedrooms;
        public int Bathrooms;
        public int ParkingCount;
        public string ElectricityMeterNo;
        public string WaterMeterNo;
        public decimal DailyRate;
        public decimal WeeklyRate;
        public decimal MonthlyRent;
        public decimal AnnualRent;
        public decimal DefaultDeposit;
        public string UnitStatus = "Vacant"; // Vacant, Reserved, Occupied, Maintenance
        public int RowVersion = 1;
        public bool IsDeleted = false;
    }

    public class SeasonalPricingRule
    {
        public int RuleId;
        public int CompanyId;
        public int? PropertyId;
        public int? UnitId;
        public string RuleNameAr;
        public string RuleNameEn;
        public string StartDate;
        public string EndDate;
        public decimal? DailyRateOverride;
        public decimal? PercentageAdjustment;
        public int Priority = 10;
        public bool IsActive = true;
    }

    public class UtilityReading
    {
        public int ReadingId;
        public int CompanyId;
        public int BranchId;
        public int UnitId;
        public int? ContractId;
        public string UtilityType; // Electricity, Water, Gas
        public string MeterNo;
        public string ReadingDate;
        public decimal PreviousReading;
        public decimal CurrentReading;
        public decimal ConsumedUnits;
        public decimal UnitTariff;
        public decimal TotalCharge;
        public bool IsBilled;
        public int? InvoiceId;
    }

    public class Customer
    {
        public int CustomerId;
        public int CompanyId;
        public string CustomerCode;
        public string FullNameAr;
        public string FullNameEn;
        public string NationalIdEncrypted;
        public string NationalIdMasked;
        public string IdExpiryDate;
        public string Nationality;
        public string Mobile;
        public string WhatsApp;
        public bool WhatsAppOptIn = true;
        public string Email;
        public string PreferredLangCode = "ar";
        public bool IsBlacklisted = false;
        public string BlacklistReason;
        public string LoyaltyTier = "Standard"; // Standard, Silver, Gold
    }

    public class CustomerInternalNote
    {
        public int NoteId;
        public int CompanyId;
        public int CustomerId;
        public int CreatedByUserId;
        public string CreatedByName;
        public string Severity; // Info, Alert, Warning
        public string NoteText;
        public string CreatedAt;
    }

    public class LoyaltyRule
    {
        public int LoyaltyRuleId;
        public int CompanyId;
        public string TierCode;
        public string TierNameAr;
        public string TierNameEn;
        public int MinCompletedVisits;
        public decimal DiscountPercent;
    }

    public class Reservation
    {
        public int ReservationId;
        public int CompanyId;
        public int BranchId;
        public string ReservationNo;
        public int CustomerId;
        public int UnitId;
        public string StartDate;
        public string EndDate;
        public string HoldExpiresAt;
        public decimal ReservationAmount;
        public string Status = "Pending"; // Pending, Confirmed, ConvertedToContract, Cancelled, Expired
        public string Notes;
        public int RowVersion = 1;
    }

    public class Contract
    {
        public int ContractId;
        public int CompanyId;
        public int BranchId;
        public string ContractNo;
        public int? ParentContractId;
        public int? ReservationId;
        public int CustomerId;
        public int UnitId;
        public string EjarContractNo;
        public string EjarStatus; // NotRegistered, Active, Terminated
        public decimal EjarNetworkFee;
        public string RentalType; // Daily, Weekly, Monthly, Annual
        public string PaymentCycle; // Upfront, Monthly, Quarterly, Annual
        public string StartDate;
        public string EndDate;
        public int DurationDays;
        public int CurrencyId = 1;
        public decimal SubtotalAmount;
        public decimal DiscountAmount;
        public decimal VatRate = 15m;
        public decimal VatAmount;
        public decimal ContractAmount;
        public decimal DepositAmount;
        public string ContractStatus = "Active"; // Draft, Active, Renewed, Closed
        public int? CheckoutRating;
        public string ExitUnitCondition;
        public string CheckoutNotes;
        public string ClosedAt;
        public int? ClosedByUserId;
        public int RowVersion = 1;
        public string CreatedAt;
    }

    public class UnitConditionReport
    {
        public int ReportId;
        public int CompanyId;
        public int ContractId;
        public int UnitId;
        public string ReportType; // CheckIn, CheckOut
        public string ReportDate;
        public decimal ElectricityReading;
        public decimal WaterReading;
        public string OverallCondition;
        public string Notes;
        public string SignedByName;
        public int InspectedByUserId;
    }

    public class InvoiceLine
    {
        public int InvoiceLineId;
        public string LineType;
        public string Description;
        public decimal Quantity;
        public decimal UnitPrice;
        public decimal TaxRate;
        public decimal TaxAmount;
        public decimal LineTotal;
    }

    public class Invoice
    {
        public int InvoiceId;
        public int CompanyId;
        public int BranchId;
        public int ContractId;
        public int CustomerId;
        public string InvoiceNo;
        public string InvoiceType = "StandardTax";
        public string InvoiceUUID;
        public long InvoiceCounterValue;
        public string InvoiceHash;
        public string PreviousInvoiceHash;
        public string ZatcaStatus = "Cleared";
        public string InvoiceDate;
        public string DueDate;
        public int CurrencyId = 1;
        public decimal ExchangeRate = 1m;
        public decimal Amount;
        public decimal TaxAmount;
        public decimal TotalAmount;
        public decimal PaidAmount;
        public string QRCodeData;
        public int? JournalEntryId;
        public string Status = "Issued"; // Issued, PartiallyPaid, Paid, Overdue, Credited
        public int RowVersion = 1;
        public List<InvoiceLine> Lines = new List<InvoiceLine>();
    }

    public class CreditNoteLine
    {
        public int CreditNoteLineId;
        public string Description;
        public decimal Quantity;
        public decimal UnitPrice;
        public decimal TaxRate;
        public decimal TaxAmount;
        public decimal LineTotal;
    }

    public class CreditNote
    {
        public int CreditNoteId;
        public int CompanyId;
        public int BranchId;
        public int OriginalInvoiceId;
        public string CreditNoteNo;
        public string CreditNoteUUID;
        public long InvoiceCounterValue;
        public string CreditNoteHash;
        public string PreviousInvoiceHash;
        public string ZatcaStatus = "Cleared";
        public string QRCodeData;
        public string IssueDate;
        public string Reason;
        public decimal Amount;
        public decimal TaxAmount;
        public decimal TotalAmount;
        public int? JournalEntryId;
        public List<CreditNoteLine> Lines = new List<CreditNoteLine>();
    }

    public class DeferredRevenueSchedule
    {
        public int DeferredScheduleId;
        public int CompanyId;
        public int ContractId;
        public int InvoiceId;
        public string RecognitionMonth;
        public decimal RecognizedAmount;
        public string Status = "Scheduled"; // Scheduled, Recognized
        public int? JournalEntryId;
    }

    public class PaymentAllocation
    {
        public int AllocationId;
        public int CompanyId;
        public int PaymentId;
        public int InvoiceId;
        public decimal AllocatedAmount;
        public int RowVersion = 1;
    }

    public class Payment
    {
        public int PaymentId;
        public int CompanyId;
        public int BranchId;
        public int? ContractId;
        public int? ReservationId;
        public string VoucherNo;
        public string PaymentType; // ReservationDeposit, Rent, SecurityDeposit, Refund
        public string PaymentDate;
        public int CurrencyId = 1;
        public decimal ExchangeRate = 1m;
        public decimal Amount;
        public string PaymentMethod; // Cash, BankTransfer, MadaCard, Cheque
        public int BankAccountId;
        public string ReferenceNo;
        public string PaymentStatus = "Completed";
        public int? JournalEntryId;
        public int RowVersion = 1;
    }

    public class SecurityDeposit
    {
        public int DepositId;
        public int CompanyId;
        public int ContractId;
        public int? ParentDepositId;
        public int CustomerId;
        public decimal DepositAmount;
        public string ReceivedDate;
        public string SettledDate;
        public decimal RefundedAmount;
        public decimal DeductedAmount;
        public string SettlementStatus = "Held"; // Held, Transferred, Refunded, PartiallyDeducted, Forfeited
        public string SettlementReason;
        public int? JournalEntryId;
        public int RowVersion = 1;
    }

    public class OwnerStatement
    {
        public int StatementId;
        public int CompanyId;
        public int BranchId;
        public int OwnerId;
        public int? PropertyId;
        public string StatementNo;
        public string PeriodStart;
        public string PeriodEnd;
        public decimal GrossCollectedRevenue;
        public decimal OwnerBorneExpenses;
        public decimal ManagementFeeDeducted;
        public decimal ManagementFeeVat;
        public decimal NetPayableToOwner;
        public string PayoutStatus = "Draft"; // Draft, Approved, Paid
        public string PaidDate;
        public int? BankAccountId;
        public string TransferReference;
        public int? JournalEntryId;
        public int RowVersion = 1;
    }

    public class Vendor
    {
        public int VendorId;
        public int CompanyId;
        public string VendorCode;
        public string VendorNameAr;
        public string VendorNameEn;
        public string Specialty;
        public string Mobile;
        public string TaxNumber;
        public int Status = 1;
    }

    public class MaintenanceRequest
    {
        public int RequestId;
        public int CompanyId;
        public int BranchId;
        public string RequestNo;
        public int PropertyId;
        public int? UnitId;
        public int? ContractId;
        public int? CustomerId;
        public string RequestSource;
        public string RequestType;
        public string Priority;
        public string Description;
        public string RequestDate;
        public string ExpectedCompletionDate;
        public string Status = "Open"; // Open, Quoted, Assigned, InProgress, Completed
        public int? VendorId;
        public string WorkOrderNo;
        public decimal? QuotedAmount;
        public decimal ActualCost;
        public string ChargeTo = "Owner"; // Owner, Company, CustomerDeposit
    }

    public class Expense
    {
        public int ExpenseId;
        public int CompanyId;
        public int BranchId;
        public int? PropertyId;
        public int? UnitId;
        public int? MaintenanceRequestId;
        public int? VendorId;
        public string CategoryNameAr;
        public string CategoryNameEn;
        public string BorneBy; // Owner, Company
        public string ExpenseDate;
        public string DueDate;
        public int CurrencyId = 1;
        public decimal Amount;
        public decimal TaxAmount;
        public decimal TotalAmount;
        public decimal PaidAmount;
        public string PaymentStatus = "Unpaid"; // Unpaid, PartiallyPaid, Paid
        public string ReferenceNumber;
        public int? JournalEntryId;
    }

    public class VendorPaymentAllocation
    {
        public int AllocationId;
        public int VendorPaymentId;
        public int ExpenseId;
        public decimal AllocatedAmount;
    }

    public class VendorPayment
    {
        public int VendorPaymentId;
        public int CompanyId;
        public int BranchId;
        public int VendorId;
        public string VoucherNo;
        public string PaymentDate;
        public decimal Amount;
        public string PaymentMethod;
        public int BankAccountId;
        public string ReferenceNo;
        public int? JournalEntryId;
        public int RowVersion = 1;
        public List<VendorPaymentAllocation> Allocations = new List<VendorPaymentAllocation>();
    }

    public class Account
    {
        public int AccountId;
        public int CompanyId;
        public string AccountCode;
        public string AccountNameAr;
        public string AccountNameEn;
        public string AccountType; // Assets, Liabilities, Equity, Revenue, Expenses
        public bool IsPosting = true;
    }

    public class CostCenter
    {
        public int CostCenterId;
        public int CompanyId;
        public int BranchId;
        public string CostCenterCode;
        public string CostCenterNameAr;
        public string CostCenterNameEn;
    }

    public class FiscalPeriod
    {
        public int FiscalPeriodId;
        public int CompanyId;
        public int FiscalYear;
        public string PeriodName;
        public string StartDate;
        public string EndDate;
        public bool IsClosed;
    }

    public class JournalDetail
    {
        public int JournalDetailId;
        public int AccountId;
        public int? CostCenterId;
        public int CurrencyId = 1;
        public decimal ExchangeRate = 1m;
        public decimal ForeignDebit;
        public decimal ForeignCredit;
        public decimal Debit;
        public decimal Credit;
        public string Notes;
    }

    public class JournalEntry
    {
        public int JournalId;
        public int CompanyId;
        public int BranchId;
        public int FiscalPeriodId;
        public string JournalNo;
        public string JournalDate;
        public string Description;
        public string ReferenceType;
        public int? ReferenceId;
        public bool Posted = true;
        public List<JournalDetail> Details = new List<JournalDetail>();
    }

    public class BankAccount
    {
        public int BankAccountId;
        public int CompanyId;
        public int BranchId;
        public string AccountCategory; // Bank, CashBox
        public string BankName;
        public string AccountNumber;
        public int CurrencyId = 1;
        public int LedgerAccountId;
        public decimal CurrentBalance;
    }

    public class PostDatedCheque
    {
        public int ChequeId;
        public int CompanyId;
        public int BranchId;
        public string Direction; // Receivable, Payable
        public int? ContractId;
        public int? VendorId;
        public string ChequeNo;
        public string BankName;
        public string IssueDate;
        public string MaturityDate;
        public decimal Amount;
        public string Status = "Received"; // Received, Deposited, Cleared, Bounced
        public int? PaymentId;
        public int? JournalEntryId;
        public int RowVersion = 1;
    }

    public class BankReconciliation
    {
        public int ReconciliationId;
        public int CompanyId;
        public int BranchId;
        public int BankAccountId;
        public string StatementDate;
        public decimal StatementClosingBalance;
        public decimal BookClosingBalance;
        public decimal DifferenceAmount;
        public string Status = "Reconciled";
        public int ReconciledByUserId;
        public int RowVersion = 1;
    }

    public class Currency
    {
        public int CurrencyId;
        public string CurrencyCode;
        public string CurrencyNameAr;
        public string CurrencyNameEn;
        public decimal ExchangeRate;
        public bool IsBaseCurrency;
    }

    public class OfficialHoliday
    {
        public int HolidayId;
        public string HolidayDate;
        public string TitleAr;
        public string TitleEn;
    }

    public class NotificationLog
    {
        public long NotificationId;
        public int CompanyId;
        public string ReferenceType;
        public long ReferenceId;
        public int RecipientUserId;
        public string Channel;
        public string AlertStage;
        public string SentDateKey;
        public string MessageBodyAr;
        public string MessageBodyEn;
        public string SentAt;
        public bool IsRead;
    }

    public class WhatsAppLog
    {
        public long MessageId;
        public int CompanyId;
        public int? CustomerId;
        public string Mobile;
        public string MessageBody;
        public string SentDate;
        public string Status;
    }

    public class AuditLog
    {
        public long AuditLogId;
        public int? CompanyId;
        public int? UserId;
        public string Username;
        public string Action;
        public string EntityName;
        public string EntityId;
        public string OldValuesJson;
        public string NewValuesJson;
        public string CreatedAt;
    }

    public class BackupSchedule
    {
        public int ScheduleId;
        public string ScheduleName;
        public string BackupType;
        public string CronExpression;
        public string LocalStoragePath;
        public string CloudStorageTarget;
        public bool IsEncrypted = true;
        public int RetentionDays = 30;
        public bool IsActive = true;
    }

    public class BackupLog
    {
        public long BackupLogId;
        public int? ScheduleId;
        public string BackupType;
        public string StartedAt;
        public string CompletedAt;
        public string FilePath;
        public string FileName;
        public decimal FileSizeMB;
        public string ChecksumSHA256;
        public bool IsVerifiedRestore;
        public string Status;
        public int? TriggeredByUserId;
    }

    public class ErpDatabase
    {
        public int NextId = 1000;
        public string LastInvoiceHash = "0000000000000000000000000000000000000000000000000000000000000000";
        public long InvoiceIcvCounter = 100;

        public List<Company> Companies = new List<Company>();
        public List<Branch> Branches = new List<Branch>();
        public List<ErpUser> Users = new List<ErpUser>();
        public List<PortalAccount> PortalAccounts = new List<PortalAccount>();
        public List<Owner> Owners = new List<Owner>();
        public List<PropertyOwner> PropertyOwners = new List<PropertyOwner>();
        public List<Property> Properties = new List<Property>();
        public List<Unit> Units = new List<Unit>();
        public List<SeasonalPricingRule> SeasonalPricingRules = new List<SeasonalPricingRule>();
        public List<UtilityReading> UtilityReadings = new List<UtilityReading>();
        public List<Customer> Customers = new List<Customer>();
        public List<CustomerInternalNote> CustomerNotes = new List<CustomerInternalNote>();
        public List<LoyaltyRule> LoyaltyRules = new List<LoyaltyRule>();
        public List<Reservation> Reservations = new List<Reservation>();
        public List<Contract> Contracts = new List<Contract>();
        public List<UnitConditionReport> ConditionReports = new List<UnitConditionReport>();
        public List<Invoice> Invoices = new List<Invoice>();
        public List<CreditNote> CreditNotes = new List<CreditNote>();
        public List<DeferredRevenueSchedule> DeferredRevenues = new List<DeferredRevenueSchedule>();
        public List<Payment> Payments = new List<Payment>();
        public List<PaymentAllocation> PaymentAllocations = new List<PaymentAllocation>();
        public List<SecurityDeposit> SecurityDeposits = new List<SecurityDeposit>();
        public List<OwnerStatement> OwnerStatements = new List<OwnerStatement>();
        public List<Vendor> Vendors = new List<Vendor>();
        public List<MaintenanceRequest> MaintenanceRequests = new List<MaintenanceRequest>();
        public List<Expense> Expenses = new List<Expense>();
        public List<VendorPayment> VendorPayments = new List<VendorPayment>();
        public List<Account> Accounts = new List<Account>();
        public List<CostCenter> CostCenters = new List<CostCenter>();
        public List<FiscalPeriod> FiscalPeriods = new List<FiscalPeriod>();
        public List<JournalEntry> JournalEntries = new List<JournalEntry>();
        public List<BankAccount> BankAccounts = new List<BankAccount>();
        public List<PostDatedCheque> PostDatedCheques = new List<PostDatedCheque>();
        public List<BankReconciliation> BankReconciliations = new List<BankReconciliation>();
        public List<Currency> Currencies = new List<Currency>();
        public List<OfficialHoliday> OfficialHolidays = new List<OfficialHoliday>();
        public List<NotificationLog> Notifications = new List<NotificationLog>();
        public List<WhatsAppLog> WhatsAppLogs = new List<WhatsAppLog>();
        public List<AuditLog> AuditLogs = new List<AuditLog>();
        public List<BackupSchedule> BackupSchedules = new List<BackupSchedule>();
        public List<BackupLog> BackupLogs = new List<BackupLog>();
    }
}
