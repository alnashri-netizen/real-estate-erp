/* ============================================================================
   Real Estate & Property Management ERP — Initial Seed Script (V3.0)
   ============================================================================ */
SET NOCOUNT ON;

INSERT INTO dbo.Currencies (CurrencyCode, CurrencyNameAr, CurrencyNameEn, ExchangeRate, IsBaseCurrency)
VALUES ('SAR', N'ريال سعودي', 'Saudi Riyal', 1.000000, 1),
       ('USD', N'دولار أمريكي', 'US Dollar', 3.750000, 0),
       ('AED', N'درهم إماراتي', 'UAE Dirham', 1.021100, 0);

INSERT INTO dbo.Languages (LanguageCode, NameAr, NameEn, DirectionCode, IsEnabled)
VALUES ('ar', N'العربية', 'Arabic', 'rtl', 1),
       ('en', N'الإنجليزية', 'English', 'ltr', 1);

INSERT INTO dbo.Companies (CompanyCode, CompanyNameAr, CompanyNameEn, CommercialNo, TaxNumber, BaseCurrencyId, Phone, Email)
VALUES ('ALN-RE', N'شركة النخبة لإدارة الأملاك والعقارات', 'Al-Nokhba Real Estate Management Co.', '1010456789', '310123456700003', 1, '0114005000', 'info@alnokhba-erp.sa');

INSERT INTO dbo.Branches (CompanyId, BranchCode, BranchNameAr, BranchNameEn, ManagerName, Phone, Latitude, Longitude)
VALUES (1, 'RUH-01', N'فرع الرياض الرئيسي', 'Riyadh Main Branch', N'خالد العتيبي', '0114005001', 24.7135520, 46.6752960),
       (1, 'JED-01', N'فرع جدة', 'Jeddah Branch', N'سعيد الغامدي', '0126005002', 21.4858110, 39.1925050);

INSERT INTO dbo.Roles (RoleCode, RoleNameAr, RoleNameEn, Description, IsSystemRole)
VALUES ('Admin', N'المدير العام', 'System Administrator', N'صلاحيات كاملة للنظام والنسخ الاحتياطي', 1),
       ('Accountant', N'المحاسب المالي', 'Accountant', N'القيود والمطابقة البنكية والفواتير الضريبية', 1),
       ('Operator', N'مشغل البرنامج', 'Operator', N'العقود والحجوزات والتحصيل والصيانة', 1),
       ('PropertyManager', N'مدير العقار', 'Property Manager', N'عقاراته المسندة وفحص الدخول والخروج', 1);

INSERT INTO dbo.SystemSettings (CompanyId, SettingKey, SettingValue, Description)
VALUES (1, 'WEEKEND_DAYS', 'Fri,Sat', N'أيام عطلة نهاية الأسبوع'),
       (1, 'PRE_ALERT_WORKING_DAYS', '10', N'تنبيه استباقي قبل انتهاء العقد بأيام العمل'),
       (1, 'ESCALATION_WORKING_DAYS', '5', N'التصعيد اليومي في آخر أيام العمل'),
       (1, 'HOLD_EXPIRY_HOURS', '48', N'مدة صلاحية الحجز المبدئي بالساعات');

INSERT INTO dbo.BackupSchedules (ScheduleName, BackupType, CronExpression, LocalStoragePath, CloudStorageTarget, IsEncrypted, RetentionDays, IsActive)
VALUES (N'النسخ الكامل اليومي', 'Full', '0 2 * * *', 'C:\Backups\RealEstateERP\Full', 's3://erp-backups-worm/full', 1, 30, 1),
       (N'النسخ التفاضلي كل 6 ساعات', 'Differential', '0 */6 * * *', 'C:\Backups\RealEstateERP\Diff', 's3://erp-backups-worm/diff', 1, 7, 1),
       (N'نسخ سجل المعاملات كل 15 دقيقة', 'TransactionLog', '*/15 * * * *', 'C:\Backups\RealEstateERP\Logs', 's3://erp-backups-worm/logs', 1, 2, 1);
GO
