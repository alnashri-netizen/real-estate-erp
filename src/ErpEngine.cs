using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace RealEstateErp
{
    public class SessionInfo
    {
        public string Token;
        public bool IsPortal;
        public int UserId;
        public int CompanyId;
        public string Username;
        public string FullNameAr;
        public string FullNameEn;
        public string RoleCode;
        public int? PortalOwnerId;
        public int? PortalCustomerId;
        public List<int> BranchIds = new List<int>();
        public List<int> PropertyIds = new List<int>();
        public string LanguageCode = "ar";
        public string DirectionCode = "rtl";
    }

    public class ErpEngine
    {
        private readonly DataStore _store;
        private readonly Dictionary<string, SessionInfo> _sessions = new Dictionary<string, SessionInfo>();

        public ErpEngine(DataStore store)
        {
            _store = store;
            // Run daily alerts evaluation on startup
            lock (_store.SyncRoot)
            {
                EvaluateWorkingDayAlertsInternal();
                _store.Save();
            }
        }

        private static string GetStr(Dictionary<string, object> d, string k, string defVal = "")
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return Convert.ToString(v).Trim();
            return defVal;
        }

        private static int GetInt(Dictionary<string, object> d, string k, int defVal = 0)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
            {
                int res;
                if (int.TryParse(Convert.ToString(v), out res)) return res;
            }
            return defVal;
        }

        private static decimal GetDec(Dictionary<string, object> d, string k, decimal defVal = 0m)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
            {
                decimal res;
                if (decimal.TryParse(Convert.ToString(v), NumberStyles.Any, CultureInfo.InvariantCulture, out res)) return res;
            }
            return defVal;
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool defVal = false)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
            {
                if (v is bool) return (bool)v;
                bool res;
                if (bool.TryParse(Convert.ToString(v), out res)) return res;
            }
            return defVal;
        }

        private SessionInfo GetSession(HttpRequestContext req)
        {
            string auth;
            if (req.Headers.TryGetValue("Authorization", out auth) && !string.IsNullOrEmpty(auth))
            {
                string tok = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth.Substring(7).Trim() : auth.Trim();
                SessionInfo s;
                lock (_sessions)
                {
                    if (_sessions.TryGetValue(tok, out s)) return s;
                }
            }
            string qTok;
            if (req.Query.TryGetValue("token", out qTok) && !string.IsNullOrEmpty(qTok))
            {
                SessionInfo s;
                lock (_sessions)
                {
                    if (_sessions.TryGetValue(qTok, out s)) return s;
                }
            }
            return null;
        }

        private static bool RequireRoles(SessionInfo s, params string[] allowed)
        {
            if (s == null) return false;
            foreach (var r in allowed)
            {
                if (string.Equals(s.RoleCode, r, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public HttpResponseData HandleRequest(HttpRequestContext req)
        {
            string p = req.Path.ToLowerInvariant();
            string m = req.Method;

            if (p == "/api/health" && m == "GET")
            {
                return SimpleHttpServer.JsonResponse(200, new { ok = true, system = "RealEstateERP V3.0", tables = 63, time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") });
            }

            if (p == "/api/auth/login" && m == "POST") return HandleLogin(req);
            if (p == "/api/auth/portal-login" && m == "POST") return HandlePortalLogin(req);

            var session = GetSession(req);
            if (session == null) return SimpleHttpServer.JsonResponse(401, new { ok = false, error = "Unauthorized — يرجى تسجيل الدخول أولاً" });

            if (p == "/api/auth/me" && m == "GET") return SimpleHttpServer.JsonResponse(200, new { ok = true, user = session });
            if (p == "/api/preferences" && m == "POST") return HandleUpdatePreferences(req, session);

            // Portal Endpoint
            if (p == "/api/portal/summary" && m == "GET") return HandlePortalSummary(session);

            // ERP Internal endpoints reject Portal users
            if (session.IsPortal && !p.StartsWith("/api/maintenance") && !p.StartsWith("/api/auth"))
            {
                return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "Forbidden for portal accounts" });
            }

            if (p == "/api/dashboard" && m == "GET") return HandleDashboard(session);
            if (p == "/api/alerts/run" && m == "POST") return HandleRunAlerts(session);
            if (p == "/api/alerts/read" && m == "POST") return HandleMarkAlertRead(req, session);

            // Owners & PropertyOwners
            if (p == "/api/owners" && m == "GET") return HandleGetOwners(session);
            if (p == "/api/owners" && m == "POST") return HandleCreateOwner(req, session);
            if (p == "/api/property-owners" && m == "POST") return HandleAssignPropertyOwner(req, session);

            // Properties & Units
            if (p == "/api/properties" && m == "GET") return HandleGetProperties(session);
            if (p == "/api/properties" && m == "POST") return HandleCreateProperty(req, session);
            if (p == "/api/units" && m == "GET") return HandleGetUnits(session);
            if (p == "/api/units" && m == "POST") return HandleCreateUnit(req, session);
            if (p == "/api/seasonal-pricing" && m == "GET") return HandleGetSeasonalPricing(session);
            if (p == "/api/seasonal-pricing" && m == "POST") return HandleCreateSeasonalPricing(req, session);
            if (p == "/api/utility-readings" && m == "GET") return HandleGetUtilityReadings(session);
            if (p == "/api/utility-readings" && m == "POST") return HandleCreateUtilityReading(req, session);

            // Customers & Notes
            if (p == "/api/customers" && m == "GET") return HandleGetCustomers(session);
            if (p == "/api/customers" && m == "POST") return HandleCreateCustomer(req, session);
            if (p == "/api/customers/blacklist" && m == "POST") return HandleToggleBlacklist(req, session);
            if (p == "/api/customers/notes" && m == "POST") return HandleAddCustomerNote(req, session);

            // Reservations & Contracts
            if (p == "/api/reservations" && m == "GET") return HandleGetReservations(session);
            if (p == "/api/reservations" && m == "POST") return HandleCreateReservation(req, session);
            if (p == "/api/reservations/convert" && m == "POST") return HandleConvertReservation(req, session);
            if (p == "/api/contracts" && m == "GET") return HandleGetContracts(session);
            if (p == "/api/contracts" && m == "POST") return HandleCreateContract(req, session);
            if (p == "/api/contracts/renew" && m == "POST") return HandleRenewContract(req, session);
            if (p == "/api/contracts/close" && m == "POST") return HandleCloseContract(req, session);

            // Invoices, CreditNotes, Payments, Deposits, PDC
            if (p == "/api/invoices" && m == "GET") return HandleGetInvoices(session);
            if (p == "/api/credit-notes" && m == "GET") return HandleGetCreditNotes(session);
            if (p == "/api/credit-notes" && m == "POST") return HandleCreateCreditNote(req, session);
            if (p == "/api/payments" && m == "GET") return HandleGetPayments(session);
            if (p == "/api/payments" && m == "POST") return HandleCreatePayment(req, session);
            if (p == "/api/deposits" && m == "GET") return HandleGetDeposits(session);
            if (p == "/api/deposits/settle" && m == "POST") return HandleSettleDeposit(req, session);
            if (p == "/api/pdc" && m == "GET") return HandleGetPdc(session);
            if (p == "/api/pdc" && m == "POST") return HandleCreatePdc(req, session);
            if (p == "/api/pdc/status" && m == "POST") return HandleUpdatePdcStatus(req, session);

            // Maintenance, Vendors, Expenses, VendorPayments
            if (p == "/api/vendors" && m == "GET") return HandleGetVendors(session);
            if (p == "/api/maintenance" && m == "GET") return HandleGetMaintenance(session);
            if (p == "/api/maintenance" && m == "POST") return HandleCreateMaintenance(req, session);
            if (p == "/api/maintenance/complete" && m == "POST") return HandleCompleteMaintenance(req, session);
            if (p == "/api/expenses" && m == "GET") return HandleGetExpenses(session);
            if (p == "/api/expenses" && m == "POST") return HandleCreateExpense(req, session);
            if (p == "/api/vendor-payments" && m == "GET") return HandleGetVendorPayments(session);
            if (p == "/api/vendor-payments" && m == "POST") return HandleCreateVendorPayment(req, session);

            // Owner Statements & Accounting & Bank Reconciliation
            if (p == "/api/owner-statements" && m == "GET") return HandleGetOwnerStatements(session);
            if (p == "/api/owner-statements/generate" && m == "POST") return HandleGenerateOwnerStatement(req, session);
            if (p == "/api/owner-statements/payout" && m == "POST") return HandlePayoutOwnerStatement(req, session);
            if (p == "/api/accounting/overview" && m == "GET") return HandleAccountingOverview(session);
            if (p == "/api/accounting/reconcile" && m == "POST") return HandleBankReconcile(req, session);
            if (p == "/api/accounting/deferred-recognize" && m == "POST") return HandleRecognizeDeferred(req, session);

            // Audit & Backup
            if (p == "/api/audit-logs" && m == "GET") return HandleGetAuditLogs(session);
            if (p == "/api/backups" && m == "GET") return HandleGetBackups(session);
            if (p == "/api/backups/run" && m == "POST") return HandleRunBackup(req, session);
            if (p == "/api/backups/verify" && m == "POST") return HandleVerifyBackup(req, session);
            if (p == "/api/backups/download" && m == "GET") return HandleDownloadBackup(req, session);

            return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "Endpoint not found: " + req.Path });
        }

        private HttpResponseData HandleLogin(HttpRequestContext req)
        {
            var body = SimpleHttpServer.ParseJsonObject(req.Body);
            string username = GetStr(body, "username");
            string password = GetStr(body, "password");
            string hash = DataStore.HashPassword(password);

            lock (_store.SyncRoot)
            {
                var u = _store.Db.Users.FirstOrDefault(x => x.Username.Equals(username, StringComparison.OrdinalIgnoreCase) && x.IsActive);
                if (u == null || u.PasswordHash != hash)
                {
                    return SimpleHttpServer.JsonResponse(401, new { ok = false, error = "بيانات الدخول غير صحيحة / Invalid credentials" });
                }

                string token = Guid.NewGuid().ToString("N");
                var s = new SessionInfo
                {
                    Token = token,
                    IsPortal = false,
                    UserId = u.UserId,
                    CompanyId = u.CompanyId,
                    Username = u.Username,
                    FullNameAr = u.FullNameAr,
                    FullNameEn = u.FullNameEn,
                    RoleCode = u.RoleCode,
                    BranchIds = new List<int>(u.BranchIds),
                    PropertyIds = new List<int>(u.PropertyIds),
                    LanguageCode = u.LanguageCode,
                    DirectionCode = u.DirectionCode
                };
                lock (_sessions) { _sessions[token] = s; }
                _store.AddAudit(u.CompanyId, u.UserId, u.Username, "Login", "Users", u.UserId.ToString(), null, new { role = u.RoleCode });
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, token = token, user = s });
            }
        }

        private HttpResponseData HandlePortalLogin(HttpRequestContext req)
        {
            var body = SimpleHttpServer.ParseJsonObject(req.Body);
            string username = GetStr(body, "username");
            string password = GetStr(body, "password");
            string hash = DataStore.HashPassword(password);

            lock (_store.SyncRoot)
            {
                var pa = _store.Db.PortalAccounts.FirstOrDefault(x => x.Username.Equals(username, StringComparison.OrdinalIgnoreCase) && x.IsActive);
                if (pa == null || pa.PasswordHash != hash)
                {
                    return SimpleHttpServer.JsonResponse(401, new { ok = false, error = "بيانات البوابة غير صحيحة" });
                }
                string token = Guid.NewGuid().ToString("N");
                var s = new SessionInfo
                {
                    Token = token,
                    IsPortal = true,
                    UserId = pa.PortalAccountId,
                    CompanyId = pa.CompanyId,
                    Username = pa.Username,
                    FullNameAr = pa.FullNameAr,
                    FullNameEn = pa.FullNameEn,
                    RoleCode = "Portal_" + pa.PortalUserType,
                    PortalOwnerId = pa.OwnerId,
                    PortalCustomerId = pa.CustomerId,
                    LanguageCode = pa.PreferredLangCode,
                    DirectionCode = pa.PreferredLangCode == "en" ? "ltr" : "rtl"
                };
                lock (_sessions) { _sessions[token] = s; }
                return SimpleHttpServer.JsonResponse(200, new { ok = true, token = token, user = s });
            }
        }

        private HttpResponseData HandleUpdatePreferences(HttpRequestContext req, SessionInfo s)
        {
            var body = SimpleHttpServer.ParseJsonObject(req.Body);
            string lang = GetStr(body, "languageCode", "ar");
            string dir = lang == "en" ? "ltr" : "rtl";

            lock (_store.SyncRoot)
            {
                if (!s.IsPortal)
                {
                    var u = _store.Db.Users.FirstOrDefault(x => x.UserId == s.UserId);
                    if (u != null) { u.LanguageCode = lang; u.DirectionCode = dir; }
                }
                else
                {
                    var pa = _store.Db.PortalAccounts.FirstOrDefault(x => x.PortalAccountId == s.UserId);
                    if (pa != null) pa.PreferredLangCode = lang;
                }
                s.LanguageCode = lang;
                s.DirectionCode = dir;
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, languageCode = lang, directionCode = dir });
            }
        }

        private List<int> GetScopedPropertyIds(SessionInfo s)
        {
            if (s.RoleCode == "PropertyManager")
                return s.PropertyIds;
            return _store.Db.Properties.Where(p => p.CompanyId == s.CompanyId).Select(p => p.PropertyId).ToList();
        }

        private HttpResponseData HandleDashboard(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var propIds = GetScopedPropertyIds(s);
                var units = _store.Db.Units.Where(u => u.CompanyId == s.CompanyId && !u.IsDeleted && propIds.Contains(u.PropertyId)).ToList();
                var unitIds = new HashSet<int>(units.Select(u => u.UnitId));

                int totalUnits = units.Count;
                int occupiedUnits = units.Count(u => u.UnitStatus == "Occupied");
                int vacantUnits = units.Count(u => u.UnitStatus == "Vacant");
                int maintUnits = units.Count(u => u.UnitStatus == "Maintenance");
                decimal occupancyRate = totalUnits > 0 ? Math.Round((decimal)occupiedUnits * 100m / totalUnits, 1) : 0m;

                var contracts = _store.Db.Contracts.Where(c => c.CompanyId == s.CompanyId && unitIds.Contains(c.UnitId)).ToList();
                int activeContracts = contracts.Count(c => c.ContractStatus == "Active");
                var contractIds = new HashSet<int>(contracts.Select(c => c.ContractId));

                var invoices = _store.Db.Invoices.Where(i => i.CompanyId == s.CompanyId && contractIds.Contains(i.ContractId)).ToList();
                decimal totalInvoiced = invoices.Sum(i => i.TotalAmount);
                decimal totalCollected = invoices.Sum(i => i.PaidAmount);
                decimal totalArrears = totalInvoiced - totalCollected;
                decimal collectionRate = totalInvoiced > 0 ? Math.Round(totalCollected * 100m / totalInvoiced, 1) : 100m;

                var expenses = _store.Db.Expenses.Where(e => e.CompanyId == s.CompanyId && (!e.PropertyId.HasValue || propIds.Contains(e.PropertyId.Value))).ToList();
                decimal totalExpenses = expenses.Sum(e => e.TotalAmount);
                decimal netProfitApprox = totalCollected - totalExpenses;

                var alerts = _store.Db.Notifications.Where(n => n.CompanyId == s.CompanyId && (s.RoleCode == "Admin" || n.RecipientUserId == s.UserId)).Take(30).ToList();
                var unreadCount = alerts.Count(a => !a.IsRead);

                var branchPerf = _store.Db.Branches.Where(b => b.CompanyId == s.CompanyId).Select(b =>
                {
                    var bProps = _store.Db.Properties.Where(p => p.BranchId == b.BranchId).Select(p => p.PropertyId).ToList();
                    var bUnits = units.Where(u => bProps.Contains(u.PropertyId)).ToList();
                    var bInvs = _store.Db.Invoices.Where(i => i.BranchId == b.BranchId).ToList();
                    return new
                    {
                        branchNameAr = b.BranchNameAr,
                        branchNameEn = b.BranchNameEn,
                        unitsCount = bUnits.Count,
                        occupied = bUnits.Count(u => u.UnitStatus == "Occupied"),
                        collected = bInvs.Sum(i => i.PaidAmount)
                    };
                }).ToList();

                return SimpleHttpServer.JsonResponse(200, new
                {
                    ok = true,
                    kpis = new
                    {
                        totalUnits = totalUnits,
                        occupiedUnits = occupiedUnits,
                        vacantUnits = vacantUnits,
                        maintUnits = maintUnits,
                        occupancyRate = occupancyRate,
                        activeContracts = activeContracts,
                        totalInvoiced = totalInvoiced,
                        totalCollected = totalCollected,
                        totalArrears = totalArrears,
                        collectionRate = collectionRate,
                        totalExpenses = totalExpenses,
                        netProfitApprox = netProfitApprox,
                        unreadAlerts = unreadCount
                    },
                    alerts = alerts,
                    branchPerformance = branchPerf,
                    units = units,
                    properties = _store.Db.Properties.Where(p => propIds.Contains(p.PropertyId)).ToList()
                });
            }
        }

        private int CountWorkingDaysBetween(DateTime fromDate, DateTime toDate)
        {
            if (toDate <= fromDate) return 0;
            var holidays = new HashSet<string>(_store.Db.OfficialHolidays.Select(h => h.HolidayDate));
            int count = 0;
            var d = fromDate.AddDays(1);
            while (d <= toDate)
            {
                bool isWeekend = (d.DayOfWeek == DayOfWeek.Friday || d.DayOfWeek == DayOfWeek.Saturday);
                if (!isWeekend && !holidays.Contains(d.ToString("yyyy-MM-dd"))) count++;
                d = d.AddDays(1);
            }
            return count;
        }

        private int EvaluateWorkingDayAlertsInternal()
        {
            var today = DateTime.Today;
            string todayKey = today.ToString("yyyy-MM-dd");
            int added = 0;

            var recipients = _store.Db.Users.Where(u => u.IsActive && (u.RoleCode == "Admin" || u.RoleCode == "Operator" || u.RoleCode == "PropertyManager")).ToList();

            foreach (var c in _store.Db.Contracts.Where(x => x.ContractStatus == "Active"))
            {
                DateTime endDt;
                if (!DateTime.TryParse(c.EndDate, out endDt)) continue;
                int workDays = CountWorkingDaysBetween(today, endDt);
                string stage = null;
                if (workDays <= 5) stage = "5DaysOrLess";
                else if (workDays <= 10) stage = "10WorkingDays";
                if (stage == null) continue;

                var unit = _store.Db.Units.FirstOrDefault(u => u.UnitId == c.UnitId);
                var cust = _store.Db.Customers.FirstOrDefault(cu => cu.CustomerId == c.CustomerId);
                foreach (var r in recipients)
                {
                    if (r.RoleCode == "PropertyManager" && unit != null && !r.PropertyIds.Contains(unit.PropertyId)) continue;
                    bool exists = _store.Db.Notifications.Any(n => n.ReferenceType == "Contract" && n.ReferenceId == c.ContractId && n.RecipientUserId == r.UserId && n.AlertStage == stage && n.SentDateKey == todayKey);
                    if (exists) continue;

                    _store.Db.Notifications.Insert(0, new NotificationLog
                    {
                        NotificationId = _store.NextId(),
                        CompanyId = c.CompanyId,
                        ReferenceType = "Contract",
                        ReferenceId = c.ContractId,
                        RecipientUserId = r.UserId,
                        Channel = "InApp",
                        AlertStage = stage,
                        SentDateKey = todayKey,
                        MessageBodyAr = string.Format("تنبيه عقد {0} ({1}): متبقي {2} يوم عمل قبل الانتهاء ({3})", c.ContractNo, cust != null ? cust.FullNameAr : "", workDays, c.EndDate),
                        MessageBodyEn = string.Format("Contract {0} ({1}): {2} working days remaining until {3}", c.ContractNo, cust != null ? cust.FullNameEn : "", workDays, c.EndDate),
                        SentAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                        IsRead = false
                    });
                    added++;
                }
            }

            // Expiring IDs
            foreach (var cu in _store.Db.Customers)
            {
                DateTime exp;
                if (DateTime.TryParse(cu.IdExpiryDate, out exp) && (exp - today).TotalDays <= 30)
                {
                    bool exists = _store.Db.Notifications.Any(n => n.ReferenceType == "Customer" && n.ReferenceId == cu.CustomerId && n.AlertStage == "IdExpiry" && n.SentDateKey == todayKey);
                    if (!exists)
                    {
                        _store.Db.Notifications.Insert(0, new NotificationLog
                        {
                            NotificationId = _store.NextId(),
                            CompanyId = cu.CompanyId,
                            ReferenceType = "Customer",
                            ReferenceId = cu.CustomerId,
                            RecipientUserId = 1,
                            Channel = "InApp",
                            AlertStage = "IdExpiry",
                            SentDateKey = todayKey,
                            MessageBodyAr = string.Format("تنبيه هوية العميل {0}: تنتهي بتاريخ {1}", cu.FullNameAr, cu.IdExpiryDate),
                            MessageBodyEn = string.Format("Customer ID Expiry {0}: expires on {1}", cu.FullNameEn ?? cu.FullNameAr, cu.IdExpiryDate),
                            SentAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                            IsRead = false
                        });
                        added++;
                    }
                }
            }

            // Unpaid Overdue Invoices
            foreach (var inv in _store.Db.Invoices.Where(i => i.PaidAmount < i.TotalAmount))
            {
                DateTime due;
                if (DateTime.TryParse(inv.DueDate, out due) && due < today)
                {
                    if (inv.Status != "Overdue" && inv.PaidAmount == 0) inv.Status = "Overdue";
                    bool exists = _store.Db.Notifications.Any(n => n.ReferenceType == "Invoice" && n.ReferenceId == inv.InvoiceId && n.AlertStage == "Overdue" && n.SentDateKey == todayKey);
                    if (!exists)
                    {
                        _store.Db.Notifications.Insert(0, new NotificationLog
                        {
                            NotificationId = _store.NextId(),
                            CompanyId = inv.CompanyId,
                            ReferenceType = "Invoice",
                            ReferenceId = inv.InvoiceId,
                            RecipientUserId = 1,
                            Channel = "InApp",
                            AlertStage = "Overdue",
                            SentDateKey = todayKey,
                            MessageBodyAr = string.Format("فاتورة متأخرة السداد {0}: المتبقي {1:N2} ر.س (الاستحقاق {2})", inv.InvoiceNo, inv.TotalAmount - inv.PaidAmount, inv.DueDate),
                            MessageBodyEn = string.Format("Overdue Invoice {0}: Balance {1:N2} SAR (Due {2})", inv.InvoiceNo, inv.TotalAmount - inv.PaidAmount, inv.DueDate),
                            SentAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                            IsRead = false
                        });
                        added++;
                    }
                }
            }

            return added;
        }

        private HttpResponseData HandleRunAlerts(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                int added = EvaluateWorkingDayAlertsInternal();
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, generated = added, alerts = _store.Db.Notifications.Take(30).ToList() });
            }
        }

        private HttpResponseData HandleMarkAlertRead(HttpRequestContext req, SessionInfo s)
        {
            var body = SimpleHttpServer.ParseJsonObject(req.Body);
            long id = GetInt(body, "notificationId");
            lock (_store.SyncRoot)
            {
                var n = _store.Db.Notifications.FirstOrDefault(x => x.NotificationId == id);
                if (n != null) n.IsRead = true;
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true });
            }
        }

        private HttpResponseData HandleGetOwners(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var owners = _store.Db.Owners.Where(o => o.CompanyId == s.CompanyId).Select(o => new
                {
                    o.OwnerId,
                    o.OwnerCode,
                    o.OwnerType,
                    o.FullNameAr,
                    o.FullNameEn,
                    idMasked = o.IdOrRegMasked,
                    ibanMasked = s.RoleCode == "PropertyManager" ? "HIDDEN" : o.IBANMasked,
                    bankName = s.RoleCode == "PropertyManager" ? "HIDDEN" : o.BankName,
                    o.Mobile,
                    o.Email,
                    o.ManagementFeeType,
                    o.ManagementFeeValue,
                    shares = _store.Db.PropertyOwners.Where(po => po.OwnerId == o.OwnerId).Select(po =>
                    {
                        var pr = _store.Db.Properties.FirstOrDefault(p => p.PropertyId == po.PropertyId);
                        return new { po.PropertyOwnerId, po.PropertyId, propertyNameAr = pr != null ? pr.PropertyNameAr : "", po.OwnershipPercentage, po.IsPrimaryContact };
                    }).ToList()
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, owners = owners, propertyOwners = _store.Db.PropertyOwners });
            }
        }

        private HttpResponseData HandleCreateOwner(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "إدارة الملاك متاحة للمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            string nameAr = GetStr(b, "fullNameAr");
            string idNo = GetStr(b, "idOrReg");
            if (string.IsNullOrEmpty(nameAr) || string.IsNullOrEmpty(idNo))
                return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الاسم ورقم الهوية/السجل مطلوبان" });

            lock (_store.SyncRoot)
            {
                int id = _store.NextId();
                var o = new Owner
                {
                    OwnerId = id,
                    CompanyId = s.CompanyId,
                    OwnerCode = "OWN-" + id,
                    OwnerType = GetStr(b, "ownerType", "Individual"),
                    FullNameAr = nameAr,
                    FullNameEn = GetStr(b, "fullNameEn", nameAr),
                    IdOrRegEncrypted = DataStore.EncryptPii(idNo),
                    IdOrRegMasked = DataStore.MaskValue(idNo),
                    TaxNumber = GetStr(b, "taxNumber"),
                    Mobile = GetStr(b, "mobile"),
                    Email = GetStr(b, "email"),
                    BankName = GetStr(b, "bankName"),
                    IBANEncrypted = DataStore.EncryptPii(GetStr(b, "iban")),
                    IBANMasked = DataStore.MaskValue(GetStr(b, "iban")),
                    ManagementFeeType = GetStr(b, "managementFeeType", "Percentage"),
                    ManagementFeeValue = GetDec(b, "managementFeeValue", 10m),
                    CreatedAt = DateTime.Today.ToString("yyyy-MM-dd")
                };
                _store.Db.Owners.Add(o);
                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Owners", o.OwnerId.ToString(), null, new { o.OwnerCode, o.FullNameAr });
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, owner = o });
            }
        }

        private HttpResponseData HandleAssignPropertyOwner(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "Admin only" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int propId = GetInt(b, "propertyId");
            int ownerId = GetInt(b, "ownerId");
            decimal pct = GetDec(b, "ownershipPercentage");
            bool primary = GetBool(b, "isPrimaryContact", false);

            lock (_store.SyncRoot)
            {
                decimal existing = _store.Db.PropertyOwners.Where(x => x.PropertyId == propId && x.OwnerId != ownerId).Sum(x => x.OwnershipPercentage);
                if (existing + pct > 100m)
                    return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "مجموع حصص التملك للعقار يتجاوز 100%" });

                var po = _store.Db.PropertyOwners.FirstOrDefault(x => x.PropertyId == propId && x.OwnerId == ownerId);
                if (po == null)
                {
                    po = new PropertyOwner { PropertyOwnerId = _store.NextId(), CompanyId = s.CompanyId, PropertyId = propId, OwnerId = ownerId };
                    _store.Db.PropertyOwners.Add(po);
                }
                po.OwnershipPercentage = pct;
                po.IsPrimaryContact = primary;
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, propertyOwner = po });
            }
        }

        private HttpResponseData HandleGetProperties(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var propIds = GetScopedPropertyIds(s);
                var props = _store.Db.Properties.Where(p => propIds.Contains(p.PropertyId)).Select(p => new
                {
                    p.PropertyId, p.BranchId, p.PropertyCode, p.PropertyNameAr, p.PropertyNameEn,
                    p.OwnershipMode, p.PropertyType, p.PropertyActivity, p.City, p.District, p.DeedNumber,
                    p.Latitude, p.Longitude, p.GoogleMapUrl,
                    unitsCount = _store.Db.Units.Count(u => u.PropertyId == p.PropertyId && !u.IsDeleted),
                    owners = _store.Db.PropertyOwners.Where(po => po.PropertyId == p.PropertyId).Select(po =>
                    {
                        var ow = _store.Db.Owners.FirstOrDefault(x => x.OwnerId == po.OwnerId);
                        return new { po.OwnerId, fullNameAr = ow != null ? ow.FullNameAr : "", po.OwnershipPercentage, po.IsPrimaryContact };
                    }).ToList()
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, properties = props, branches = _store.Db.Branches });
            }
        }

        private HttpResponseData HandleCreateProperty(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            string nameAr = GetStr(b, "propertyNameAr");
            if (string.IsNullOrEmpty(nameAr)) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "اسم العقار مطلوب" });

            lock (_store.SyncRoot)
            {
                int id = _store.NextId();
                int ccId = _store.NextId();
                int branchId = GetInt(b, "branchId", 1);
                _store.Db.CostCenters.Add(new CostCenter { CostCenterId = ccId, CompanyId = s.CompanyId, BranchId = branchId, CostCenterCode = "CC-" + id, CostCenterNameAr = "مركز تكلفة: " + nameAr, CostCenterNameEn = "CC: " + GetStr(b, "propertyNameEn", nameAr) });

                double lat = (double)GetDec(b, "latitude", 24.7136m);
                double lng = (double)GetDec(b, "longitude", 46.6753m);
                var prop = new Property
                {
                    PropertyId = id, CompanyId = s.CompanyId, BranchId = branchId,
                    PropertyCode = "PROP-" + id, PropertyNameAr = nameAr, PropertyNameEn = GetStr(b, "propertyNameEn", nameAr),
                    OwnershipMode = GetStr(b, "ownershipMode", "Managed"),
                    PropertyType = GetStr(b, "propertyType", "Building"),
                    PropertyActivity = GetStr(b, "propertyActivity", "Residential"),
                    Country = "السعودية", Region = GetStr(b, "region", "الرياض"), City = GetStr(b, "city", "الرياض"), District = GetStr(b, "district", "العليا"),
                    DeedNumber = GetStr(b, "deedNumber"), Latitude = lat, Longitude = lng,
                    GoogleMapUrl = "https://maps.google.com/?q=" + lat.ToString(CultureInfo.InvariantCulture) + "," + lng.ToString(CultureInfo.InvariantCulture),
                    CostCenterId = ccId
                };
                _store.Db.Properties.Add(prop);

                int ownerId = GetInt(b, "ownerId", 0);
                if (ownerId > 0 && prop.OwnershipMode == "Managed")
                {
                    _store.Db.PropertyOwners.Add(new PropertyOwner { PropertyOwnerId = _store.NextId(), CompanyId = s.CompanyId, PropertyId = id, OwnerId = ownerId, OwnershipPercentage = 100m, IsPrimaryContact = true });
                }

                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Properties", id.ToString(), null, prop);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, property = prop });
            }
        }

        private HttpResponseData HandleGetUnits(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var propIds = GetScopedPropertyIds(s);
                var units = _store.Db.Units.Where(u => !u.IsDeleted && propIds.Contains(u.PropertyId)).Select(u =>
                {
                    var p = _store.Db.Properties.FirstOrDefault(x => x.PropertyId == u.PropertyId);
                    return new
                    {
                        u.UnitId, u.PropertyId, propertyNameAr = p != null ? p.PropertyNameAr : "", propertyNameEn = p != null ? p.PropertyNameEn : "",
                        u.UnitCode, u.UnitNumber, u.FloorNo, u.UnitCategory, u.Area, u.Bedrooms, u.Bathrooms,
                        u.ElectricityMeterNo, u.WaterMeterNo, u.DailyRate, u.WeeklyRate, u.MonthlyRent, u.AnnualRent, u.DefaultDeposit,
                        u.UnitStatus, u.RowVersion
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, units = units });
            }
        }

        private HttpResponseData HandleCreateUnit(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int propId = GetInt(b, "propertyId");
            string unitNo = GetStr(b, "unitNumber");
            if (propId <= 0 || string.IsNullOrEmpty(unitNo))
                return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "العقار ورقم الوحدة مطلوبان" });

            lock (_store.SyncRoot)
            {
                if (_store.Db.Units.Any(u => u.PropertyId == propId && u.UnitNumber.Equals(unitNo, StringComparison.OrdinalIgnoreCase) && !u.IsDeleted))
                    return SimpleHttpServer.JsonResponse(409, new { ok = false, error = "رقم الوحدة مكرر داخل نفس العقار (UQ_Units_Property_UnitNo)" });

                int id = _store.NextId();
                var unit = new Unit
                {
                    UnitId = id, CompanyId = s.CompanyId, PropertyId = propId, UnitCode = "U-" + propId + "-" + unitNo,
                    UnitNumber = unitNo, FloorNo = GetStr(b, "floorNo", "1"), UnitCategory = GetStr(b, "unitCategory", "شقة"),
                    Area = GetDec(b, "area", 100m), Bedrooms = GetInt(b, "bedrooms", 2), Bathrooms = GetInt(b, "bathrooms", 2),
                    ElectricityMeterNo = GetStr(b, "electricityMeterNo"), WaterMeterNo = GetStr(b, "waterMeterNo"),
                    DailyRate = GetDec(b, "dailyRate", 350m), WeeklyRate = GetDec(b, "weeklyRate", 2100m),
                    MonthlyRent = GetDec(b, "monthlyRent", 4500m), AnnualRent = GetDec(b, "annualRent", 50000m),
                    DefaultDeposit = GetDec(b, "defaultDeposit", 2000m), UnitStatus = "Vacant"
                };
                _store.Db.Units.Add(unit);
                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Units", id.ToString(), null, unit);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, unit = unit });
            }
        }

        private HttpResponseData HandleGetSeasonalPricing(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, rules = _store.Db.SeasonalPricingRules }); }
        }

        private HttpResponseData HandleCreateSeasonalPricing(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            lock (_store.SyncRoot)
            {
                var r = new SeasonalPricingRule
                {
                    RuleId = _store.NextId(), CompanyId = s.CompanyId,
                    PropertyId = GetInt(b, "propertyId") > 0 ? (int?)GetInt(b, "propertyId") : null,
                    RuleNameAr = GetStr(b, "ruleNameAr", "موسم خاص"), RuleNameEn = GetStr(b, "ruleNameEn", "Special Season"),
                    StartDate = GetStr(b, "startDate"), EndDate = GetStr(b, "endDate"),
                    PercentageAdjustment = GetDec(b, "percentageAdjustment", 15m), IsActive = true
                };
                _store.Db.SeasonalPricingRules.Add(r);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, rule = r });
            }
        }

        private HttpResponseData HandleGetUtilityReadings(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var list = _store.Db.UtilityReadings.Select(r =>
                {
                    var u = _store.Db.Units.FirstOrDefault(x => x.UnitId == r.UnitId);
                    return new
                    {
                        r.ReadingId, r.UnitId, unitCode = u != null ? u.UnitCode : "", r.ContractId,
                        r.UtilityType, r.MeterNo, r.ReadingDate, r.PreviousReading, r.CurrentReading,
                        r.ConsumedUnits, r.UnitTariff, r.TotalCharge, r.IsBilled, r.InvoiceId
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, readings = list });
            }
        }

        private HttpResponseData HandleCreateUtilityReading(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator", "PropertyManager")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int unitId = GetInt(b, "unitId");
            decimal prevR = GetDec(b, "previousReading");
            decimal currR = GetDec(b, "currentReading");
            decimal tariff = GetDec(b, "unitTariff", 0.30m);
            bool autoBill = GetBool(b, "autoBill", true);
            if (currR < prevR) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "القراءة الحالية يجب أن تكون أكبر من السابقة" });

            lock (_store.SyncRoot)
            {
                var unit = _store.Db.Units.FirstOrDefault(u => u.UnitId == unitId);
                if (unit == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الوحدة غير موجودة" });

                decimal consumed = currR - prevR;
                decimal amount = Math.Round(consumed * tariff, 2);
                var activeContract = _store.Db.Contracts.FirstOrDefault(c => c.UnitId == unitId && c.ContractStatus == "Active");
                string uType = GetStr(b, "utilityType", "Electricity");

                var rd = new UtilityReading
                {
                    ReadingId = _store.NextId(), CompanyId = s.CompanyId, BranchId = 1, UnitId = unitId,
                    ContractId = activeContract != null ? (int?)activeContract.ContractId : null,
                    UtilityType = uType,
                    MeterNo = uType == "Electricity" ? (unit.ElectricityMeterNo ?? "ELEC") : (unit.WaterMeterNo ?? "WTR"),
                    ReadingDate = DateTime.Today.ToString("yyyy-MM-dd"),
                    PreviousReading = prevR, CurrentReading = currR, ConsumedUnits = consumed, UnitTariff = tariff, TotalCharge = amount
                };

                if (autoBill && activeContract != null && amount > 0)
                {
                    var inv = CreateZatcaInvoiceInternal(activeContract, amount, 15m, "UtilityCharge",
                        string.Format("استهلاك عداد {0} ({1} وحدة × {2})", uType, consumed, tariff));
                    rd.IsBilled = true;
                    rd.InvoiceId = inv.InvoiceId;
                }

                _store.Db.UtilityReadings.Add(rd);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, reading = rd });
            }
        }

        private HttpResponseData HandleGetCustomers(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var list = _store.Db.Customers.Select(c =>
                {
                    var cContracts = _store.Db.Contracts.Where(ct => ct.CustomerId == c.CustomerId).ToList();
                    var ratings = cContracts.Where(ct => ct.CheckoutRating.HasValue).Select(ct => (double)ct.CheckoutRating.Value).ToList();
                    return new
                    {
                        c.CustomerId, c.CustomerCode, c.FullNameAr, c.FullNameEn,
                        c.NationalIdMasked, c.IdExpiryDate, c.Nationality, c.Mobile, c.WhatsApp, c.Email,
                        c.IsBlacklisted, c.BlacklistReason, c.LoyaltyTier,
                        visitsCount = cContracts.Count(ct => ct.ParentContractId == null),
                        totalDays = cContracts.Sum(ct => ct.DurationDays),
                        avgRating = ratings.Count > 0 ? Math.Round(ratings.Average(), 2) : 0,
                        notes = _store.Db.CustomerNotes.Where(n => n.CustomerId == c.CustomerId).ToList()
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, customers = list });
            }
        }

        private HttpResponseData HandleCreateCustomer(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            string nameAr = GetStr(b, "fullNameAr");
            string nid = GetStr(b, "nationalId");
            if (string.IsNullOrEmpty(nameAr) || string.IsNullOrEmpty(GetStr(b, "mobile")))
                return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الاسم ورقم الجوال مطلوبان" });

            lock (_store.SyncRoot)
            {
                int id = _store.NextId();
                var cu = new Customer
                {
                    CustomerId = id, CompanyId = s.CompanyId, CustomerCode = "CUS-" + id,
                    FullNameAr = nameAr, FullNameEn = GetStr(b, "fullNameEn", nameAr),
                    NationalIdEncrypted = DataStore.EncryptPii(nid), NationalIdMasked = DataStore.MaskValue(nid),
                    IdExpiryDate = GetStr(b, "idExpiryDate", DateTime.Today.AddYears(2).ToString("yyyy-MM-dd")),
                    Nationality = GetStr(b, "nationality", "السعودية"), Mobile = GetStr(b, "mobile"),
                    WhatsApp = GetStr(b, "whatsApp", GetStr(b, "mobile")), Email = GetStr(b, "email"),
                    LoyaltyTier = "Standard"
                };
                _store.Db.Customers.Add(cu);
                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Customers", id.ToString(), null, new { cu.CustomerCode, cu.FullNameAr });
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, customer = cu });
            }
        }

        private HttpResponseData HandleToggleBlacklist(HttpRequestContext req, SessionInfo s)
        {
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int custId = GetInt(b, "customerId");
            bool blk = GetBool(b, "isBlacklisted", true);
            if (!blk && !RequireRoles(s, "Admin"))
                return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "رفع الحظر من القائمة السوداء متاح للمدير العام فقط" });
            if (!RequireRoles(s, "Admin", "Operator"))
                return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });

            lock (_store.SyncRoot)
            {
                var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == custId);
                if (cu == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "العميل غير موجود" });
                bool prev = cu.IsBlacklisted;
                cu.IsBlacklisted = blk;
                cu.BlacklistReason = blk ? GetStr(b, "reason", "مخالفة شروط العقد") : null;
                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Blacklist", "Customers", custId.ToString(), new { prev = prev }, new { blk = blk, cu.BlacklistReason });
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, customer = cu });
            }
        }

        private HttpResponseData HandleAddCustomerNote(HttpRequestContext req, SessionInfo s)
        {
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int custId = GetInt(b, "customerId");
            string text = GetStr(b, "noteText");
            if (string.IsNullOrEmpty(text)) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "نص الملاحظة مطلوب" });

            lock (_store.SyncRoot)
            {
                var note = new CustomerInternalNote
                {
                    NoteId = _store.NextId(), CompanyId = s.CompanyId, CustomerId = custId,
                    CreatedByUserId = s.UserId, CreatedByName = s.Username,
                    Severity = GetStr(b, "severity", "Info"), NoteText = text,
                    CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                };
                _store.Db.CustomerNotes.Insert(0, note);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, note = note });
            }
        }

        private bool HasOverlap(int unitId, DateTime start, DateTime end, int? ignoreContractId = null, int? ignoreReservationId = null)
        {
            foreach (var c in _store.Db.Contracts.Where(x => x.UnitId == unitId && x.ContractStatus == "Active"))
            {
                if (ignoreContractId.HasValue && c.ContractId == ignoreContractId.Value) continue;
                DateTime cs, ce;
                if (DateTime.TryParse(c.StartDate, out cs) && DateTime.TryParse(c.EndDate, out ce))
                {
                    if (start < ce && end > cs) return true;
                }
            }
            var now = DateTime.Now;
            foreach (var r in _store.Db.Reservations.Where(x => x.UnitId == unitId && (x.Status == "Confirmed" || x.Status == "Pending")))
            {
                if (ignoreReservationId.HasValue && r.ReservationId == ignoreReservationId.Value) continue;
                DateTime exp;
                if (r.Status == "Pending" && DateTime.TryParse(r.HoldExpiresAt, out exp) && exp < now)
                {
                    r.Status = "Expired";
                    continue;
                }
                DateTime rs, re;
                if (DateTime.TryParse(r.StartDate, out rs) && DateTime.TryParse(r.EndDate, out re))
                {
                    if (start < re && end > rs) return true;
                }
            }
            return false;
        }

        private HttpResponseData HandleGetReservations(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var list = _store.Db.Reservations.Select(r =>
                {
                    var u = _store.Db.Units.FirstOrDefault(x => x.UnitId == r.UnitId);
                    var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == r.CustomerId);
                    return new
                    {
                        r.ReservationId, r.ReservationNo, r.CustomerId, customerNameAr = cu != null ? cu.FullNameAr : "",
                        r.UnitId, unitCode = u != null ? u.UnitCode : "", r.StartDate, r.EndDate, r.HoldExpiresAt,
                        r.ReservationAmount, r.Status, r.Notes, r.RowVersion
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, reservations = list });
            }
        }

        private HttpResponseData HandleCreateReservation(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int unitId = GetInt(b, "unitId");
            int custId = GetInt(b, "customerId");
            DateTime start, end;
            string sStr = GetStr(b, "startDate");
            string eStr = GetStr(b, "endDate");
            if (!DateTime.TryParse(sStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out start) || !DateTime.TryParse(eStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out end) || end <= start)
                return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "تواريخ الحجز غير صالحة (" + sStr + " -> " + eStr + ")" });

            lock (_store.SyncRoot)
            {
                var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == custId);
                var unit = _store.Db.Units.FirstOrDefault(x => x.UnitId == unitId);
                if (cu == null || unit == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الوحدة أو العميل غير موجود" });
                if (cu.IsBlacklisted) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "العميل مدرج في القائمة السوداء: " + cu.BlacklistReason });
                if (unit.UnitStatus == "Maintenance") return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الوحدة تحت الصيانة حالياً" });
                if (HasOverlap(unitId, start, end)) return SimpleHttpServer.JsonResponse(409, new { ok = false, error = "تعارض زمني! الوحدة محجوزة أو مؤجرة خلال نفس الفترة" });

                int expectedRv = GetInt(b, "rowVersion", unit.RowVersion);
                if (expectedRv != unit.RowVersion) return SimpleHttpServer.JsonResponse(409, new { ok = false, error = "تضارب تزامن (RowVersion): تم تعديل الوحدة للتو من مستخدم آخر" });

                int id = _store.NextId();
                decimal depositAmt = GetDec(b, "reservationAmount", 500m);
                var res = new Reservation
                {
                    ReservationId = id, CompanyId = s.CompanyId, BranchId = 1, ReservationNo = "RES-" + id,
                    CustomerId = custId, UnitId = unitId, StartDate = start.ToString("yyyy-MM-dd"), EndDate = end.ToString("yyyy-MM-dd"),
                    HoldExpiresAt = DateTime.Now.AddHours(48).ToString("yyyy-MM-dd HH:mm"),
                    ReservationAmount = depositAmt, Status = depositAmt > 0 ? "Confirmed" : "Pending", Notes = GetStr(b, "notes")
                };
                _store.Db.Reservations.Add(res);
                if (unit.UnitStatus == "Vacant") unit.UnitStatus = "Reserved";
                unit.RowVersion++;

                // GL Entry #1 if deposit > 0
                if (depositAmt > 0)
                {
                    PostJournalInternal(1, res.StartDate, "استلام عربون حجز مبدئي " + res.ReservationNo, "Reservation", res.ReservationId, null, new[]
                    {
                        new JournalLineSpec { AccountId = 101, Debit = depositAmt, Notes = "البنك/الصندوق" },
                        new JournalLineSpec { AccountId = 203, Credit = depositAmt, Notes = "أمانات حجوزات العملاء" }
                    });
                }

                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Reservations", id.ToString(), null, res);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, reservation = res });
            }
        }

        private HttpResponseData HandleConvertReservation(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int resId = GetInt(b, "reservationId");

            lock (_store.SyncRoot)
            {
                var r = _store.Db.Reservations.FirstOrDefault(x => x.ReservationId == resId);
                if (r == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الحجز غير موجود" });
                if (r.Status == "ConvertedToContract" || r.Status == "Cancelled" || r.Status == "Expired")
                    return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "لا يمكن تحويل حجز بحالة " + r.Status });

                var payload = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                payload["unitId"] = r.UnitId;
                payload["customerId"] = r.CustomerId;
                payload["reservationId"] = r.ReservationId;
                payload["startDate"] = r.StartDate;
                payload["endDate"] = r.EndDate;
                payload["rentalType"] = GetStr(b, "rentalType", "Monthly");
                payload["ejarContractNo"] = GetStr(b, "ejarContractNo");
                return CreateContractInternal(payload, s, r);
            }
        }

        private HttpResponseData HandleGetContracts(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var propIds = GetScopedPropertyIds(s);
                var unitIds = new HashSet<int>(_store.Db.Units.Where(u => propIds.Contains(u.PropertyId)).Select(u => u.UnitId));
                var list = _store.Db.Contracts.Where(c => unitIds.Contains(c.UnitId)).Select(c =>
                {
                    var u = _store.Db.Units.FirstOrDefault(x => x.UnitId == c.UnitId);
                    var p = u != null ? _store.Db.Properties.FirstOrDefault(px => px.PropertyId == u.PropertyId) : null;
                    var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == c.CustomerId);
                    return new
                    {
                        c.ContractId, c.ContractNo, c.ParentContractId, c.ReservationId,
                        c.CustomerId, customerNameAr = cu != null ? cu.FullNameAr : "",
                        c.UnitId, unitCode = u != null ? u.UnitCode : "", propertyNameAr = p != null ? p.PropertyNameAr : "",
                        c.EjarContractNo, c.EjarStatus, c.RentalType, c.PaymentCycle,
                        c.StartDate, c.EndDate, c.DurationDays, c.SubtotalAmount, c.DiscountAmount, c.VatAmount, c.ContractAmount, c.DepositAmount,
                        c.ContractStatus, c.CheckoutRating, c.ExitUnitCondition, c.RowVersion
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, contracts = list });
            }
        }

        private HttpResponseData HandleCreateContract(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            lock (_store.SyncRoot) { return CreateContractInternal(b, s, null); }
        }

        private HttpResponseData CreateContractInternal(Dictionary<string, object> b, SessionInfo s, Reservation fromRes)
        {
            int unitId = GetInt(b, "unitId");
            int custId = GetInt(b, "customerId");
            DateTime start, end;
            string sStr = GetStr(b, "startDate");
            string eStr = GetStr(b, "endDate");
            if (!DateTime.TryParse(sStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out start) || !DateTime.TryParse(eStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out end) || end <= start)
                return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "تواريخ العقد غير صالحة (" + sStr + " -> " + eStr + ")" });

            var unit = _store.Db.Units.FirstOrDefault(x => x.UnitId == unitId);
            var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == custId);
            if (unit == null || cu == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الوحدة أو العميل غير موجود" });
            if (cu.IsBlacklisted) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "مرفوض: العميل مدرج في القائمة السوداء" });
            if (unit.UnitStatus == "Maintenance") return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "مرفوض: الوحدة تحت الصيانة" });
            if (HasOverlap(unitId, start, end, null, fromRes != null ? (int?)fromRes.ReservationId : null))
                return SimpleHttpServer.JsonResponse(409, new { ok = false, error = "تعارض زمني مع عقد ساري أو حجز قائم" });

            int days = (int)(end - start).TotalDays;
            string rType = GetStr(b, "rentalType", days >= 330 ? "Annual" : (days >= 28 ? "Monthly" : (days >= 7 ? "Weekly" : "Daily")));
            decimal baseSub = GetDec(b, "subtotalAmount", 0m);
            if (baseSub <= 0m)
            {
                if (rType == "Daily") baseSub = unit.DailyRate * days;
                else if (rType == "Weekly") baseSub = unit.WeeklyRate * Math.Max(1m, Math.Ceiling(days / 7m));
                else if (rType == "Annual") baseSub = unit.AnnualRent;
                else baseSub = unit.MonthlyRent * Math.Max(1m, Math.Round(days / 30m, 2));

                // Apply Seasonal Pricing Rule if Daily/Weekly
                if (rType == "Daily" || rType == "Weekly")
                {
                    var sRule = _store.Db.SeasonalPricingRules.FirstOrDefault(sr => sr.IsActive && (!sr.PropertyId.HasValue || sr.PropertyId == unit.PropertyId)
                        && string.Compare(start.ToString("yyyy-MM-dd"), sr.EndDate) <= 0 && string.Compare(end.ToString("yyyy-MM-dd"), sr.StartDate) >= 0);
                    if (sRule != null && sRule.PercentageAdjustment.HasValue)
                    {
                        baseSub = Math.Round(baseSub * (1m + (sRule.PercentageAdjustment.Value / 100m)), 2);
                    }
                }
            }

            // Loyalty discount
            var rule = _store.Db.LoyaltyRules.FirstOrDefault(lr => lr.TierCode == cu.LoyaltyTier);
            decimal discountPct = rule != null ? rule.DiscountPercent : 0m;
            decimal discountAmt = Math.Round(baseSub * discountPct / 100m, 2);
            decimal manualDiscount = GetDec(b, "manualDiscount", 0m);
            if (manualDiscount > 0 && RequireRoles(s, "Admin")) discountAmt += manualDiscount;

            decimal netAmt = Math.Max(0m, baseSub - discountAmt);
            decimal vatAmt = Math.Round(netAmt * 0.15m, 2);
            decimal totalAmt = netAmt + vatAmt;
            decimal depositAmt = GetDec(b, "depositAmount", unit.DefaultDeposit);

            int id = _store.NextId();
            var c = new Contract
            {
                ContractId = id, CompanyId = s.CompanyId, BranchId = 1, ContractNo = "CNT-2026-" + id,
                ParentContractId = GetInt(b, "parentContractId") > 0 ? (int?)GetInt(b, "parentContractId") : null,
                ReservationId = fromRes != null ? (int?)fromRes.ReservationId : null,
                CustomerId = custId, UnitId = unitId,
                EjarContractNo = GetStr(b, "ejarContractNo"),
                EjarStatus = string.IsNullOrEmpty(GetStr(b, "ejarContractNo")) ? "NotRegistered" : "Active",
                RentalType = rType, PaymentCycle = GetStr(b, "paymentCycle", rType == "Annual" ? "Annual" : "Upfront"),
                StartDate = start.ToString("yyyy-MM-dd"), EndDate = end.ToString("yyyy-MM-dd"), DurationDays = days,
                SubtotalAmount = baseSub, DiscountAmount = discountAmt, VatRate = 15m, VatAmount = vatAmt, ContractAmount = totalAmt,
                DepositAmount = depositAmt, ContractStatus = "Active", CreatedAt = DateTime.Today.ToString("yyyy-MM-dd")
            };
            _store.Db.Contracts.Add(c);
            unit.UnitStatus = "Occupied";
            unit.RowVersion++;

            if (fromRes != null)
            {
                fromRes.Status = "ConvertedToContract";
                fromRes.RowVersion++;
            }

            // Condition CheckIn Report
            _store.Db.ConditionReports.Add(new UnitConditionReport
            {
                ReportId = _store.NextId(), CompanyId = s.CompanyId, ContractId = c.ContractId, UnitId = unitId,
                ReportType = "CheckIn", ReportDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                ElectricityReading = GetDec(b, "electricityReading", 0m), WaterReading = GetDec(b, "waterReading", 0m),
                OverallCondition = "Excellent", Notes = "تقرير دخول تلقائي عند إنشاء العقد", SignedByName = cu.FullNameAr, InspectedByUserId = s.UserId
            });

            // Deposit Rollover or New Deposit
            int? parentDepositId = GetInt(b, "parentDepositId") > 0 ? (int?)GetInt(b, "parentDepositId") : null;
            if (parentDepositId.HasValue)
            {
                var oldDep = _store.Db.SecurityDeposits.FirstOrDefault(d => d.DepositId == parentDepositId.Value);
                if (oldDep != null)
                {
                    oldDep.SettlementStatus = "Transferred";
                    oldDep.SettlementReason = "RenewalRollover";
                    oldDep.SettledDate = DateTime.Today.ToString("yyyy-MM-dd");
                    _store.Db.SecurityDeposits.Add(new SecurityDeposit
                    {
                        DepositId = _store.NextId(), CompanyId = s.CompanyId, ContractId = c.ContractId, ParentDepositId = oldDep.DepositId,
                        CustomerId = custId, DepositAmount = oldDep.DepositAmount, ReceivedDate = oldDep.ReceivedDate, SettlementStatus = "Held"
                    });
                }
            }
            else if (depositAmt > 0)
            {
                _store.Db.SecurityDeposits.Add(new SecurityDeposit
                {
                    DepositId = _store.NextId(), CompanyId = s.CompanyId, ContractId = c.ContractId, CustomerId = custId,
                    DepositAmount = depositAmt, ReceivedDate = DateTime.Today.ToString("yyyy-MM-dd"), SettlementStatus = "Held"
                });
                PostJournalInternal(1, c.StartDate, "استلام تأمين عقد " + c.ContractNo, "SecurityDeposit", c.ContractId, null, new[]
                {
                    new JournalLineSpec { AccountId = 101, Debit = depositAmt, Notes = "البنك" },
                    new JournalLineSpec { AccountId = 202, Credit = depositAmt, Notes = "تأمينات العملاء المستردة" }
                });
            }

            // Issue ZATCA Phase 2 Invoice + GL Posting (#3 or #4)
            var inv = CreateZatcaInvoiceInternal(c, netAmt, 15m, "Rent", "إيجار وحدة " + unit.UnitCode + " (" + c.StartDate + " -> " + c.EndDate + ")");

            // Deferred Revenue Schedule if CompanyOwned & duration >= 60 days
            var prop = _store.Db.Properties.FirstOrDefault(p => p.PropertyId == unit.PropertyId);
            if (prop != null && prop.OwnershipMode == "CompanyOwned" && days >= 60)
            {
                int months = Math.Max(1, (int)Math.Round(days / 30.0));
                decimal perMonth = Math.Round(netAmt / months, 2);
                for (int m = 0; m < months; m++)
                {
                    _store.Db.DeferredRevenues.Add(new DeferredRevenueSchedule
                    {
                        DeferredScheduleId = _store.NextId(), CompanyId = s.CompanyId, ContractId = c.ContractId, InvoiceId = inv.InvoiceId,
                        RecognitionMonth = start.AddMonths(m).ToString("yyyy-MM-01"),
                        RecognizedAmount = (m == months - 1) ? (netAmt - perMonth * (months - 1)) : perMonth,
                        Status = "Scheduled"
                    });
                }
            }

            _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Contracts", c.ContractId.ToString(), null, new { c.ContractNo, c.ContractAmount, inv.InvoiceNo });
            _store.Save();
            return SimpleHttpServer.JsonResponse(201, new { ok = true, contract = c, invoice = inv });
        }

        private Invoice CreateZatcaInvoiceInternal(Contract c, decimal netAmount, decimal taxRate, string lineType, string desc)
        {
            var unit = _store.Db.Units.FirstOrDefault(u => u.UnitId == c.UnitId);
            var prop = unit != null ? _store.Db.Properties.FirstOrDefault(p => p.PropertyId == unit.PropertyId) : null;
            int? ccId = prop != null ? (int?)prop.CostCenterId : null;

            decimal vatAmt = Math.Round(netAmount * taxRate / 100m, 2);
            decimal totalAmt = netAmount + vatAmt;
            int invId = _store.NextId();
            _store.Db.InvoiceIcvCounter++;
            string invNo = "INV-2026-" + invId;
            string pih = _store.Db.LastInvoiceHash;
            string hash = DataStore.ComputeSha256(Encoding.UTF8.GetBytes(invNo + "|" + totalAmt.ToString(CultureInfo.InvariantCulture) + "|" + pih));
            _store.Db.LastInvoiceHash = hash;
            string tsIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var inv = new Invoice
            {
                InvoiceId = invId, CompanyId = c.CompanyId, BranchId = c.BranchId, ContractId = c.ContractId, CustomerId = c.CustomerId,
                InvoiceNo = invNo, InvoiceType = "StandardTax", InvoiceUUID = Guid.NewGuid().ToString(),
                InvoiceCounterValue = _store.Db.InvoiceIcvCounter, PreviousInvoiceHash = pih, InvoiceHash = hash, ZatcaStatus = "Cleared",
                InvoiceDate = DateTime.Today.ToString("yyyy-MM-dd"), DueDate = DateTime.Today.AddDays(5).ToString("yyyy-MM-dd"),
                Amount = netAmount, TaxAmount = vatAmt, TotalAmount = totalAmt, PaidAmount = 0m, Status = "Issued",
                QRCodeData = DataStore.BuildZatcaQrTlv("شركة النخبة", "310123456700003", tsIso, totalAmt.ToString("0.00", CultureInfo.InvariantCulture), vatAmt.ToString("0.00", CultureInfo.InvariantCulture)),
                Lines = new List<InvoiceLine> { new InvoiceLine { InvoiceLineId = _store.NextId(), LineType = lineType, Description = desc, Quantity = 1, UnitPrice = netAmount, TaxRate = taxRate, TaxAmount = vatAmt, LineTotal = totalAmt } }
            };

            // Automated GL Entry (#3 Managed vs #4 CompanyOwned)
            int creditAccountId = (prop != null && prop.OwnershipMode == "CompanyOwned")
                ? (c.DurationDays >= 60 ? 206 : 401) // Deferred vs Earned
                : 201; // Owners Payable

            var jv = PostJournalInternal(c.BranchId, inv.InvoiceDate, "إصدار فاتورة ضريبية " + invNo, "Invoice", invId, ccId, new[]
            {
                new JournalLineSpec { AccountId = 103, CostCenterId = ccId, Debit = totalAmt, Notes = "ذمم العملاء - " + invNo },
                new JournalLineSpec { AccountId = creditAccountId, CostCenterId = ccId, Credit = netAmount, Notes = desc },
                new JournalLineSpec { AccountId = 204, CostCenterId = ccId, Credit = vatAmt, Notes = "ضريبة القيمة المضافة 15%" }
            });
            inv.JournalEntryId = jv.JournalId;
            _store.Db.Invoices.Add(inv);
            return inv;
        }

        private HttpResponseData HandleRenewContract(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int oldId = GetInt(b, "contractId");

            lock (_store.SyncRoot)
            {
                var oldC = _store.Db.Contracts.FirstOrDefault(c => c.ContractId == oldId);
                if (oldC == null || oldC.ContractStatus != "Active")
                    return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "العقد غير ساري للتجديد" });

                DateTime newEnd;
                if (!DateTime.TryParse(GetStr(b, "newEndDate"), out newEnd))
                    newEnd = DateTime.Parse(oldC.EndDate).AddDays(30);

                var oldDep = _store.Db.SecurityDeposits.FirstOrDefault(d => d.ContractId == oldId && d.SettlementStatus == "Held");
                oldC.ContractStatus = "Renewed";
                oldC.RowVersion++;

                var payload = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                payload["unitId"] = oldC.UnitId;
                payload["customerId"] = oldC.CustomerId;
                payload["parentContractId"] = oldC.ContractId;
                payload["startDate"] = oldC.EndDate;
                payload["endDate"] = newEnd.ToString("yyyy-MM-dd");
                payload["rentalType"] = oldC.RentalType;
                payload["ejarContractNo"] = GetStr(b, "ejarContractNo", oldC.EjarContractNo);
                if (oldDep != null) payload["parentDepositId"] = oldDep.DepositId;

                return CreateContractInternal(payload, s, null);
            }
        }

        private HttpResponseData HandleCloseContract(HttpRequestContext req, SessionInfo s)
        {
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int contractId = GetInt(b, "contractId");
            int rating = GetInt(b, "checkoutRating", 0);
            string cond = GetStr(b, "exitUnitCondition");
            if (rating < 1 || rating > 5 || string.IsNullOrEmpty(cond))
                return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "إغلاق العقد يشترط التقييم (1-5) وحالة استلام الوحدة وتقرير الخروج" });

            lock (_store.SyncRoot)
            {
                var c = _store.Db.Contracts.FirstOrDefault(x => x.ContractId == contractId);
                if (c == null || c.ContractStatus != "Active")
                    return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "العقد غير ساري للإغلاق" });

                var unit = _store.Db.Units.FirstOrDefault(u => u.UnitId == c.UnitId);
                c.ContractStatus = "Closed";
                c.CheckoutRating = rating;
                c.ExitUnitCondition = cond;
                c.CheckoutNotes = GetStr(b, "checkoutNotes");
                c.ClosedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                c.ClosedByUserId = s.UserId;
                c.RowVersion++;

                // CheckOut Condition Report
                _store.Db.ConditionReports.Add(new UnitConditionReport
                {
                    ReportId = _store.NextId(), CompanyId = s.CompanyId, ContractId = c.ContractId, UnitId = c.UnitId,
                    ReportType = "CheckOut", ReportDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    ElectricityReading = GetDec(b, "electricityReading", 0m), WaterReading = GetDec(b, "waterReading", 0m),
                    OverallCondition = cond, Notes = c.CheckoutNotes, InspectedByUserId = s.UserId
                });

                if (unit != null)
                {
                    unit.UnitStatus = (cond == "Damaged") ? "Maintenance" : "Vacant";
                    unit.RowVersion++;
                    if (cond == "Damaged")
                    {
                        _store.Db.MaintenanceRequests.Add(new MaintenanceRequest
                        {
                            RequestId = _store.NextId(), CompanyId = s.CompanyId, BranchId = c.BranchId,
                            RequestNo = "MNT-" + _store.NextId(), PropertyId = unit.PropertyId, UnitId = unit.UnitId, ContractId = c.ContractId,
                            RequestSource = "CheckoutInspection", RequestType = "أضرار خروج", Priority = "High",
                            Description = "أضرار مسجلة عند إغلاق العقد " + c.ContractNo + ": " + c.CheckoutNotes,
                            RequestDate = DateTime.Today.ToString("yyyy-MM-dd"), Status = "Open", ChargeTo = "CustomerDeposit"
                        });
                    }
                }

                // Update Customer Loyalty Tier automatically
                var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == c.CustomerId);
                if (cu != null)
                {
                    int visits = _store.Db.Contracts.Count(ct => ct.CustomerId == cu.CustomerId && ct.ParentContractId == null && (ct.ContractStatus == "Closed" || ct.ContractStatus == "Active"));
                    if (visits >= 5) cu.LoyaltyTier = "Gold";
                    else if (visits >= 2) cu.LoyaltyTier = "Silver";
                }

                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Close", "Contracts", c.ContractId.ToString(), null, new { rating = rating, cond = cond });
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, contract = c });
            }
        }

        private HttpResponseData HandleGetInvoices(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var list = _store.Db.Invoices.Select(i =>
                {
                    var cu = _store.Db.Customers.FirstOrDefault(x => x.CustomerId == i.CustomerId);
                    var c = _store.Db.Contracts.FirstOrDefault(x => x.ContractId == i.ContractId);
                    return new
                    {
                        i.InvoiceId, i.InvoiceNo, i.InvoiceType, i.InvoiceUUID, i.InvoiceCounterValue,
                        i.InvoiceHash, i.PreviousInvoiceHash, i.ZatcaStatus, i.QRCodeData,
                        i.ContractId, contractNo = c != null ? c.ContractNo : "",
                        i.CustomerId, customerNameAr = cu != null ? cu.FullNameAr : "",
                        i.InvoiceDate, i.DueDate, i.Amount, i.TaxAmount, i.TotalAmount, i.PaidAmount,
                        balance = i.TotalAmount - i.PaidAmount, i.Status, i.Lines, i.RowVersion
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, invoices = list });
            }
        }

        private HttpResponseData HandleGetCreditNotes(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, creditNotes = _store.Db.CreditNotes }); }
        }

        private HttpResponseData HandleCreateCreditNote(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "إشعارات الدائن متاحة للمدير العام والمحاسب فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int invId = GetInt(b, "originalInvoiceId");
            decimal netAmt = GetDec(b, "amount");
            string reason = GetStr(b, "reason", "تسوية إشعار دائن");

            lock (_store.SyncRoot)
            {
                var inv = _store.Db.Invoices.FirstOrDefault(i => i.InvoiceId == invId);
                if (inv == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الفاتورة غير موجودة" });
                decimal vatAmt = Math.Round(netAmt * 0.15m, 2);
                decimal totalAmt = netAmt + vatAmt;
                if (totalAmt > inv.TotalAmount) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "قيمة إشعار الدائن تتجاوز قيمة الفاتورة الأصلية" });

                int cnId = _store.NextId();
                _store.Db.InvoiceIcvCounter++;
                string cnNo = "CN-2026-" + cnId;
                string pih = _store.Db.LastInvoiceHash;
                string hash = DataStore.ComputeSha256(Encoding.UTF8.GetBytes(cnNo + "|" + pih));
                _store.Db.LastInvoiceHash = hash;

                var cn = new CreditNote
                {
                    CreditNoteId = cnId, CompanyId = s.CompanyId, BranchId = inv.BranchId, OriginalInvoiceId = invId,
                    CreditNoteNo = cnNo, CreditNoteUUID = Guid.NewGuid().ToString(), InvoiceCounterValue = _store.Db.InvoiceIcvCounter,
                    PreviousInvoiceHash = pih, CreditNoteHash = hash, ZatcaStatus = "Cleared",
                    QRCodeData = DataStore.BuildZatcaQrTlv("شركة النخبة", "310123456700003", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), totalAmt.ToString("0.00", CultureInfo.InvariantCulture), vatAmt.ToString("0.00", CultureInfo.InvariantCulture)),
                    IssueDate = DateTime.Today.ToString("yyyy-MM-dd"), Reason = reason, Amount = netAmt, TaxAmount = vatAmt, TotalAmount = totalAmt,
                    Lines = new List<CreditNoteLine> { new CreditNoteLine { CreditNoteLineId = _store.NextId(), Description = reason, Quantity = 1, UnitPrice = netAmt, TaxRate = 15m, TaxAmount = vatAmt, LineTotal = totalAmt } }
                };

                var jv = PostJournalInternal(inv.BranchId, cn.IssueDate, "إشعار دائن " + cnNo + " للفاتورة " + inv.InvoiceNo, "CreditNote", cnId, null, new[]
                {
                    new JournalLineSpec { AccountId = 201, Debit = netAmt, Notes = "تخفيض الإيراد/المستحق" },
                    new JournalLineSpec { AccountId = 204, Debit = vatAmt, Notes = "عكس ضريبة القيمة المضافة" },
                    new JournalLineSpec { AccountId = 103, Credit = totalAmt, Notes = "تخفيض ذمة العميل" }
                });
                cn.JournalEntryId = jv.JournalId;
                inv.Status = "Credited";
                _store.Db.CreditNotes.Insert(0, cn);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, creditNote = cn });
            }
        }

        private HttpResponseData HandleGetPayments(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, payments = _store.Db.Payments, allocations = _store.Db.PaymentAllocations }); }
        }

        private HttpResponseData HandleCreatePayment(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int invId = GetInt(b, "invoiceId");
            decimal amt = GetDec(b, "amount");
            if (invId <= 0 || amt <= 0) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الفاتورة والمبلغ مطلوبان" });

            lock (_store.SyncRoot)
            {
                var inv = _store.Db.Invoices.FirstOrDefault(i => i.InvoiceId == invId);
                if (inv == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الفاتورة غير موجودة" });
                int expectedRv = GetInt(b, "rowVersion", inv.RowVersion);
                if (expectedRv != inv.RowVersion) return SimpleHttpServer.JsonResponse(409, new { ok = false, error = "تضارب تزامن (RowVersion) على الفاتورة" });

                decimal remaining = inv.TotalAmount - inv.PaidAmount;
                if (amt > remaining) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "المبلغ يتجاوز الرصيد المتبقي (" + remaining + ")" });

                int pid = _store.NextId();
                int bankId = GetInt(b, "bankAccountId", 1);
                var p = new Payment
                {
                    PaymentId = pid, CompanyId = s.CompanyId, BranchId = inv.BranchId, ContractId = inv.ContractId,
                    VoucherNo = "RV-2026-" + pid, PaymentType = "Rent", PaymentDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    Amount = amt, PaymentMethod = GetStr(b, "paymentMethod", "BankTransfer"), BankAccountId = bankId,
                    ReferenceNo = GetStr(b, "referenceNo", "REF-" + pid), PaymentStatus = "Completed"
                };

                var bank = _store.Db.BankAccounts.FirstOrDefault(bk => bk.BankAccountId == bankId);
                if (bank != null) bank.CurrentBalance += amt;

                inv.PaidAmount += amt;
                inv.Status = (inv.PaidAmount >= inv.TotalAmount) ? "Paid" : "PartiallyPaid";
                inv.RowVersion++;

                _store.Db.PaymentAllocations.Add(new PaymentAllocation { AllocationId = _store.NextId(), CompanyId = s.CompanyId, PaymentId = pid, InvoiceId = invId, AllocatedAmount = amt });

                var jv = PostJournalInternal(inv.BranchId, DateTime.Today.ToString("yyyy-MM-dd"), "تحصيل دفعة " + p.VoucherNo + " للفاتورة " + inv.InvoiceNo, "Payment", pid, null, new[]
                {
                    new JournalLineSpec { AccountId = bank != null ? bank.LedgerAccountId : 101, Debit = amt, Notes = p.PaymentMethod },
                    new JournalLineSpec { AccountId = 103, Credit = amt, Notes = "تخفيض ذمة العميل" }
                });
                p.JournalEntryId = jv.JournalId;
                _store.Db.Payments.Insert(0, p);
                _store.AddAudit(s.CompanyId, s.UserId, s.Username, "Create", "Payments", pid.ToString(), null, new { p.VoucherNo, amt, inv.InvoiceNo });
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, payment = p, invoice = inv });
            }
        }

        private HttpResponseData HandleGetDeposits(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, deposits = _store.Db.SecurityDeposits }); }
        }

        private HttpResponseData HandleSettleDeposit(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "اعتماد تسوية واسترداد التأمين متاح للمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int depId = GetInt(b, "depositId");
            decimal deducted = GetDec(b, "deductedAmount", 0m);
            string reason = GetStr(b, "reason", "CleanCheckout");

            lock (_store.SyncRoot)
            {
                var d = _store.Db.SecurityDeposits.FirstOrDefault(x => x.DepositId == depId);
                if (d == null || d.SettlementStatus != "Held") return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الوديعة غير متاحة للتسوية" });
                if (deducted > d.DepositAmount) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "المبلغ المخصوم يتجاوز التأمين" });

                d.DeductedAmount = deducted;
                d.RefundedAmount = d.DepositAmount - deducted;
                d.SettledDate = DateTime.Today.ToString("yyyy-MM-dd");
                d.SettlementReason = reason;
                d.SettlementStatus = deducted == 0 ? "Refunded" : (d.RefundedAmount == 0 ? "Forfeited" : "PartiallyDeducted");
                d.RowVersion++;

                var lines = new List<JournalLineSpec> { new JournalLineSpec { AccountId = 202, Debit = d.DepositAmount, Notes = "إقفال تأمين العميل" } };
                if (deducted > 0) lines.Add(new JournalLineSpec { AccountId = 201, Credit = deducted, Notes = "تعويض تلفيات لصالح المالك/الصيانة" });
                if (d.RefundedAmount > 0)
                {
                    lines.Add(new JournalLineSpec { AccountId = 101, Credit = d.RefundedAmount, Notes = "استرداد المتبقي للعميل" });
                    var bank = _store.Db.BankAccounts.FirstOrDefault(bk => bk.BankAccountId == 1);
                    if (bank != null) bank.CurrentBalance -= d.RefundedAmount;
                }
                var jv = PostJournalInternal(1, d.SettledDate, "تسوية تأمين عقد #" + d.ContractId, "SecurityDeposit", d.DepositId, null, lines.ToArray());
                d.JournalEntryId = jv.JournalId;
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, deposit = d });
            }
        }

        private HttpResponseData HandleGetPdc(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, pdcs = _store.Db.PostDatedCheques }); }
        }

        private HttpResponseData HandleCreatePdc(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant", "Operator")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            lock (_store.SyncRoot)
            {
                decimal amt = GetDec(b, "amount");
                var chq = new PostDatedCheque
                {
                    ChequeId = _store.NextId(), CompanyId = s.CompanyId, BranchId = 1,
                    Direction = GetStr(b, "direction", "Receivable"),
                    ContractId = GetInt(b, "contractId") > 0 ? (int?)GetInt(b, "contractId") : null,
                    ChequeNo = GetStr(b, "chequeNo", "CHQ-" + _store.NextId()),
                    BankName = GetStr(b, "bankName", "بنك الرياض"),
                    IssueDate = DateTime.Today.ToString("yyyy-MM-dd"),
                    MaturityDate = GetStr(b, "maturityDate", DateTime.Today.AddDays(30).ToString("yyyy-MM-dd")),
                    Amount = amt, Status = "Received"
                };
                var jv = PostJournalInternal(1, chq.IssueDate, "استلام شيك آجل " + chq.ChequeNo, "PDC", chq.ChequeId, null, new[]
                {
                    new JournalLineSpec { AccountId = 104, Debit = amt, Notes = "أوراق قبض برسم التحصيل" },
                    new JournalLineSpec { AccountId = 103, Credit = amt, Notes = "ذمم العميل" }
                });
                chq.JournalEntryId = jv.JournalId;
                _store.Db.PostDatedCheques.Insert(0, chq);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, cheque = chq });
            }
        }

        private HttpResponseData HandleUpdatePdcStatus(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "متاح للمحاسب والمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int id = GetInt(b, "chequeId");
            string status = GetStr(b, "status"); // Cleared or Bounced

            lock (_store.SyncRoot)
            {
                var chq = _store.Db.PostDatedCheques.FirstOrDefault(x => x.ChequeId == id);
                if (chq == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الشيك غير موجود" });
                chq.Status = status;
                chq.RowVersion++;
                if (status == "Cleared")
                {
                    var bank = _store.Db.BankAccounts.FirstOrDefault(bk => bk.BankAccountId == 1);
                    if (bank != null) bank.CurrentBalance += chq.Amount;
                    PostJournalInternal(1, DateTime.Today.ToString("yyyy-MM-dd"), "تحصيل شيك آجل " + chq.ChequeNo, "PDC", chq.ChequeId, null, new[]
                    {
                        new JournalLineSpec { AccountId = 101, Debit = chq.Amount, Notes = "إيداع بالبنك" },
                        new JournalLineSpec { AccountId = 104, Credit = chq.Amount, Notes = "إقفال أوراق القبض" }
                    });
                }
                else if (status == "Bounced")
                {
                    PostJournalInternal(1, DateTime.Today.ToString("yyyy-MM-dd"), "ارتجاع شيك آجل " + chq.ChequeNo, "PDC", chq.ChequeId, null, new[]
                    {
                        new JournalLineSpec { AccountId = 103, Debit = chq.Amount, Notes = "إعادة إثبات ذمة العميل للشيك المرتجع" },
                        new JournalLineSpec { AccountId = 104, Credit = chq.Amount, Notes = "عكس أوراق القبض" }
                    });
                }
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, cheque = chq });
            }
        }

        private HttpResponseData HandleGetVendors(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, vendors = _store.Db.Vendors }); }
        }

        private HttpResponseData HandleGetMaintenance(SessionInfo s)
        {
            lock (_store.SyncRoot)
            {
                var propIds = GetScopedPropertyIds(s);
                var list = _store.Db.MaintenanceRequests.Where(m => s.IsPortal || propIds.Contains(m.PropertyId)).Select(m =>
                {
                    var v = m.VendorId.HasValue ? _store.Db.Vendors.FirstOrDefault(vx => vx.VendorId == m.VendorId.Value) : null;
                    var u = m.UnitId.HasValue ? _store.Db.Units.FirstOrDefault(ux => ux.UnitId == m.UnitId.Value) : null;
                    return new
                    {
                        m.RequestId, m.RequestNo, m.WorkOrderNo, m.PropertyId, m.UnitId, unitCode = u != null ? u.UnitCode : "-",
                        m.RequestType, m.Priority, m.Description, m.RequestDate, m.Status,
                        m.VendorId, vendorNameAr = v != null ? v.VendorNameAr : "-", m.QuotedAmount, m.ActualCost, m.ChargeTo
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, requests = list, vendors = _store.Db.Vendors });
            }
        }

        private HttpResponseData HandleCreateMaintenance(HttpRequestContext req, SessionInfo s)
        {
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int propId = GetInt(b, "propertyId", 1);
            int? unitId = GetInt(b, "unitId") > 0 ? (int?)GetInt(b, "unitId") : null;
            int? vendorId = GetInt(b, "vendorId") > 0 ? (int?)GetInt(b, "vendorId") : null;

            lock (_store.SyncRoot)
            {
                int id = _store.NextId();
                var reqObj = new MaintenanceRequest
                {
                    RequestId = id, CompanyId = s.CompanyId, BranchId = 1, RequestNo = "MNT-2026-" + id,
                    WorkOrderNo = vendorId.HasValue ? "WO-" + id : null,
                    PropertyId = propId, UnitId = unitId, CustomerId = s.IsPortal ? s.PortalCustomerId : null,
                    RequestSource = s.IsPortal ? "Portal" : s.RoleCode, RequestType = GetStr(b, "requestType", "صيانة عامة"),
                    Priority = GetStr(b, "priority", "Medium"), Description = GetStr(b, "description"),
                    RequestDate = DateTime.Today.ToString("yyyy-MM-dd"), Status = vendorId.HasValue ? "Assigned" : "Open",
                    VendorId = vendorId, QuotedAmount = GetDec(b, "quotedAmount", 0m), ChargeTo = GetStr(b, "chargeTo", "Owner")
                };
                if (unitId.HasValue && GetBool(b, "putUnitInMaintenance", false))
                {
                    var u = _store.Db.Units.FirstOrDefault(x => x.UnitId == unitId.Value);
                    if (u != null && u.UnitStatus == "Vacant") { u.UnitStatus = "Maintenance"; u.RowVersion++; }
                }
                _store.Db.MaintenanceRequests.Insert(0, reqObj);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, request = reqObj });
            }
        }

        private HttpResponseData HandleCompleteMaintenance(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Operator", "PropertyManager")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int reqId = GetInt(b, "requestId");
            decimal cost = GetDec(b, "actualCost", 0m);

            lock (_store.SyncRoot)
            {
                var m = _store.Db.MaintenanceRequests.FirstOrDefault(x => x.RequestId == reqId);
                if (m == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الطلب غير موجود" });
                m.Status = "Completed";
                m.ActualCost = cost;

                if (m.UnitId.HasValue)
                {
                    var u = _store.Db.Units.FirstOrDefault(x => x.UnitId == m.UnitId.Value);
                    if (u != null && u.UnitStatus == "Maintenance") { u.UnitStatus = "Vacant"; u.RowVersion++; }
                }

                if (cost > 0 && (m.ChargeTo == "Owner" || m.ChargeTo == "Company"))
                {
                    CreateExpenseInternal(s, m.PropertyId, m.UnitId, m.RequestId, m.VendorId, "صيانة: " + m.RequestType, m.ChargeTo, cost, false);
                }

                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, request = m });
            }
        }

        private HttpResponseData HandleGetExpenses(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, expenses = _store.Db.Expenses }); }
        }

        private Expense CreateExpenseInternal(SessionInfo s, int? propId, int? unitId, int? mntId, int? vendorId, string catAr, string borneBy, decimal amountNet, bool paidImmediately)
        {
            int eid = _store.NextId();
            decimal vat = Math.Round(amountNet * 0.15m, 2);
            decimal total = amountNet + vat;
            var prop = propId.HasValue ? _store.Db.Properties.FirstOrDefault(p => p.PropertyId == propId.Value) : null;
            int? ccId = prop != null ? (int?)prop.CostCenterId : null;

            var exp = new Expense
            {
                ExpenseId = eid, CompanyId = s.CompanyId, BranchId = 1, PropertyId = propId, UnitId = unitId,
                MaintenanceRequestId = mntId, VendorId = vendorId, CategoryNameAr = catAr, CategoryNameEn = catAr,
                BorneBy = borneBy, ExpenseDate = DateTime.Today.ToString("yyyy-MM-dd"), DueDate = DateTime.Today.AddDays(15).ToString("yyyy-MM-dd"),
                Amount = amountNet, TaxAmount = vat, TotalAmount = total, PaidAmount = paidImmediately ? total : 0m,
                PaymentStatus = paidImmediately ? "Paid" : "Unpaid", ReferenceNumber = "EXP-" + eid
            };

            int debitAcc = borneBy == "Owner" ? 201 : 501;
            int creditAcc = paidImmediately ? 101 : 205;
            var jv = PostJournalInternal(1, exp.ExpenseDate, "إثبات مصروف " + catAr + " (" + borneBy + ")", "Expense", eid, ccId, new[]
            {
                new JournalLineSpec { AccountId = debitAcc, CostCenterId = ccId, Debit = total, Notes = catAr },
                new JournalLineSpec { AccountId = creditAcc, CostCenterId = ccId, Credit = total, Notes = paidImmediately ? "سداد فوري" : "ذمم الموردين" }
            });
            exp.JournalEntryId = jv.JournalId;
            _store.Db.Expenses.Insert(0, exp);
            return exp;
        }

        private HttpResponseData HandleCreateExpense(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant", "Operator", "PropertyManager")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            lock (_store.SyncRoot)
            {
                var exp = CreateExpenseInternal(s,
                    GetInt(b, "propertyId") > 0 ? (int?)GetInt(b, "propertyId") : null,
                    null, null,
                    GetInt(b, "vendorId") > 0 ? (int?)GetInt(b, "vendorId") : null,
                    GetStr(b, "categoryNameAr", "مصروف تشغيلي"),
                    GetStr(b, "borneBy", "Owner"),
                    GetDec(b, "amount"),
                    GetBool(b, "paidImmediately", false));
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, expense = exp });
            }
        }

        private HttpResponseData HandleGetVendorPayments(SessionInfo s)
        {
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, vendorPayments = _store.Db.VendorPayments }); }
        }

        private HttpResponseData HandleCreateVendorPayment(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "سداد الموردين متاح للمحاسب والمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int expId = GetInt(b, "expenseId");
            decimal amt = GetDec(b, "amount");
            if (expId <= 0 || amt <= 0) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "المصروف والمبلغ مطلوبان" });

            lock (_store.SyncRoot)
            {
                var exp = _store.Db.Expenses.FirstOrDefault(e => e.ExpenseId == expId);
                if (exp == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "المصروف غير موجود" });
                decimal rem = exp.TotalAmount - exp.PaidAmount;
                if (amt > rem) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "المبلغ يتجاوز المتبقي للمورد (" + rem + ")" });

                int vpid = _store.NextId();
                var vp = new VendorPayment
                {
                    VendorPaymentId = vpid, CompanyId = s.CompanyId, BranchId = exp.BranchId, VendorId = exp.VendorId ?? 1,
                    VoucherNo = "PV-2026-" + vpid, PaymentDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    Amount = amt, PaymentMethod = GetStr(b, "paymentMethod", "BankTransfer"), BankAccountId = 1,
                    ReferenceNo = GetStr(b, "referenceNo", "VND-TRF-" + vpid),
                    Allocations = new List<VendorPaymentAllocation> { new VendorPaymentAllocation { AllocationId = _store.NextId(), VendorPaymentId = vpid, ExpenseId = expId, AllocatedAmount = amt } }
                };
                exp.PaidAmount += amt;
                exp.PaymentStatus = exp.PaidAmount >= exp.TotalAmount ? "Paid" : "PartiallyPaid";

                var bank = _store.Db.BankAccounts.FirstOrDefault(bk => bk.BankAccountId == 1);
                if (bank != null) bank.CurrentBalance -= amt;

                var jv = PostJournalInternal(exp.BranchId, DateTime.Today.ToString("yyyy-MM-dd"), "سداد للمورد " + vp.VoucherNo, "VendorPayment", vpid, null, new[]
                {
                    new JournalLineSpec { AccountId = 205, Debit = amt, Notes = "سداد ذمم المورد" },
                    new JournalLineSpec { AccountId = 101, Credit = amt, Notes = "البنك" }
                });
                vp.JournalEntryId = jv.JournalId;
                _store.Db.VendorPayments.Insert(0, vp);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, vendorPayment = vp, expense = exp });
            }
        }

        private HttpResponseData HandleGetOwnerStatements(SessionInfo s)
        {
            if (s.RoleCode == "PropertyManager") return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "كشوف الملاك غير متاحة لمدير العقار" });
            lock (_store.SyncRoot)
            {
                var list = _store.Db.OwnerStatements.Select(st =>
                {
                    var ow = _store.Db.Owners.FirstOrDefault(o => o.OwnerId == st.OwnerId);
                    var pr = st.PropertyId.HasValue ? _store.Db.Properties.FirstOrDefault(p => p.PropertyId == st.PropertyId.Value) : null;
                    return new
                    {
                        st.StatementId, st.StatementNo, st.OwnerId, ownerNameAr = ow != null ? ow.FullNameAr : "",
                        st.PropertyId, propertyNameAr = pr != null ? pr.PropertyNameAr : "الكل",
                        st.PeriodStart, st.PeriodEnd, st.GrossCollectedRevenue, st.OwnerBorneExpenses,
                        st.ManagementFeeDeducted, st.ManagementFeeVat, st.NetPayableToOwner,
                        st.PayoutStatus, st.PaidDate, st.TransferReference, st.RowVersion
                    };
                }).ToList();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, statements = list });
            }
        }

        private HttpResponseData HandleGenerateOwnerStatement(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int ownerId = GetInt(b, "ownerId");
            int? propId = GetInt(b, "propertyId") > 0 ? (int?)GetInt(b, "propertyId") : null;
            string pStart = GetStr(b, "periodStart", DateTime.Today.AddDays(-30).ToString("yyyy-MM-dd"));
            string pEnd = GetStr(b, "periodEnd", DateTime.Today.ToString("yyyy-MM-dd"));

            lock (_store.SyncRoot)
            {
                var owner = _store.Db.Owners.FirstOrDefault(o => o.OwnerId == ownerId);
                if (owner == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "المالك غير موجود" });

                var shares = _store.Db.PropertyOwners.Where(po => po.OwnerId == ownerId && (!propId.HasValue || po.PropertyId == propId.Value)).ToList();
                decimal grossShare = 0m;
                decimal expShare = 0m;

                foreach (var sh in shares)
                {
                    var prop = _store.Db.Properties.FirstOrDefault(p => p.PropertyId == sh.PropertyId);
                    if (prop == null || prop.OwnershipMode != "Managed") continue;
                    var unitIds = new HashSet<int>(_store.Db.Units.Where(u => u.PropertyId == sh.PropertyId).Select(u => u.UnitId));
                    var cIds = new HashSet<int>(_store.Db.Contracts.Where(c => unitIds.Contains(c.UnitId)).Select(c => c.ContractId));
                    decimal propCollected = _store.Db.Invoices.Where(i => cIds.Contains(i.ContractId)).Sum(i => Math.Round(i.PaidAmount / 1.15m, 2)); // Net of VAT
                    decimal propOwnerExp = _store.Db.Expenses.Where(e => e.PropertyId == sh.PropertyId && e.BorneBy == "Owner").Sum(e => e.TotalAmount);

                    grossShare += Math.Round(propCollected * sh.OwnershipPercentage / 100m, 2);
                    expShare += Math.Round(propOwnerExp * sh.OwnershipPercentage / 100m, 2);
                }

                decimal mgmtFee = owner.ManagementFeeType == "Fixed" ? owner.ManagementFeeValue : Math.Round(grossShare * owner.ManagementFeeValue / 100m, 2);
                decimal mgmtVat = Math.Round(mgmtFee * 0.15m, 2);
                decimal netPayable = grossShare - expShare - mgmtFee - mgmtVat;

                int stId = _store.NextId();
                var st = new OwnerStatement
                {
                    StatementId = stId, CompanyId = s.CompanyId, BranchId = 1, OwnerId = ownerId, PropertyId = propId,
                    StatementNo = "OWN-ST-" + stId, PeriodStart = pStart, PeriodEnd = pEnd,
                    GrossCollectedRevenue = grossShare, OwnerBorneExpenses = expShare,
                    ManagementFeeDeducted = mgmtFee, ManagementFeeVat = mgmtVat,
                    NetPayableToOwner = netPayable, PayoutStatus = "Draft"
                };
                _store.Db.OwnerStatements.Insert(0, st);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, statement = st });
            }
        }

        private HttpResponseData HandlePayoutOwnerStatement(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "اعتماد وصرف مستحقات الملاك متاح للمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int stId = GetInt(b, "statementId");
            lock (_store.SyncRoot)
            {
                var st = _store.Db.OwnerStatements.FirstOrDefault(x => x.StatementId == stId);
                if (st == null || st.PayoutStatus == "Paid") return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الكشف غير متاح للصرف" });

                st.PayoutStatus = "Paid";
                st.PaidDate = DateTime.Today.ToString("yyyy-MM-dd");
                st.BankAccountId = 1;
                st.TransferReference = GetStr(b, "transferReference", "WIRE-" + stId);
                st.RowVersion++;

                if (st.ManagementFeeDeducted > 0)
                {
                    PostJournalInternal(1, st.PaidDate, "استحقاق أتعاب إدارة كشف " + st.StatementNo, "OwnerStatement", st.StatementId, null, new[]
                    {
                        new JournalLineSpec { AccountId = 201, Debit = st.ManagementFeeDeducted + st.ManagementFeeVat, Notes = "خصم أتعاب الإدارة من جاري المالك" },
                        new JournalLineSpec { AccountId = 402, Credit = st.ManagementFeeDeducted, Notes = "إيرادات أتعاب الإدارة" },
                        new JournalLineSpec { AccountId = 204, Credit = st.ManagementFeeVat, Notes = "ضريبة أتعاب الإدارة" }
                    });
                }

                if (st.NetPayableToOwner > 0)
                {
                    var bank = _store.Db.BankAccounts.FirstOrDefault(bk => bk.BankAccountId == 1);
                    if (bank != null) bank.CurrentBalance -= st.NetPayableToOwner;
                    var jv = PostJournalInternal(1, st.PaidDate, "تحويل مستحقات المالك كشف " + st.StatementNo, "OwnerStatement", st.StatementId, null, new[]
                    {
                        new JournalLineSpec { AccountId = 201, Debit = st.NetPayableToOwner, Notes = "تصفية جاري المالك" },
                        new JournalLineSpec { AccountId = 101, Credit = st.NetPayableToOwner, Notes = "حوالة بنكية " + st.TransferReference }
                    });
                    st.JournalEntryId = jv.JournalId;
                }

                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, statement = st });
            }
        }

        private class JournalLineSpec { public int AccountId; public int? CostCenterId; public decimal Debit; public decimal Credit; public string Notes; }

        private JournalEntry PostJournalInternal(int branchId, string date, string desc, string refType, int refId, int? defaultCc, JournalLineSpec[] lines)
        {
            int jid = _store.NextId();
            var jv = new JournalEntry
            {
                JournalId = jid, CompanyId = 1, BranchId = branchId, FiscalPeriodId = 1,
                JournalNo = "JV-2026-" + jid, JournalDate = date, Description = desc,
                ReferenceType = refType, ReferenceId = refId, Posted = true
            };
            foreach (var l in lines)
            {
                jv.Details.Add(new JournalDetail
                {
                    JournalDetailId = _store.NextId(), AccountId = l.AccountId, CostCenterId = l.CostCenterId ?? defaultCc,
                    CurrencyId = 1, ExchangeRate = 1m, ForeignDebit = l.Debit, ForeignCredit = l.Credit,
                    Debit = l.Debit, Credit = l.Credit, Notes = l.Notes
                });
            }
            _store.Db.JournalEntries.Insert(0, jv);
            return jv;
        }

        private HttpResponseData HandleAccountingOverview(SessionInfo s)
        {
            if (s.RoleCode == "PropertyManager") return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            lock (_store.SyncRoot)
            {
                var trial = _store.Db.Accounts.Select(a =>
                {
                    decimal dr = _store.Db.JournalEntries.SelectMany(j => j.Details).Where(d => d.AccountId == a.AccountId).Sum(d => d.Debit);
                    decimal cr = _store.Db.JournalEntries.SelectMany(j => j.Details).Where(d => d.AccountId == a.AccountId).Sum(d => d.Credit);
                    return new { a.AccountId, a.AccountCode, a.AccountNameAr, a.AccountNameEn, a.AccountType, totalDebit = dr, totalCredit = cr, balance = dr - cr };
                }).ToList();

                decimal vatOutput = _store.Db.Invoices.Sum(i => i.TaxAmount) - _store.Db.CreditNotes.Sum(cn => cn.TaxAmount);
                decimal vatInput = _store.Db.Expenses.Where(e => e.BorneBy == "Company").Sum(e => e.TaxAmount);

                return SimpleHttpServer.JsonResponse(200, new
                {
                    ok = true,
                    trialBalance = trial,
                    journals = _store.Db.JournalEntries.Take(40).ToList(),
                    bankAccounts = _store.Db.BankAccounts,
                    reconciliations = _store.Db.BankReconciliations,
                    deferredRevenues = _store.Db.DeferredRevenues,
                    costCenters = _store.Db.CostCenters,
                    vatSummary = new { vatOutput = vatOutput, vatInput = vatInput, netVatPayable = vatOutput - vatInput }
                });
            }
        }

        private HttpResponseData HandleBankReconcile(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "المطابقة البنكية للمحاسب والمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int bankId = GetInt(b, "bankAccountId", 1);
            decimal stmtBal = GetDec(b, "statementClosingBalance");

            lock (_store.SyncRoot)
            {
                var bank = _store.Db.BankAccounts.FirstOrDefault(bk => bk.BankAccountId == bankId);
                if (bank == null) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الحساب غير موجود" });
                var rec = new BankReconciliation
                {
                    ReconciliationId = _store.NextId(), CompanyId = s.CompanyId, BranchId = bank.BranchId, BankAccountId = bankId,
                    StatementDate = DateTime.Today.ToString("yyyy-MM-dd"), StatementClosingBalance = stmtBal,
                    BookClosingBalance = bank.CurrentBalance, DifferenceAmount = stmtBal - bank.CurrentBalance,
                    Status = (stmtBal == bank.CurrentBalance) ? "Reconciled" : "VarianceDetected", ReconciledByUserId = s.UserId
                };
                _store.Db.BankReconciliations.Insert(0, rec);
                _store.Save();
                return SimpleHttpServer.JsonResponse(201, new { ok = true, reconciliation = rec });
            }
        }

        private HttpResponseData HandleRecognizeDeferred(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin", "Accountant")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            int id = GetInt(b, "deferredScheduleId");
            lock (_store.SyncRoot)
            {
                var df = _store.Db.DeferredRevenues.FirstOrDefault(x => x.DeferredScheduleId == id);
                if (df == null || df.Status == "Recognized") return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "الدفعة غير متاحة للاعتراف" });
                df.Status = "Recognized";
                var jv = PostJournalInternal(1, DateTime.Today.ToString("yyyy-MM-dd"), "اعتراف شهري بالإيراد المؤجل للشهر " + df.RecognitionMonth, "DeferredRev", df.DeferredScheduleId, 2, new[]
                {
                    new JournalLineSpec { AccountId = 206, CostCenterId = 2, Debit = df.RecognizedAmount, Notes = "تخفيض الإيراد المؤجل" },
                    new JournalLineSpec { AccountId = 401, CostCenterId = 2, Credit = df.RecognizedAmount, Notes = "إيراد إيجار مكتسب" }
                });
                df.JournalEntryId = jv.JournalId;
                _store.Save();
                return SimpleHttpServer.JsonResponse(200, new { ok = true, deferred = df });
            }
        }

        private HttpResponseData HandleGetAuditLogs(SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "سجل التدقيق متاح للمدير العام فقط" });
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, logs = _store.Db.AuditLogs.Take(100).ToList() }); }
        }

        private HttpResponseData HandleGetBackups(SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "إدارة النسخ الاحتياطي للمدير العام فقط" });
            lock (_store.SyncRoot) { return SimpleHttpServer.JsonResponse(200, new { ok = true, schedules = _store.Db.BackupSchedules, logs = _store.Db.BackupLogs }); }
        }

        private HttpResponseData HandleRunBackup(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "تشغيل النسخ الاحتياطي للمدير العام فقط" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            string bType = GetStr(b, "backupType", "ManualOnDemand");
            lock (_store.SyncRoot)
            {
                var log = _store.CreateRealBackup(bType, null, s.UserId);
                return SimpleHttpServer.JsonResponse(201, new { ok = true, backup = log });
            }
        }

        private HttpResponseData HandleVerifyBackup(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            var b = SimpleHttpServer.ParseJsonObject(req.Body);
            long logId = GetInt(b, "backupLogId");
            lock (_store.SyncRoot)
            {
                var log = _store.Db.BackupLogs.FirstOrDefault(x => x.BackupLogId == logId);
                if (log == null || !File.Exists(log.FilePath)) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "ملف النسخة الاحتياطية غير موجود" });
                var actualHash = DataStore.ComputeSha256(File.ReadAllBytes(log.FilePath));
                bool zipValid = false;
                using (var z = ZipFile.OpenRead(log.FilePath))
                {
                    zipValid = z.GetEntry("erp_database.json") != null;
                }
                if (actualHash == log.ChecksumSHA256 && zipValid)
                {
                    log.IsVerifiedRestore = true;
                    _store.Save();
                    return SimpleHttpServer.JsonResponse(200, new { ok = true, verified = true, sha256 = actualHash, backup = log });
                }
                return SimpleHttpServer.JsonResponse(500, new { ok = false, error = "فشل التحقق من بصمة SHA-256" });
            }
        }

        private HttpResponseData HandleDownloadBackup(HttpRequestContext req, SessionInfo s)
        {
            if (!RequireRoles(s, "Admin")) return SimpleHttpServer.JsonResponse(403, new { ok = false, error = "غير مصرح" });
            string idStr;
            if (!req.Query.TryGetValue("id", out idStr)) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "id required" });
            long logId;
            long.TryParse(idStr, out logId);
            lock (_store.SyncRoot)
            {
                var log = _store.Db.BackupLogs.FirstOrDefault(x => x.BackupLogId == logId);
                if (log == null || !File.Exists(log.FilePath)) return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "الملف غير موجود" });
                return SimpleHttpServer.FileResponse(log.FileName, "application/zip", File.ReadAllBytes(log.FilePath));
            }
        }

        private HttpResponseData HandlePortalSummary(SessionInfo s)
        {
            if (!s.IsPortal) return SimpleHttpServer.JsonResponse(400, new { ok = false, error = "Portal users only" });
            lock (_store.SyncRoot)
            {
                if (s.PortalOwnerId.HasValue)
                {
                    int oid = s.PortalOwnerId.Value;
                    var shares = _store.Db.PropertyOwners.Where(po => po.OwnerId == oid).ToList();
                    var pIds = shares.Select(sh => sh.PropertyId).ToList();
                    var props = _store.Db.Properties.Where(p => pIds.Contains(p.PropertyId)).ToList();
                    var units = _store.Db.Units.Where(u => pIds.Contains(u.PropertyId)).ToList();
                    var stmts = _store.Db.OwnerStatements.Where(st => st.OwnerId == oid).ToList();
                    return SimpleHttpServer.JsonResponse(200, new { ok = true, portalType = "Owner", properties = props, units = units, statements = stmts, shares = shares });
                }
                else if (s.PortalCustomerId.HasValue)
                {
                    int cid = s.PortalCustomerId.Value;
                    var contracts = _store.Db.Contracts.Where(c => c.CustomerId == cid).ToList();
                    var invoices = _store.Db.Invoices.Where(i => i.CustomerId == cid).ToList();
                    var maint = _store.Db.MaintenanceRequests.Where(m => m.CustomerId == cid).ToList();
                    return SimpleHttpServer.JsonResponse(200, new { ok = true, portalType = "Customer", contracts = contracts, invoices = invoices, maintenance = maint });
                }
                return SimpleHttpServer.JsonResponse(404, new { ok = false, error = "Portal profile not found" });
            }
        }
    }
}
