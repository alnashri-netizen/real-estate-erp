using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace RealEstateErp
{
    public class DataStore
    {
        public readonly object SyncRoot = new object();
        public readonly string DataDir;
        public readonly string DbPath;
        public readonly string BackupDir;
        public ErpDatabase Db;

        private static readonly byte[] AesKey = Encoding.UTF8.GetBytes("RealEstateERP_V3_AES256_Key_2026"); // 32 bytes

        public DataStore(string baseDir)
        {
            DataDir = Path.Combine(baseDir, "data");
            BackupDir = Path.Combine(baseDir, "backups");
            DbPath = Path.Combine(DataDir, "erp_database.json");
            if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir);
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);
            LoadOrSeed();
        }

        public static string HashPassword(string raw)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes("ERP_SALT_2026::" + (raw ?? "")));
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        public static string ComputeSha256(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(data);
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        public static string EncryptPii(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            using (var aes = Aes.Create())
            {
                aes.Key = AesKey;
                aes.GenerateIV();
                using (var enc = aes.CreateEncryptor())
                {
                    var input = Encoding.UTF8.GetBytes(plain);
                    var cipher = enc.TransformFinalBlock(input, 0, input.Length);
                    var combined = new byte[aes.IV.Length + cipher.Length];
                    Array.Copy(aes.IV, 0, combined, 0, aes.IV.Length);
                    Array.Copy(cipher, 0, combined, aes.IV.Length, cipher.Length);
                    return Convert.ToBase64String(combined);
                }
            }
        }

        public static string MaskValue(string val)
        {
            if (string.IsNullOrEmpty(val)) return "";
            if (val.Length <= 4) return "****";
            return val.Substring(0, 2) + new string('*', Math.Max(4, val.Length - 6)) + val.Substring(val.Length - 4);
        }

        public static string BuildZatcaQrTlv(string sellerName, string taxNo, string timestampIso, string total, string vat)
        {
            var ms = new MemoryStream();
            WriteTlv(ms, 1, sellerName);
            WriteTlv(ms, 2, taxNo);
            WriteTlv(ms, 3, timestampIso);
            WriteTlv(ms, 4, total);
            WriteTlv(ms, 5, vat);
            return Convert.ToBase64String(ms.ToArray());
        }

        private static void WriteTlv(MemoryStream ms, byte tag, string val)
        {
            var bytes = Encoding.UTF8.GetBytes(val ?? "");
            ms.WriteByte(tag);
            ms.WriteByte((byte)Math.Min(255, bytes.Length));
            ms.Write(bytes, 0, Math.Min(255, bytes.Length));
        }

        public int NextId()
        {
            Db.NextId++;
            return Db.NextId;
        }

        public void Save()
        {
            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            var json = js.Serialize(Db);
            var tmp = DbPath + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            if (File.Exists(DbPath)) File.Delete(DbPath);
            File.Move(tmp, DbPath);
        }

        private void LoadOrSeed()
        {
            if (File.Exists(DbPath))
            {
                try
                {
                    var js = new JavaScriptSerializer();
                    js.MaxJsonLength = int.MaxValue;
                    var text = File.ReadAllText(DbPath, Encoding.UTF8);
                    Db = js.Deserialize<ErpDatabase>(text);
                    if (Db != null) return;
                }
                catch { }
            }
            SeedInitialData();
            Save();
        }

        public void AddAudit(int? companyId, int? userId, string username, string action, string entityName, string entityId, object oldObj, object newObj)
        {
            var js = new JavaScriptSerializer();
            Db.AuditLogs.Insert(0, new AuditLog
            {
                AuditLogId = NextId(),
                CompanyId = companyId,
                UserId = userId,
                Username = username ?? "system",
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                OldValuesJson = oldObj != null ? js.Serialize(oldObj) : null,
                NewValuesJson = newObj != null ? js.Serialize(newObj) : null,
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
            if (Db.AuditLogs.Count > 500) Db.AuditLogs.RemoveRange(500, Db.AuditLogs.Count - 500);
        }

        private void SeedInitialData()
        {
            Db = new ErpDatabase();
            var today = DateTime.Today;

            Db.Currencies.Add(new Currency { CurrencyId = 1, CurrencyCode = "SAR", CurrencyNameAr = "ريال سعودي", CurrencyNameEn = "Saudi Riyal", ExchangeRate = 1.0m, IsBaseCurrency = true });
            Db.Currencies.Add(new Currency { CurrencyId = 2, CurrencyCode = "USD", CurrencyNameAr = "دولار أمريكي", CurrencyNameEn = "US Dollar", ExchangeRate = 3.75m, IsBaseCurrency = false });
            Db.Currencies.Add(new Currency { CurrencyId = 3, CurrencyCode = "AED", CurrencyNameAr = "درهم إماراتي", CurrencyNameEn = "UAE Dirham", ExchangeRate = 1.0211m, IsBaseCurrency = false });

            Db.Companies.Add(new Company
            {
                CompanyId = 1,
                CompanyCode = "ALN-RE",
                CompanyNameAr = "شركة النخبة لإدارة الأملاك والعقارات",
                CompanyNameEn = "Al-Nokhba Real Estate Management",
                CommercialNo = "1010456789",
                TaxNumber = "310123456700003",
                BaseCurrencyId = 1,
                Phone = "0114005000",
                Email = "info@alnokhba-erp.sa",
                Address = "طريق الملك فهد، الرياض"
            });

            Db.Branches.Add(new Branch { BranchId = 1, CompanyId = 1, BranchCode = "RUH-01", BranchNameAr = "فرع الرياض الرئيسي", BranchNameEn = "Riyadh Main Branch", ManagerName = "خالد العتيبي", Phone = "0114005001", Latitude = 24.713552, Longitude = 46.675296 });
            Db.Branches.Add(new Branch { BranchId = 2, CompanyId = 1, BranchCode = "JED-01", BranchNameAr = "فرع جدة", BranchNameEn = "Jeddah Branch", ManagerName = "سعيد الغامدي", Phone = "0126005002", Latitude = 21.485811, Longitude = 39.192505 });

            // Users (Demo password for all: 123456)
            string demoHash = HashPassword("123456");
            Db.Users.Add(new ErpUser { UserId = 1, CompanyId = 1, FullNameAr = "أحمد المنصور (المدير العام)", FullNameEn = "Ahmed Al-Mansour (Admin)", Username = "admin", Email = "admin@erp.sa", PasswordHash = demoHash, RoleCode = "Admin", BranchIds = new List<int> { 1, 2 }, PropertyIds = new List<int> { 1, 2 } });
            Db.Users.Add(new ErpUser { UserId = 2, CompanyId = 1, FullNameAr = "سارة الحربي (المحاسب)", FullNameEn = "Sara Al-Harbi (Accountant)", Username = "accountant", Email = "acc@erp.sa", PasswordHash = demoHash, RoleCode = "Accountant", BranchIds = new List<int> { 1, 2 }, PropertyIds = new List<int> { 1, 2 } });
            Db.Users.Add(new ErpUser { UserId = 3, CompanyId = 1, FullNameAr = "عمر السبيعي (مشغل)", FullNameEn = "Omar Al-Subaie (Operator)", Username = "operator", Email = "op@erp.sa", PasswordHash = demoHash, RoleCode = "Operator", BranchIds = new List<int> { 1 }, PropertyIds = new List<int> { 1, 2 } });
            Db.Users.Add(new ErpUser { UserId = 4, CompanyId = 1, FullNameAr = "فهد الدوسري (مدير عقار)", FullNameEn = "Fahad Al-Dosari (Property Manager)", Username = "pm", Email = "pm@erp.sa", PasswordHash = demoHash, RoleCode = "PropertyManager", BranchIds = new List<int> { 1 }, PropertyIds = new List<int> { 1 } });

            // Chart of Accounts
            Db.Accounts.Add(new Account { AccountId = 101, CompanyId = 1, AccountCode = "1101", AccountNameAr = "البنك الرئيسي - مصرف الراجحي", AccountNameEn = "Main Bank - Al Rajhi", AccountType = "Assets" });
            Db.Accounts.Add(new Account { AccountId = 102, CompanyId = 1, AccountCode = "1102", AccountNameAr = "الصندوق النقدي", AccountNameEn = "Cash Box", AccountType = "Assets" });
            Db.Accounts.Add(new Account { AccountId = 103, CompanyId = 1, AccountCode = "1201", AccountNameAr = "ذمم العملاء والمستأجرين", AccountNameEn = "Accounts Receivable", AccountType = "Assets" });
            Db.Accounts.Add(new Account { AccountId = 104, CompanyId = 1, AccountCode = "1205", AccountNameAr = "أوراق قبض برسم التحصيل (شيكات آجلة)", AccountNameEn = "Post-Dated Cheques Receivable", AccountType = "Assets" });
            Db.Accounts.Add(new Account { AccountId = 201, CompanyId = 1, AccountCode = "2101", AccountNameAr = "جاري مستحقات الملاك", AccountNameEn = "Owners Payable Account", AccountType = "Liabilities" });
            Db.Accounts.Add(new Account { AccountId = 202, CompanyId = 1, AccountCode = "2102", AccountNameAr = "تأمينات العملاء المستردة", AccountNameEn = "Refundable Security Deposits", AccountType = "Liabilities" });
            Db.Accounts.Add(new Account { AccountId = 203, CompanyId = 1, AccountCode = "2103", AccountNameAr = "أمانات حجوزات العملاء", AccountNameEn = "Reservation Deposits Liability", AccountType = "Liabilities" });
            Db.Accounts.Add(new Account { AccountId = 204, CompanyId = 1, AccountCode = "2104", AccountNameAr = "ضريبة القيمة المضافة المستحقة (15%)", AccountNameEn = "VAT Payable (15%)", AccountType = "Liabilities" });
            Db.Accounts.Add(new Account { AccountId = 205, CompanyId = 1, AccountCode = "2105", AccountNameAr = "ذمم الموردين والمقاولين", AccountNameEn = "Vendors Payable", AccountType = "Liabilities" });
            Db.Accounts.Add(new Account { AccountId = 206, CompanyId = 1, AccountCode = "2106", AccountNameAr = "إيرادات إيجار مؤجلة / مستلمة مقدماً", AccountNameEn = "Deferred Rental Revenue", AccountType = "Liabilities" });
            Db.Accounts.Add(new Account { AccountId = 401, CompanyId = 1, AccountCode = "4101", AccountNameAr = "إيرادات الإيجار (أملاك الشركة)", AccountNameEn = "Rental Revenue (Company Owned)", AccountType = "Revenue" });
            Db.Accounts.Add(new Account { AccountId = 402, CompanyId = 1, AccountCode = "4102", AccountNameAr = "إيرادات أتعاب إدارة الأملاك", AccountNameEn = "Property Management Fee Revenue", AccountType = "Revenue" });
            Db.Accounts.Add(new Account { AccountId = 501, CompanyId = 1, AccountCode = "5101", AccountNameAr = "مصروفات الصيانة والتشغيل", AccountNameEn = "Maintenance & Operating Expenses", AccountType = "Expenses" });

            Db.BankAccounts.Add(new BankAccount { BankAccountId = 1, CompanyId = 1, BranchId = 1, AccountCategory = "Bank", BankName = "مصرف الراجحي - الحساب التشغيلي", AccountNumber = "123000010006080991122", LedgerAccountId = 101, CurrentBalance = 185000m });
            Db.BankAccounts.Add(new BankAccount { BankAccountId = 2, CompanyId = 1, BranchId = 1, AccountCategory = "CashBox", BankName = "الصندوق الرئيسي - الرياض", AccountNumber = "CASH-RUH-01", LedgerAccountId = 102, CurrentBalance = 14500m });

            Db.CostCenters.Add(new CostCenter { CostCenterId = 1, CompanyId = 1, BranchId = 1, CostCenterCode = "CC-PROP-01", CostCenterNameAr = "مركز تكلفة برج الملقا السكني", CostCenterNameEn = "Al-Malqa Tower Cost Center" });
            Db.CostCenters.Add(new CostCenter { CostCenterId = 2, CompanyId = 1, BranchId = 1, CostCenterCode = "CC-PROP-02", CostCenterNameAr = "مركز تكلفة بلازا العليا التجاري", CostCenterNameEn = "Olaya Plaza Cost Center" });

            Db.FiscalPeriods.Add(new FiscalPeriod { FiscalPeriodId = 1, CompanyId = 1, FiscalYear = 2026, PeriodName = "2026-12", StartDate = "2026-12-01", EndDate = "2026-12-31", IsClosed = false });

            // Owners (M:N shared ownership + Portal)
            Db.Owners.Add(new Owner
            {
                OwnerId = 1, CompanyId = 1, OwnerCode = "OWN-001", OwnerType = "Individual",
                FullNameAr = "عبدالله بن عبدالعزيز الراجحي", FullNameEn = "Abdullah Al-Rajhi",
                IdOrRegEncrypted = EncryptPii("1029384756"), IdOrRegMasked = MaskValue("1029384756"),
                TaxNumber = "300112233400003", Mobile = "0501234567", Email = "abdullah@owners.sa",
                BankName = "البنك الأهلي السعودي", IBANEncrypted = EncryptPii("SA0380000000608010167519"), IBANMasked = MaskValue("SA0380000000608010167519"),
                ManagementFeeType = "Percentage", ManagementFeeValue = 10m, CreatedAt = today.AddMonths(-6).ToString("yyyy-MM-dd")
            });
            Db.Owners.Add(new Owner
            {
                OwnerId = 2, CompanyId = 1, OwnerCode = "OWN-002", OwnerType = "Partnership",
                FullNameAr = "ورثة محمد بن صالح القحطاني", FullNameEn = "Mohammed Al-Qahtani Heirs",
                IdOrRegEncrypted = EncryptPii("7001928374"), IdOrRegMasked = MaskValue("7001928374"),
                Mobile = "0559876543", Email = "heirs@owners.sa",
                BankName = "بنك الإنماء", IBANEncrypted = EncryptPii("SA5505000068200123456789"), IBANMasked = MaskValue("SA5505000068200123456789"),
                ManagementFeeType = "Percentage", ManagementFeeValue = 10m, CreatedAt = today.AddMonths(-6).ToString("yyyy-MM-dd")
            });

            // Properties
            Db.Properties.Add(new Property
            {
                PropertyId = 1, CompanyId = 1, BranchId = 1, PropertyCode = "PROP-001",
                PropertyNameAr = "برج الملقا السكني (ملكية مشتركة)", PropertyNameEn = "Al-Malqa Residential Tower (Shared)",
                OwnershipMode = "Managed", PropertyType = "Building", PropertyActivity = "Residential",
                Country = "السعودية", Region = "الرياض", City = "الرياض", District = "الملقا",
                Address = "شارع أنس بن مالك", DeedNumber = "310118004521",
                Latitude = 24.801234, Longitude = 46.612345,
                GoogleMapUrl = "https://maps.google.com/?q=24.801234,46.612345",
                CostCenterId = 1
            });
            Db.Properties.Add(new Property
            {
                PropertyId = 2, CompanyId = 1, BranchId = 1, PropertyCode = "PROP-002",
                PropertyNameAr = "أجنحة العليا المخدومة (مملوك للشركة)", PropertyNameEn = "Olaya Serviced Suites (Company Owned)",
                OwnershipMode = "CompanyOwned", PropertyType = "Complex", PropertyActivity = "Mixed",
                Country = "السعودية", Region = "الرياض", City = "الرياض", District = "العليا",
                Address = "طريق التحلية", DeedNumber = "310118009911",
                Latitude = 24.697542, Longitude = 46.685120,
                GoogleMapUrl = "https://maps.google.com/?q=24.697542,46.685120",
                CostCenterId = 2
            });

            // Shared Ownership 60% / 40% on Property 1
            Db.PropertyOwners.Add(new PropertyOwner { PropertyOwnerId = 1, CompanyId = 1, PropertyId = 1, OwnerId = 1, OwnershipPercentage = 60m, IsPrimaryContact = true });
            Db.PropertyOwners.Add(new PropertyOwner { PropertyOwnerId = 2, CompanyId = 1, PropertyId = 1, OwnerId = 2, OwnershipPercentage = 40m, IsPrimaryContact = false });

            // Units
            Db.Units.Add(new Unit { UnitId = 1, CompanyId = 1, PropertyId = 1, UnitCode = "M-101", UnitNumber = "101", FloorNo = "1", UnitCategory = "شقة 3 غرف", Area = 145, Bedrooms = 3, Bathrooms = 2, ParkingCount = 1, ElectricityMeterNo = "ELEC-10199", WaterMeterNo = "WTR-10199", DailyRate = 450, WeeklyRate = 2800, MonthlyRent = 6500, AnnualRent = 68000, DefaultDeposit = 3000, UnitStatus = "Occupied" });
            Db.Units.Add(new Unit { UnitId = 2, CompanyId = 1, PropertyId = 1, UnitCode = "M-102", UnitNumber = "102", FloorNo = "1", UnitCategory = "شقة غرفتين", Area = 110, Bedrooms = 2, Bathrooms = 2, ParkingCount = 1, ElectricityMeterNo = "ELEC-10299", WaterMeterNo = "WTR-10299", DailyRate = 350, WeeklyRate = 2100, MonthlyRent = 5000, AnnualRent = 54000, DefaultDeposit = 2500, UnitStatus = "Occupied" });
            Db.Units.Add(new Unit { UnitId = 3, CompanyId = 1, PropertyId = 1, UnitCode = "M-201", UnitNumber = "201", FloorNo = "2", UnitCategory = "استوديو تنفيذي", Area = 65, Bedrooms = 1, Bathrooms = 1, ParkingCount = 1, ElectricityMeterNo = "ELEC-20199", WaterMeterNo = "WTR-20199", DailyRate = 280, WeeklyRate = 1700, MonthlyRent = 3800, AnnualRent = 40000, DefaultDeposit = 2000, UnitStatus = "Vacant" });
            Db.Units.Add(new Unit { UnitId = 4, CompanyId = 1, PropertyId = 2, UnitCode = "O-301", UnitNumber = "301", FloorNo = "3", UnitCategory = "جناح فندقي", Area = 85, Bedrooms = 1, Bathrooms = 2, ParkingCount = 1, ElectricityMeterNo = "ELEC-30155", WaterMeterNo = "WTR-30155", DailyRate = 600, WeeklyRate = 3900, MonthlyRent = 9500, AnnualRent = 96000, DefaultDeposit = 3000, UnitStatus = "Occupied" });
            Db.Units.Add(new Unit { UnitId = 5, CompanyId = 1, PropertyId = 2, UnitCode = "O-302", UnitNumber = "302", FloorNo = "3", UnitCategory = "مكتب إداري", Area = 120, Bedrooms = 0, Bathrooms = 1, ParkingCount = 2, ElectricityMeterNo = "ELEC-30255", WaterMeterNo = "WTR-30255", DailyRate = 500, WeeklyRate = 3200, MonthlyRent = 8000, AnnualRent = 88000, DefaultDeposit = 5000, UnitStatus = "Maintenance" });

            // Seasonal Pricing Rule
            Db.SeasonalPricingRules.Add(new SeasonalPricingRule
            {
                RuleId = 1, CompanyId = 1, PropertyId = 2, RuleNameAr = "موسم شتاء الرياض", RuleNameEn = "Riyadh Winter Season",
                StartDate = today.ToString("yyyy-MM-dd"), EndDate = today.AddDays(45).ToString("yyyy-MM-dd"),
                PercentageAdjustment = 20m, Priority = 1, IsActive = true
            });

            // Loyalty Rules
            Db.LoyaltyRules.Add(new LoyaltyRule { LoyaltyRuleId = 1, CompanyId = 1, TierCode = "Standard", TierNameAr = "عادي", TierNameEn = "Standard", MinCompletedVisits = 0, DiscountPercent = 0m });
            Db.LoyaltyRules.Add(new LoyaltyRule { LoyaltyRuleId = 2, CompanyId = 1, TierCode = "Silver", TierNameAr = "فضي", TierNameEn = "Silver", MinCompletedVisits = 2, DiscountPercent = 5m });
            Db.LoyaltyRules.Add(new LoyaltyRule { LoyaltyRuleId = 3, CompanyId = 1, TierCode = "Gold", TierNameAr = "ذهبي", TierNameEn = "Gold", MinCompletedVisits = 5, DiscountPercent = 10m });

            // Customers
            Db.Customers.Add(new Customer
            {
                CustomerId = 1, CompanyId = 1, CustomerCode = "CUS-001",
                FullNameAr = "فيصل بن ناصر الشمري", FullNameEn = "Faisal Al-Shammari",
                NationalIdEncrypted = EncryptPii("1088776655"), NationalIdMasked = MaskValue("1088776655"),
                IdExpiryDate = today.AddDays(18).ToString("yyyy-MM-dd"), // Expiring soon for alerts!
                Nationality = "السعودية", Mobile = "0541112233", WhatsApp = "966541112233",
                Email = "faisal@client.sa", LoyaltyTier = "Gold"
            });
            Db.Customers.Add(new Customer
            {
                CustomerId = 2, CompanyId = 1, CustomerCode = "CUS-002",
                FullNameAr = "شركة آفاق التقنية المحدودة", FullNameEn = "Afaq Tech Co.",
                NationalIdEncrypted = EncryptPii("7009988771"), NationalIdMasked = MaskValue("7009988771"),
                IdExpiryDate = today.AddYears(2).ToString("yyyy-MM-dd"),
                Nationality = "السعودية", Mobile = "0562223344", WhatsApp = "966562223344",
                Email = "contracts@afaq.sa", LoyaltyTier = "Silver"
            });
            Db.Customers.Add(new Customer
            {
                CustomerId = 3, CompanyId = 1, CustomerCode = "CUS-003",
                FullNameAr = "رامي يوسف خليل", FullNameEn = "Rami Youssef",
                NationalIdEncrypted = EncryptPii("2099881122"), NationalIdMasked = MaskValue("2099881122"),
                IdExpiryDate = today.AddYears(1).ToString("yyyy-MM-dd"),
                Nationality = "الأردن", Mobile = "0593334455", WhatsApp = "966593334455",
                LoyaltyTier = "Standard", IsBlacklisted = false
            });

            Db.CustomerNotes.Add(new CustomerInternalNote { NoteId = 1, CompanyId = 1, CustomerId = 1, CreatedByUserId = 1, CreatedByName = "admin", Severity = "Info", NoteText = "عميل ذهبي ملتزم بالسداد المبكر دائماً.", CreatedAt = today.AddDays(-20).ToString("yyyy-MM-dd") });

            // Portal Accounts (Owner & Tenant)
            Db.PortalAccounts.Add(new PortalAccount { PortalAccountId = 1, CompanyId = 1, PortalUserType = "Owner", OwnerId = 1, Username = "owner1", PasswordHash = demoHash, FullNameAr = "عبدالله الراجحي (بوابة المالك)", FullNameEn = "Abdullah Al-Rajhi (Owner Portal)" });
            Db.PortalAccounts.Add(new PortalAccount { PortalAccountId = 2, CompanyId = 1, PortalUserType = "Customer", CustomerId = 1, Username = "tenant1", PasswordHash = demoHash, FullNameAr = "فيصل الشمري (بوابة المستأجر)", FullNameEn = "Faisal Al-Shammari (Tenant Portal)" });

            // Vendors
            Db.Vendors.Add(new Vendor { VendorId = 1, CompanyId = 1, VendorCode = "VND-01", VendorNameAr = "مؤسسة روائع التكييف والصيانة", VendorNameEn = "Rawae HVAC & Maintenance", Specialty = "تكييف وكهرباء", Mobile = "0508887766", TaxNumber = "300556677800003" });
            Db.Vendors.Add(new Vendor { VendorId = 2, CompanyId = 1, VendorCode = "VND-02", VendorNameAr = "شركة السباكة الحديثة", VendorNameEn = "Modern Plumbing Co.", Specialty = "سباكة", Mobile = "0554443322", TaxNumber = "300998811200003" });

            // Holidays
            Db.OfficialHolidays.Add(new OfficialHoliday { HolidayId = 1, HolidayDate = today.AddDays(4).ToString("yyyy-MM-dd"), TitleAr = "إجازة رسمية مجدولة", TitleEn = "Scheduled Official Holiday" });

            // Contracts:
            // Contract 1: Expiring in 4 working days -> triggers Escalation Alert!
            Db.Contracts.Add(new Contract
            {
                ContractId = 1, CompanyId = 1, BranchId = 1, ContractNo = "CNT-2026-001",
                CustomerId = 1, UnitId = 1, EjarContractNo = "EJAR-99881122", EjarStatus = "Active", EjarNetworkFee = 125m,
                RentalType = "Monthly", PaymentCycle = "Monthly",
                StartDate = today.AddDays(-25).ToString("yyyy-MM-dd"),
                EndDate = today.AddDays(5).ToString("yyyy-MM-dd"),
                DurationDays = 30, SubtotalAmount = 6500m, DiscountAmount = 650m, VatRate = 15m, VatAmount = 877.50m,
                ContractAmount = 6727.50m, DepositAmount = 3000m, ContractStatus = "Active", CreatedAt = today.AddDays(-25).ToString("yyyy-MM-dd")
            });
            // Contract 2: Expiring in ~12 calendar days (~10 working days) -> triggers 10-day Alert!
            Db.Contracts.Add(new Contract
            {
                ContractId = 2, CompanyId = 1, BranchId = 1, ContractNo = "CNT-2026-002",
                CustomerId = 2, UnitId = 2, EjarContractNo = "EJAR-99881155", EjarStatus = "Active", EjarNetworkFee = 125m,
                RentalType = "Monthly", PaymentCycle = "Monthly",
                StartDate = today.AddDays(-17).ToString("yyyy-MM-dd"),
                EndDate = today.AddDays(13).ToString("yyyy-MM-dd"),
                DurationDays = 30, SubtotalAmount = 5000m, DiscountAmount = 250m, VatRate = 15m, VatAmount = 712.50m,
                ContractAmount = 5462.50m, DepositAmount = 2500m, ContractStatus = "Active", CreatedAt = today.AddDays(-17).ToString("yyyy-MM-dd")
            });
            // Contract 3: Annual CompanyOwned with Deferred Revenue!
            Db.Contracts.Add(new Contract
            {
                ContractId = 3, CompanyId = 1, BranchId = 1, ContractNo = "CNT-2026-003",
                CustomerId = 2, UnitId = 4, EjarContractNo = "EJAR-99882200", EjarStatus = "Active", EjarNetworkFee = 250m,
                RentalType = "Annual", PaymentCycle = "Annual",
                StartDate = today.AddDays(-5).ToString("yyyy-MM-dd"),
                EndDate = today.AddDays(360).ToString("yyyy-MM-dd"),
                DurationDays = 365, SubtotalAmount = 96000m, DiscountAmount = 0m, VatRate = 15m, VatAmount = 14400m,
                ContractAmount = 110400m, DepositAmount = 3000m, ContractStatus = "Active", CreatedAt = today.AddDays(-5).ToString("yyyy-MM-dd")
            });

            // Condition Reports
            Db.ConditionReports.Add(new UnitConditionReport { ReportId = 1, CompanyId = 1, ContractId = 1, UnitId = 1, ReportType = "CheckIn", ReportDate = today.AddDays(-25).ToString("yyyy-MM-dd HH:mm"), ElectricityReading = 12450m, WaterReading = 410m, OverallCondition = "Excellent", Notes = "استلام نظيف وكامل الأثاث", SignedByName = "فيصل الشمري", InspectedByUserId = 4 });

            // Security Deposits
            Db.SecurityDeposits.Add(new SecurityDeposit { DepositId = 1, CompanyId = 1, ContractId = 1, CustomerId = 1, DepositAmount = 3000m, ReceivedDate = today.AddDays(-25).ToString("yyyy-MM-dd"), SettlementStatus = "Held" });
            Db.SecurityDeposits.Add(new SecurityDeposit { DepositId = 2, CompanyId = 1, ContractId = 2, CustomerId = 2, DepositAmount = 2500m, ReceivedDate = today.AddDays(-17).ToString("yyyy-MM-dd"), SettlementStatus = "Held" });

            // Invoices with ZATCA Phase 2
            string inv1Date = today.AddDays(-25).ToString("yyyy-MM-ddTHH:mm:ssZ");
            string inv1Hash = ComputeSha256(Encoding.UTF8.GetBytes("INV-2026-0001|" + Db.LastInvoiceHash));
            Db.Invoices.Add(new Invoice
            {
                InvoiceId = 1, CompanyId = 1, BranchId = 1, ContractId = 1, CustomerId = 1,
                InvoiceNo = "INV-2026-0001", InvoiceType = "StandardTax", InvoiceUUID = Guid.NewGuid().ToString(),
                InvoiceCounterValue = 101, PreviousInvoiceHash = Db.LastInvoiceHash, InvoiceHash = inv1Hash, ZatcaStatus = "Cleared",
                InvoiceDate = today.AddDays(-25).ToString("yyyy-MM-dd"), DueDate = today.AddDays(-25).ToString("yyyy-MM-dd"),
                Amount = 5850m, TaxAmount = 877.50m, TotalAmount = 6727.50m, PaidAmount = 6727.50m, Status = "Paid",
                QRCodeData = BuildZatcaQrTlv("شركة النخبة", "310123456700003", inv1Date, "6727.50", "877.50"),
                Lines = new List<InvoiceLine> { new InvoiceLine { InvoiceLineId = 1, LineType = "Rent", Description = "إيجار شهري وحدة 101", Quantity = 1, UnitPrice = 5850m, TaxRate = 15m, TaxAmount = 877.50m, LineTotal = 6727.50m } }
            });
            Db.LastInvoiceHash = inv1Hash;
            Db.InvoiceIcvCounter = 102;

            string inv2Date = today.AddDays(-17).ToString("yyyy-MM-ddTHH:mm:ssZ");
            string inv2Hash = ComputeSha256(Encoding.UTF8.GetBytes("INV-2026-0002|" + Db.LastInvoiceHash));
            Db.Invoices.Add(new Invoice
            {
                InvoiceId = 2, CompanyId = 1, BranchId = 1, ContractId = 2, CustomerId = 2,
                InvoiceNo = "INV-2026-0002", InvoiceType = "StandardTax", InvoiceUUID = Guid.NewGuid().ToString(),
                InvoiceCounterValue = 102, PreviousInvoiceHash = Db.LastInvoiceHash, InvoiceHash = inv2Hash, ZatcaStatus = "Cleared",
                InvoiceDate = today.AddDays(-17).ToString("yyyy-MM-dd"), DueDate = today.AddDays(-10).ToString("yyyy-MM-dd"),
                Amount = 4750m, TaxAmount = 712.50m, TotalAmount = 5462.50m, PaidAmount = 3000m, Status = "PartiallyPaid",
                QRCodeData = BuildZatcaQrTlv("شركة النخبة", "310123456700003", inv2Date, "5462.50", "712.50"),
                Lines = new List<InvoiceLine> { new InvoiceLine { InvoiceLineId = 2, LineType = "Rent", Description = "إيجار شهري وحدة 102", Quantity = 1, UnitPrice = 4750m, TaxRate = 15m, TaxAmount = 712.50m, LineTotal = 5462.50m } }
            });
            Db.LastInvoiceHash = inv2Hash;

            // Payments & Allocations
            Db.Payments.Add(new Payment { PaymentId = 1, CompanyId = 1, BranchId = 1, ContractId = 1, VoucherNo = "RV-2026-0001", PaymentType = "Rent", PaymentDate = today.AddDays(-25).ToString("yyyy-MM-dd"), Amount = 6727.50m, PaymentMethod = "BankTransfer", BankAccountId = 1, ReferenceNo = "TRN-881122" });
            Db.PaymentAllocations.Add(new PaymentAllocation { AllocationId = 1, CompanyId = 1, PaymentId = 1, InvoiceId = 1, AllocatedAmount = 6727.50m });

            Db.Payments.Add(new Payment { PaymentId = 2, CompanyId = 1, BranchId = 1, ContractId = 2, VoucherNo = "RV-2026-0002", PaymentType = "Rent", PaymentDate = today.AddDays(-15).ToString("yyyy-MM-dd"), Amount = 3000m, PaymentMethod = "MadaCard", BankAccountId = 1, ReferenceNo = "MADA-9922" });
            Db.PaymentAllocations.Add(new PaymentAllocation { AllocationId = 2, CompanyId = 1, PaymentId = 2, InvoiceId = 2, AllocatedAmount = 3000m });

            // Deferred Revenue sample for Contract 3
            for (int m = 0; m < 3; m++)
            {
                Db.DeferredRevenues.Add(new DeferredRevenueSchedule
                {
                    DeferredScheduleId = m + 1, CompanyId = 1, ContractId = 3, InvoiceId = 2,
                    RecognitionMonth = today.AddMonths(m).ToString("yyyy-MM-01"),
                    RecognizedAmount = 8000m, Status = (m == 0 ? "Recognized" : "Scheduled")
                });
            }

            // Post-dated Cheque sample
            Db.PostDatedCheques.Add(new PostDatedCheque
            {
                ChequeId = 1, CompanyId = 1, BranchId = 1, Direction = "Receivable", ContractId = 2,
                ChequeNo = "CHQ-445511", BankName = "بنك الرياض", IssueDate = today.AddDays(-15).ToString("yyyy-MM-dd"),
                MaturityDate = today.AddDays(10).ToString("yyyy-MM-dd"), Amount = 2462.50m, Status = "Received"
            });

            // Maintenance & Expense sample
            Db.MaintenanceRequests.Add(new MaintenanceRequest
            {
                RequestId = 1, CompanyId = 1, BranchId = 1, RequestNo = "MNT-2026-001",
                PropertyId = 2, UnitId = 5, RequestSource = "PropertyManager", RequestType = "تكييف مركزي",
                Priority = "High", Description = "تنظيف وشحن فريون وحدة 302", RequestDate = today.AddDays(-3).ToString("yyyy-MM-dd"),
                ExpectedCompletionDate = today.AddDays(1).ToString("yyyy-MM-dd"), Status = "InProgress",
                VendorId = 1, WorkOrderNo = "WO-2026-101", QuotedAmount = 1150m, ActualCost = 0m, ChargeTo = "Company"
            });

            Db.Expenses.Add(new Expense
            {
                ExpenseId = 1, CompanyId = 1, BranchId = 1, PropertyId = 1, VendorId = 2,
                CategoryNameAr = "صيانة سباكة", CategoryNameEn = "Plumbing Maintenance",
                BorneBy = "Owner", ExpenseDate = today.AddDays(-8).ToString("yyyy-MM-dd"),
                DueDate = today.AddDays(7).ToString("yyyy-MM-dd"),
                Amount = 1000m, TaxAmount = 150m, TotalAmount = 1150m, PaidAmount = 500m, PaymentStatus = "PartiallyPaid", ReferenceNumber = "VND-INV-77"
            });

            // Initial GL Entries
            Db.JournalEntries.Add(new JournalEntry
            {
                JournalId = 1, CompanyId = 1, BranchId = 1, FiscalPeriodId = 1,
                JournalNo = "JV-2026-0001", JournalDate = today.AddDays(-25).ToString("yyyy-MM-dd"),
                Description = "إثبات فاتورة إيجار وحدة 101 (عقار مُدار لمالك)", ReferenceType = "Invoice", ReferenceId = 1, Posted = true,
                Details = new List<JournalDetail>
                {
                    new JournalDetail { JournalDetailId = 1, AccountId = 103, CostCenterId = 1, CurrencyId = 1, ExchangeRate = 1, ForeignDebit = 6727.50m, Debit = 6727.50m, Notes = "ذمم العميل - فاتورة INV-2026-0001" },
                    new JournalDetail { JournalDetailId = 2, AccountId = 201, CostCenterId = 1, CurrencyId = 1, ExchangeRate = 1, ForeignCredit = 5850m, Credit = 5850m, Notes = "مستحقات ملاك برج الملقا (60%/40%)" },
                    new JournalDetail { JournalDetailId = 3, AccountId = 204, CostCenterId = 1, CurrencyId = 1, ExchangeRate = 1, ForeignCredit = 877.50m, Credit = 877.50m, Notes = "ضريبة القيمة المضافة 15%" }
                }
            });

            // Backup Schedules
            Db.BackupSchedules.Add(new BackupSchedule { ScheduleId = 1, ScheduleName = "النسخ الكامل اليومي (3-2-1)", BackupType = "Full", CronExpression = "0 2 * * *", LocalStoragePath = BackupDir, CloudStorageTarget = "s3://erp-backups-worm/full", IsEncrypted = true, RetentionDays = 30, IsActive = true });
            Db.BackupSchedules.Add(new BackupSchedule { ScheduleId = 2, ScheduleName = "النسخ التفاضلي كل 6 ساعات", BackupType = "Differential", CronExpression = "0 */6 * * *", LocalStoragePath = BackupDir, CloudStorageTarget = "s3://erp-backups-worm/diff", IsEncrypted = true, RetentionDays = 7, IsActive = true });
        }

        public BackupLog CreateRealBackup(string backupType, int? scheduleId, int? userId)
        {
            var now = DateTime.Now;
            string stamp = now.ToString("yyyyMMdd_HHmmss");
            string fileName = "RealEstateERP_" + backupType + "_" + stamp + ".zip";
            string fullPath = Path.Combine(BackupDir, fileName);

            Save();
            if (File.Exists(fullPath)) File.Delete(fullPath);

            using (var fs = new FileStream(fullPath, FileMode.Create))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                zip.CreateEntryFromFile(DbPath, "erp_database.json", CompressionLevel.Optimal);
                var metaEntry = zip.CreateEntry("backup_manifest.json");
                using (var sw = new StreamWriter(metaEntry.Open(), Encoding.UTF8))
                {
                    sw.Write("{\"system\":\"RealEstateERP V3.0\",\"backupType\":\"" + backupType + "\",\"createdAt\":\"" + now.ToString("o") + "\",\"encrypted\":\"AES-256-Ready\"}");
                }
            }

            var bytes = File.ReadAllBytes(fullPath);
            string hash = ComputeSha256(bytes);
            decimal sizeMb = Math.Round((decimal)bytes.Length / (1024m * 1024m), 4);

            var log = new BackupLog
            {
                BackupLogId = NextId(),
                ScheduleId = scheduleId,
                BackupType = backupType,
                StartedAt = now.ToString("yyyy-MM-dd HH:mm:ss"),
                CompletedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                FilePath = fullPath,
                FileName = fileName,
                FileSizeMB = sizeMb,
                ChecksumSHA256 = hash,
                IsVerifiedRestore = false,
                Status = "Success",
                TriggeredByUserId = userId
            };
            Db.BackupLogs.Insert(0, log);
            AddAudit(1, userId, "admin", "Backup", "BackupLogs", log.BackupLogId.ToString(), null, new { fileName = fileName, sha256 = hash });
            Save();
            return log;
        }
    }
}
