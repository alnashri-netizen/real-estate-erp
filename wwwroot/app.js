// Real Estate ERP V3.0 — Bilingual (AR/EN) Interactive Frontend
const state = {
  token: localStorage.getItem("erp_token") || "",
  user: null,
  lang: localStorage.getItem("erp_lang") || "ar",
  loginMode: "erp",
  activeTab: "dashboard",
  cache: {}
};

const I18N = {
  ar: {
    appTitle: "نظام إدارة الأملاك والعقارات المؤسسي",
    loginSubtitle: "منصة موحدة للتشغيل العقاري، المحاسبة المزدوجة، ZATCA المرحلة الثانية، ومنصة إيجار",
    erpLogin: "دخول الموظفين (ERP)",
    portalLogin: "البوابة الذاتية (ملاك / مستأجرين)",
    username: "اسم المستخدم",
    password: "كلمة المرور",
    signIn: "تسجيل الدخول",
    quickDemo: "حسابات تجريبية جاهزة (اضغط للدخول الفوري — كلمة المرور 123456):",
    brandShort: "أملاك ERP",
    alertsTitle: "التنبيهات المؤتمتة",
    refreshAlerts: "فحص الآن",
    logout: "خروج",
    nav_dashboard: "📊 لوحة التحكم",
    nav_owners: "👑 الملاك والكشوف",
    nav_properties: "🏢 العقارات والوحدات",
    nav_customers: "👥 العملاء والولاء",
    nav_contracts: "📝 الحجوزات والعقود",
    nav_finance: "💳 الفواتير والتحصيل",
    nav_maintenance: "🔧 الصيانة والموردين",
    nav_accounting: "📒 المحاسبة والبنوك",
    nav_backup: "🛡️ النسخ الاحتياطي والتدقيق",
    nav_portal: "🌐 البوابة الذاتية",
    sar: "ر.س"
  },
  en: {
    appTitle: "Real Estate & Property Management ERP",
    loginSubtitle: "Unified Platform for Property Operations, Double-Entry GL, ZATCA Phase 2 & Ejar",
    erpLogin: "Staff Login (ERP)",
    portalLogin: "Self-Service Portal (Owner / Tenant)",
    username: "Username",
    password: "Password",
    signIn: "Sign In",
    quickDemo: "Ready Demo Accounts (Click for instant login — Password: 123456):",
    brandShort: "Amlak ERP",
    alertsTitle: "Automated Alerts",
    refreshAlerts: "Scan Now",
    logout: "Logout",
    nav_dashboard: "📊 Dashboard",
    nav_owners: "👑 Owners & Statements",
    nav_properties: "🏢 Properties & Units",
    nav_customers: "👥 Customers & Loyalty",
    nav_contracts: "📝 Reservations & Contracts",
    nav_finance: "💳 Invoices & Collections",
    nav_maintenance: "🔧 Maintenance & Vendors",
    nav_accounting: "📒 Accounting & Banks",
    nav_backup: "🛡️ Backups & Audit",
    nav_portal: "🌐 Self-Service Portal",
    sar: "SAR"
  }
};

function t(key) {
  return (I18N[state.lang] && I18N[state.lang][key]) || key;
}

function esc(val) {
  if (val === null || val === undefined) return "";
  return String(val)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function fmtMoney(n) {
  const num = Number(n || 0);
  return num.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + " " + t("sar");
}

function toast(msg, type = "info") {
  const box = document.getElementById("toast-box");
  const el = document.createElement("div");
  el.className = "toast " + type;
  el.textContent = msg;
  box.appendChild(el);
  setTimeout(() => el.remove(), 4200);
}

function applyLanguage() {
  const isEn = state.lang === "en";
  document.documentElement.lang = isEn ? "en" : "ar";
  document.documentElement.dir = isEn ? "ltr" : "rtl";
  document.querySelectorAll("[data-i18n]").forEach(el => {
    const k = el.getAttribute("data-i18n");
    if (I18N[state.lang][k]) el.textContent = I18N[state.lang][k];
  });
  const otherLabel = isEn ? "العربية (RTL)" : "English (LTR)";
  const l1 = document.getElementById("login-lang-label");
  const l2 = document.getElementById("topbar-lang-label");
  if (l1) l1.textContent = otherLabel;
  if (l2) l2.textContent = isEn ? "العربية" : "English";
}

async function toggleLanguage() {
  state.lang = state.lang === "ar" ? "en" : "ar";
  localStorage.setItem("erp_lang", state.lang);
  applyLanguage();
  if (state.token) {
    try {
      await api("/api/preferences", "POST", { languageCode: state.lang });
    } catch {}
    renderSidebar();
    loadTab(state.activeTab);
  }
}

async function api(path, method = "GET", body = null) {
  const opts = {
    method,
    headers: { "Content-Type": "application/json" }
  };
  if (state.token) opts.headers["Authorization"] = "Bearer " + state.token;
  if (body !== null) opts.body = JSON.stringify(body);
  const res = await fetch(path, opts);
  const data = await res.json();
  if (!res.ok || !data.ok) {
    throw new Error(data.error || ("HTTP " + res.status));
  }
  return data;
}

function switchLoginMode(mode) {
  state.loginMode = mode;
  document.getElementById("tab-erp-login").classList.toggle("active", mode === "erp");
  document.getElementById("tab-portal-login").classList.toggle("active", mode === "portal");
}

async function quickLogin(u, p, mode) {
  switchLoginMode(mode);
  document.getElementById("login-user").value = u;
  document.getElementById("login-pass").value = p;
  await doLogin(u, p, mode);
}

async function submitLogin(e) {
  e.preventDefault();
  const u = document.getElementById("login-user").value.trim();
  const p = document.getElementById("login-pass").value;
  await doLogin(u, p, state.loginMode);
}

async function doLogin(username, password, mode) {
  try {
    const endpoint = mode === "portal" ? "/api/auth/portal-login" : "/api/auth/login";
    const data = await api(endpoint, "POST", { username, password });
    state.token = data.token;
    state.user = data.user;
    localStorage.setItem("erp_token", state.token);
    enterApp();
    toast((state.lang === "en" ? "Welcome " : "مرحباً ") + (data.user.FullNameAr || data.user.Username), "success");
  } catch (err) {
    toast(err.message, "error");
  }
}

function logout() {
  state.token = "";
  state.user = null;
  localStorage.removeItem("erp_token");
  document.getElementById("app-shell").classList.add("hidden");
  document.getElementById("login-view").classList.remove("hidden");
}

function enterApp() {
  document.getElementById("login-view").classList.add("hidden");
  document.getElementById("app-shell").classList.remove("hidden");
  const u = state.user;
  document.getElementById("role-badge").textContent = u.RoleCode;
  document.getElementById("user-display-name").textContent = state.lang === "en" ? (u.FullNameEn || u.Username) : (u.FullNameAr || u.Username);
  document.getElementById("alerts-wrap").classList.toggle("hidden", !!u.IsPortal);

  renderSidebar();
  state.activeTab = u.IsPortal ? "portal" : "dashboard";
  loadTab(state.activeTab);
}

function getAllowedTabs() {
  const r = state.user ? state.user.RoleCode : "";
  if (state.user && state.user.IsPortal) return ["portal"];
  if (r === "Admin") return ["dashboard", "owners", "properties", "customers", "contracts", "finance", "maintenance", "accounting", "backup"];
  if (r === "Accountant") return ["dashboard", "owners", "contracts", "finance", "maintenance", "accounting"];
  if (r === "Operator") return ["dashboard", "owners", "properties", "customers", "contracts", "finance", "maintenance"];
  if (r === "PropertyManager") return ["dashboard", "properties", "customers", "contracts", "maintenance"];
  return ["dashboard"];
}

function renderSidebar() {
  const nav = document.getElementById("sidebar-nav");
  const tabs = getAllowedTabs();
  nav.innerHTML = tabs.map(tab =>
    `<button class="nav-item ${state.activeTab === tab ? "active" : ""}" onclick="loadTab('${tab}')">${t("nav_" + tab)}</button>`
  ).join("");
}

async function loadTab(tab) {
  state.activeTab = tab;
  renderSidebar();
  document.getElementById("page-title").textContent = t("nav_" + tab);
  const main = document.getElementById("main-content");
  main.innerHTML = `<div class="section-card">${state.lang === "en" ? "Loading..." : "جاري التحميل..."}</div>`;

  try {
    if (tab === "dashboard") await renderDashboard(main);
    else if (tab === "owners") await renderOwners(main);
    else if (tab === "properties") await renderProperties(main);
    else if (tab === "customers") await renderCustomers(main);
    else if (tab === "contracts") await renderContracts(main);
    else if (tab === "finance") await renderFinance(main);
    else if (tab === "maintenance") await renderMaintenance(main);
    else if (tab === "accounting") await renderAccounting(main);
    else if (tab === "backup") await renderBackup(main);
    else if (tab === "portal") await renderPortal(main);
  } catch (err) {
    main.innerHTML = `<div class="section-card"><span class="badge badge-danger">${esc(err.message)}</span></div>`;
  }
}

function openModal(title, html) {
  document.getElementById("modal-title").textContent = title;
  document.getElementById("modal-body").innerHTML = html;
  document.getElementById("modal-overlay").classList.remove("hidden");
}
function closeModal() {
  document.getElementById("modal-overlay").classList.add("hidden");
}

function toggleAlertsPanel() {
  document.getElementById("alerts-panel").classList.toggle("hidden");
}

async function runAlertsCheck() {
  try {
    const res = await api("/api/alerts/run", "POST", {});
    toast((state.lang === "en" ? "Alerts checked. New: " : "تم فحص التنبيهات. جديد: ") + res.generated, "success");
    await loadTab(state.activeTab);
  } catch (err) { toast(err.message, "error"); }
}

function renderAlertsDropdown(alerts) {
  const list = document.getElementById("alerts-list");
  const badge = document.getElementById("alerts-count");
  const unread = (alerts || []).filter(a => !a.IsRead).length;
  badge.textContent = unread;
  if (!alerts || !alerts.length) {
    list.innerHTML = `<div class="alert-item">${state.lang === "en" ? "No alerts" : "لا توجد تنبيهات"}</div>`;
    return;
  }
  list.innerHTML = alerts.map(a => {
    const msg = state.lang === "en" ? a.MessageBodyEn : a.MessageBodyAr;
    return `<div class="alert-item ${a.IsRead ? "" : "unread"}" onclick="openAlertTarget('${esc(a.ReferenceType)}', ${a.NotificationId})">
      <div><strong>${esc(a.AlertStage)}</strong> <span class="mono">${esc(a.SentAt)}</span></div>
      <div>${esc(msg)}</div>
    </div>`;
  }).join("");
}

async function openAlertTarget(refType, notifId) {
  try { await api("/api/alerts/read", "POST", { notificationId: notifId }); } catch {}
  document.getElementById("alerts-panel").classList.add("hidden");
  if (refType === "Contract") loadTab("contracts");
  else if (refType === "Invoice") loadTab("finance");
  else if (refType === "Customer") loadTab("customers");
  else loadTab("dashboard");
}

function statusBadge(st) {
  const map = {
    Vacant: "badge-success", Paid: "badge-success", Cleared: "badge-success", Completed: "badge-success", Success: "badge-success", Active: "badge-success", Refunded: "badge-success", Recognized: "badge-success",
    Occupied: "badge-info", Confirmed: "badge-info", Issued: "badge-info", Assigned: "badge-info", Received: "badge-info",
    Reserved: "badge-warning", Pending: "badge-warning", PartiallyPaid: "badge-warning", Held: "badge-warning", InProgress: "badge-warning", Draft: "badge-gray", Scheduled: "badge-gray",
    Maintenance: "badge-danger", Overdue: "badge-danger", Bounced: "badge-danger", Forfeited: "badge-danger", Credited: "badge-danger"
  };
  return `<span class="badge ${map[st] || "badge-gray"}">${esc(st)}</span>`;
}

// ==================== 1. DASHBOARD ====================
async function renderDashboard(el) {
  const d = await api("/api/dashboard");
  renderAlertsDropdown(d.alerts || []);
  const k = d.kpis;
  const en = state.lang === "en";

  el.innerHTML = `
    <div class="kpi-grid">
      <div class="kpi-card teal"><div class="kpi-label">${en ? "Occupancy Rate" : "نسبة الإشغال"}</div><div class="kpi-value">${k.occupancyRate}%</div><div class="kpi-sub">${k.occupiedUnits} / ${k.totalUnits} ${en ? "Units" : "وحدة"}</div></div>
      <div class="kpi-card green"><div class="kpi-label">${en ? "Total Collected" : "إجمالي المحصل"}</div><div class="kpi-value">${fmtMoney(k.totalCollected)}</div><div class="kpi-sub">${en ? "Collection" : "معدل التحصيل"}: ${k.collectionRate}%</div></div>
      <div class="kpi-card amber"><div class="kpi-label">${en ? "Arrears" : "المتأخرات"}</div><div class="kpi-value">${fmtMoney(k.totalArrears)}</div><div class="kpi-sub">${en ? "Active Contracts" : "عقود نشطة"}: ${k.activeContracts}</div></div>
      <div class="kpi-card"><div class="kpi-label">${en ? "Net Approx Profit" : "صافي الربح التقريبي"}</div><div class="kpi-value">${fmtMoney(k.netProfitApprox)}</div><div class="kpi-sub">${en ? "Expenses" : "المصروفات"}: ${fmtMoney(k.totalExpenses)}</div></div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Branch Performance" : "أداء الفروع"}</h3>
        <button class="btn btn-sm btn-primary" onclick="runAlertsCheck()">🔔 ${en ? "Run Working-Day Alerts Engine" : "تشغيل محرك تنبيهات أيام العمل"}</button>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Branch" : "الفرع"}</th><th>${en ? "Units" : "الوحدات"}</th><th>${en ? "Occupied" : "المشغول"}</th><th>${en ? "Collected" : "المحصل"}</th></tr></thead>
          <tbody>
            ${d.branchPerformance.map(b => `<tr><td>${esc(en ? b.branchNameEn : b.branchNameAr)}</td><td>${b.unitsCount}</td><td>${b.occupied}</td><td>${fmtMoney(b.collected)}</td></tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head"><h3>${en ? "Units Live Status Board" : "لوحة حالات الوحدات الفورية"}</h3></div>
      <div class="units-grid">
        ${d.units.map(u => `
          <div class="unit-tile ${esc(u.UnitStatus)}">
            <div style="display:flex;justify-content:space-between;align-items:center;">
              <strong class="mono">${esc(u.UnitCode)}</strong>
              ${statusBadge(u.UnitStatus)}
            </div>
            <div style="font-size:12.5px;margin-top:6px;">${esc(u.UnitCategory)} | ${u.Area} m²</div>
            <div style="font-size:12px;color:#64748b;margin-top:4px;">${en ? "Monthly" : "شهري"}: ${fmtMoney(u.MonthlyRent)}</div>
          </div>`).join("")}
      </div>
    </div>
  `;
}

// ==================== 2. OWNERS & STATEMENTS ====================
async function renderOwners(el) {
  const en = state.lang === "en";
  const [owData, stData] = await Promise.all([
    api("/api/owners"),
    state.user.RoleCode === "PropertyManager" ? Promise.resolve({ statements: [] }) : api("/api/owner-statements")
  ]);
  const propData = await api("/api/properties");
  state.cache.owners = owData.owners;
  state.cache.properties = propData.properties;

  const isAdmin = state.user.RoleCode === "Admin";
  const canGenStmt = isAdmin || state.user.RoleCode === "Accountant";

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Owners Registry & Shared Ownership (PII Masked)" : "سجل الملاك وحصص الملكية المشتركة (الهوية والآيبان مشفرة)"}</h3>
        <div style="display:flex;gap:8px;">
          ${isAdmin ? `<button class="btn btn-sm btn-primary" onclick="showAddOwnerModal()">+ ${en ? "Add Owner" : "إضافة مالك"}</button>` : ""}
          ${isAdmin ? `<button class="btn btn-sm btn-accent" onclick="showAssignShareModal()">% ${en ? "Assign Property Share" : "ربط حصة عقار"}</button>` : ""}
        </div>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Code" : "الرمز"}</th><th>${en ? "Name" : "الاسم"}</th><th>${en ? "Type" : "النوع"}</th><th>${en ? "ID/CR (Masked)" : "الهوية/السجل"}</th><th>IBAN</th><th>${en ? "Mgmt Fee" : "أتعاب الإدارة"}</th><th>${en ? "Property Shares" : "حصص العقارات"}</th></tr></thead>
          <tbody>
            ${owData.owners.map(o => `<tr>
              <td class="mono">${esc(o.OwnerCode)}</td>
              <td><strong>${esc(en ? o.FullNameEn : o.FullNameAr)}</strong></td>
              <td>${esc(o.OwnerType)}</td>
              <td class="mono">${esc(o.idMasked)}</td>
              <td class="mono">${esc(o.ibanMasked)}</td>
              <td>${o.ManagementFeeValue} (${esc(o.ManagementFeeType)})</td>
              <td>${o.shares.map(s => `<span class="badge badge-info">${esc(s.propertyNameAr)}: ${s.OwnershipPercentage}%</span>`).join(" ")}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Owner Statements & Payouts" : "كشوف حساب وتوزيعات الملاك"}</h3>
        ${canGenStmt ? `<button class="btn btn-sm btn-primary" onclick="showGenStatementModal()">+ ${en ? "Generate Statement" : "توليد كشف حساب مالك"}</button>` : ""}
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Statement #" : "رقم الكشف"}</th><th>${en ? "Owner" : "المالك"}</th><th>${en ? "Period" : "الفترة"}</th><th>${en ? "Gross Revenue" : "الإيراد المحصل"}</th><th>${en ? "Owner Expenses" : "مصروفات المالك"}</th><th>${en ? "Mgmt Fee+VAT" : "أتعاب الإدارة+ضريبة"}</th><th>${en ? "Net Payable" : "صافي المستحق"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${(stData.statements || []).map(st => `<tr>
              <td class="mono">${esc(st.StatementNo)}</td>
              <td>${esc(st.ownerNameAr)}</td>
              <td class="mono">${esc(st.PeriodStart)} → ${esc(st.PeriodEnd)}</td>
              <td>${fmtMoney(st.GrossCollectedRevenue)}</td>
              <td>${fmtMoney(st.OwnerBorneExpenses)}</td>
              <td>${fmtMoney(st.ManagementFeeDeducted + st.ManagementFeeVat)}</td>
              <td><strong>${fmtMoney(st.NetPayableToOwner)}</strong></td>
              <td>${statusBadge(st.PayoutStatus)}</td>
              <td>${isAdmin && st.PayoutStatus !== "Paid" ? `<button class="btn btn-xs btn-accent" onclick="payoutStatement(${st.StatementId})">${en ? "Approve & Transfer" : "اعتماد وتحويل"}</button>` : `<span class="mono">${esc(st.TransferReference || "-")}</span>`}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>
  `;
}

function showAddOwnerModal() {
  openModal("إضافة مالك جديد", `
    <form onsubmit="submitOwner(event)">
      <div class="form-group"><label>الاسم الكامل</label><input id="ow-name" required /></div>
      <div class="form-group"><label>النوع</label><select id="ow-type"><option value="Individual">فرد</option><option value="Company">شركة</option><option value="Partnership">شراكة / ورثة</option></select></div>
      <div class="form-group"><label>رقم الهوية / السجل التجاري (سيُشفر AES-256)</label><input id="ow-id" required /></div>
      <div class="form-group"><label>الجوال</label><input id="ow-mob" required /></div>
      <div class="form-group"><label>البنك</label><input id="ow-bank" value="مصرف الراجحي" /></div>
      <div class="form-group"><label>IBAN</label><input id="ow-iban" value="SA0380000000608010167519" /></div>
      <div class="form-group"><label>نسبة أتعاب الإدارة (%)</label><input type="number" step="0.5" id="ow-fee" value="10" /></div>
      <button class="btn btn-primary btn-full">حفظ المالك</button>
    </form>`);
}

async function submitOwner(e) {
  e.preventDefault();
  try {
    await api("/api/owners", "POST", {
      fullNameAr: document.getElementById("ow-name").value,
      ownerType: document.getElementById("ow-type").value,
      idOrReg: document.getElementById("ow-id").value,
      mobile: document.getElementById("ow-mob").value,
      bankName: document.getElementById("ow-bank").value,
      iban: document.getElementById("ow-iban").value,
      managementFeeValue: document.getElementById("ow-fee").value
    });
    closeModal(); toast("تم تسجيل المالك بنجاح", "success"); loadTab("owners");
  } catch (err) { toast(err.message, "error"); }
}

function showAssignShareModal() {
  const propOpts = (state.cache.properties || []).map(p => `<option value="${p.PropertyId}">${esc(p.PropertyNameAr)}</option>`).join("");
  const owOpts = (state.cache.owners || []).map(o => `<option value="${o.OwnerId}">${esc(o.FullNameAr)}</option>`).join("");
  openModal("ربط وتعديل حصة ملكية عقار", `
    <form onsubmit="submitAssignShare(event)">
      <div class="form-group"><label>العقار</label><select id="sh-prop">${propOpts}</select></div>
      <div class="form-group"><label>المالك</label><select id="sh-ow">${owOpts}</select></div>
      <div class="form-group"><label>نسبة التملك (%)</label><input type="number" step="0.01" id="sh-pct" value="50" required /></div>
      <button class="btn btn-primary btn-full">حفظ الحصة</button>
    </form>`);
}

async function submitAssignShare(e) {
  e.preventDefault();
  try {
    await api("/api/property-owners", "POST", {
      propertyId: document.getElementById("sh-prop").value,
      ownerId: document.getElementById("sh-ow").value,
      ownershipPercentage: document.getElementById("sh-pct").value
    });
    closeModal(); toast("تم تحديث حصة الملكية", "success"); loadTab("owners");
  } catch (err) { toast(err.message, "error"); }
}

function showGenStatementModal() {
  const owOpts = (state.cache.owners || []).map(o => `<option value="${o.OwnerId}">${esc(o.FullNameAr)}</option>`).join("");
  openModal("توليد كشف حساب مالك", `
    <form onsubmit="submitGenStatement(event)">
      <div class="form-group"><label>المالك</label><select id="st-ow">${owOpts}</select></div>
      <div class="form-group"><label>من تاريخ</label><input type="date" id="st-from" value="2026-11-01" /></div>
      <div class="form-group"><label>إلى تاريخ</label><input type="date" id="st-to" value="2026-12-31" /></div>
      <button class="btn btn-primary btn-full">احتساب وتوليد الكشف</button>
    </form>`);
}

async function submitGenStatement(e) {
  e.preventDefault();
  try {
    await api("/api/owner-statements/generate", "POST", {
      ownerId: document.getElementById("st-ow").value,
      periodStart: document.getElementById("st-from").value,
      periodEnd: document.getElementById("st-to").value
    });
    closeModal(); toast("تم توليد كشف الحساب", "success"); loadTab("owners");
  } catch (err) { toast(err.message, "error"); }
}

async function payoutStatement(id) {
  try {
    await api("/api/owner-statements/payout", "POST", { statementId: id });
    toast("تم اعتماد الكشف وترحيل القيد المحاسبي للحوالة", "success");
    loadTab("owners");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 3. PROPERTIES, UNITS, SEASONAL & UTILITIES ====================
async function renderProperties(el) {
  const en = state.lang === "en";
  const [pData, uData, sData, rData] = await Promise.all([
    api("/api/properties"),
    api("/api/units"),
    api("/api/seasonal-pricing"),
    api("/api/utility-readings")
  ]);
  state.cache.properties = pData.properties;
  state.cache.units = uData.units;
  const canEdit = state.user.RoleCode === "Admin" || state.user.RoleCode === "Operator";

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Properties Portfolio & Google Maps" : "العقارات والصكوك والموقع الجغرافي"}</h3>
        ${canEdit ? `<button class="btn btn-sm btn-primary" onclick="showAddPropertyModal()">+ ${en ? "Add Property" : "إضافة عقار"}</button>` : ""}
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Code" : "الرمز"}</th><th>${en ? "Name" : "اسم العقار"}</th><th>${en ? "Mode" : "الملكية"}</th><th>${en ? "Type / Activity" : "النوع / النشاط"}</th><th>${en ? "City / District" : "المدينة / الحي"}</th><th>${en ? "Deed #" : "رقم الصك"}</th><th>${en ? "Units" : "الوحدات"}</th><th>Google Maps</th></tr></thead>
          <tbody>
            ${pData.properties.map(p => `<tr>
              <td class="mono">${esc(p.PropertyCode)}</td>
              <td><strong>${esc(en ? p.PropertyNameEn : p.PropertyNameAr)}</strong></td>
              <td>${statusBadge(p.OwnershipMode === "CompanyOwned" ? "Active" : "Pending")} ${esc(p.OwnershipMode)}</td>
              <td>${esc(p.PropertyType)} / ${esc(p.PropertyActivity)}</td>
              <td>${esc(p.City)} - ${esc(p.District)}</td>
              <td class="mono">${esc(p.DeedNumber || "-")}</td>
              <td>${p.unitsCount}</td>
              <td><a href="${esc(p.GoogleMapUrl)}" target="_blank" class="btn btn-xs btn-outline">📍 Map</a></td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Units & Meters (Concurrency RowVersion)" : "الوحدات والعدادات والتسعير"}</h3>
        ${canEdit ? `<button class="btn btn-sm btn-primary" onclick="showAddUnitModal()">+ ${en ? "Add Unit" : "إضافة وحدة"}</button>` : ""}
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Code" : "الكود"}</th><th>${en ? "Property" : "العقار"}</th><th>${en ? "Category" : "الفئة"}</th><th>${en ? "Daily" : "يومي"}</th><th>${en ? "Monthly" : "شهري"}</th><th>${en ? "Annual" : "سنوي"}</th><th>${en ? "Meters (E/W)" : "العدادات"}</th><th>${en ? "Status" : "الحالة"}</th></tr></thead>
          <tbody>
            ${uData.units.map(u => `<tr>
              <td class="mono">${esc(u.UnitCode)}</td>
              <td>${esc(en ? u.propertyNameEn : u.propertyNameAr)}</td>
              <td>${esc(u.UnitCategory)}</td>
              <td>${fmtMoney(u.DailyRate)}</td>
              <td>${fmtMoney(u.MonthlyRent)}</td>
              <td>${fmtMoney(u.AnnualRent)}</td>
              <td class="mono">${esc(u.ElectricityMeterNo)} / ${esc(u.WaterMeterNo)}</td>
              <td>${statusBadge(u.UnitStatus)}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Utility Readings & Auto-Billing + Seasonal Pricing" : "قراءات العدادات والفوترة الآلية + التسعير الموسمي"}</h3>
        <div style="display:flex;gap:8px;">
          <button class="btn btn-sm btn-accent" onclick="showAddUtilityModal()">⚡ ${en ? "Record Meter Reading" : "تسجيل قراءة عداد وفوترة"}</button>
          ${canEdit ? `<button class="btn btn-sm btn-outline" onclick="showAddSeasonModal()">📅 ${en ? "Add Seasonal Rule" : "إضافة قاعدة تسعير موسمي"}</button>` : ""}
        </div>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Unit" : "الوحدة"}</th><th>${en ? "Type" : "النوع"}</th><th>${en ? "Prev -> Curr" : "السابق -> الحالي"}</th><th>${en ? "Consumed" : "الاستهلاك"}</th><th>${en ? "Charge" : "القيمة"}</th><th>${en ? "Billed" : "مفوترة؟"}</th></tr></thead>
          <tbody>
            ${rData.readings.map(r => `<tr>
              <td class="mono">${esc(r.unitCode)}</td><td>${esc(r.UtilityType)}</td>
              <td class="mono">${r.PreviousReading} → ${r.CurrentReading}</td><td>${r.ConsumedUnits}</td>
              <td>${fmtMoney(r.TotalCharge)}</td><td>${r.IsBilled ? `<span class="badge badge-success">INV #${r.InvoiceId}</span>` : statusBadge("Pending")}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
      <div style="margin-top:12px;">
        <strong>${en ? "Active Seasonal Rules:" : "قواعد التسعير الموسمي النشطة:"}</strong>
        ${sData.rules.map(sr => `<span class="badge badge-info" style="margin-inline-start:6px;">${esc(en ? sr.RuleNameEn : sr.RuleNameAr)} (${sr.StartDate}→${sr.EndDate}: +${sr.PercentageAdjustment}%)</span>`).join("")}
      </div>
    </div>
  `;
}

function showAddPropertyModal() {
  openModal("إضافة عقار جديد", `
    <form onsubmit="submitProperty(event)">
      <div class="form-group"><label>اسم العقار (عربي)</label><input id="pr-name" required /></div>
      <div class="form-group"><label>اسم العقار (إنجليزي)</label><input id="pr-name-en" /></div>
      <div class="form-group"><label>نمط الملكية</label><select id="pr-mode"><option value="Managed">مُدار لمالك (Managed)</option><option value="CompanyOwned">مملوك للشركة (CompanyOwned)</option></select></div>
      <div class="form-group"><label>النوع</label><select id="pr-type"><option value="Building">عمارة</option><option value="Villa">فيلا</option><option value="Complex">مجمع</option><option value="CommercialShop">تجاري</option></select></div>
      <div class="form-group"><label>المدينة</label><input id="pr-city" value="الرياض" /></div>
      <div class="form-group"><label>الحي</label><input id="pr-dist" value="الياسمين" /></div>
      <div class="form-group"><label>رقم الصك</label><input id="pr-deed" value="310119001122" /></div>
      <button class="btn btn-primary btn-full">حفظ العقار</button>
    </form>`);
}

async function submitProperty(e) {
  e.preventDefault();
  try {
    await api("/api/properties", "POST", {
      propertyNameAr: document.getElementById("pr-name").value,
      propertyNameEn: document.getElementById("pr-name-en").value,
      ownershipMode: document.getElementById("pr-mode").value,
      propertyType: document.getElementById("pr-type").value,
      city: document.getElementById("pr-city").value,
      district: document.getElementById("pr-dist").value,
      deedNumber: document.getElementById("pr-deed").value
    });
    closeModal(); toast("تمت إضافة العقار مع مركز التكلفة", "success"); loadTab("properties");
  } catch (err) { toast(err.message, "error"); }
}

function showAddUnitModal() {
  const opts = (state.cache.properties || []).map(p => `<option value="${p.PropertyId}">${esc(p.PropertyNameAr)}</option>`).join("");
  openModal("إضافة وحدة عقارية", `
    <form onsubmit="submitUnit(event)">
      <div class="form-group"><label>العقار</label><select id="un-prop">${opts}</select></div>
      <div class="form-group"><label>رقم الوحدة (لا يتكرر داخل العقار)</label><input id="un-no" required /></div>
      <div class="form-group"><label>الفئة</label><input id="un-cat" value="شقة غرفتين" /></div>
      <div class="form-group"><label>الإيجار اليومي</label><input type="number" id="un-day" value="350" /></div>
      <div class="form-group"><label>الإيجار الشهري</label><input type="number" id="un-mon" value="4800" /></div>
      <div class="form-group"><label>الإيجار السنوي</label><input type="number" id="un-ann" value="52000" /></div>
      <div class="form-group"><label>التأمين الافتراضي</label><input type="number" id="un-dep" value="2500" /></div>
      <button class="btn btn-primary btn-full">حفظ الوحدة</button>
    </form>`);
}

async function submitUnit(e) {
  e.preventDefault();
  try {
    await api("/api/units", "POST", {
      propertyId: document.getElementById("un-prop").value,
      unitNumber: document.getElementById("un-no").value,
      unitCategory: document.getElementById("un-cat").value,
      dailyRate: document.getElementById("un-day").value,
      monthlyRent: document.getElementById("un-mon").value,
      annualRent: document.getElementById("un-ann").value,
      defaultDeposit: document.getElementById("un-dep").value
    });
    closeModal(); toast("تمت إضافة الوحدة", "success"); loadTab("properties");
  } catch (err) { toast(err.message, "error"); }
}

function showAddUtilityModal() {
  const opts = (state.cache.units || []).map(u => `<option value="${u.UnitId}">${esc(u.UnitCode)} (${esc(u.UnitStatus)})</option>`).join("");
  openModal("تسجيل قراءة عداد وفوترتها آلياً", `
    <form onsubmit="submitUtility(event)">
      <div class="form-group"><label>الوحدة</label><select id="ut-unit">${opts}</select></div>
      <div class="form-group"><label>نوع العداد</label><select id="ut-type"><option value="Electricity">كهرباء</option><option value="Water">مياه</option></select></div>
      <div class="form-group"><label>القراءة السابقة</label><input type="number" id="ut-prev" value="12450" required /></div>
      <div class="form-group"><label>القراءة الحالية</label><input type="number" id="ut-curr" value="13100" required /></div>
      <div class="form-group"><label>التعرفة لكل وحدة</label><input type="number" step="0.01" id="ut-tar" value="0.30" /></div>
      <button class="btn btn-accent btn-full">حفظ وإصدار فاتورة استهلاك</button>
    </form>`);
}

async function submitUtility(e) {
  e.preventDefault();
  try {
    await api("/api/utility-readings", "POST", {
      unitId: document.getElementById("ut-unit").value,
      utilityType: document.getElementById("ut-type").value,
      previousReading: document.getElementById("ut-prev").value,
      currentReading: document.getElementById("ut-curr").value,
      unitTariff: document.getElementById("ut-tar").value,
      autoBill: true
    });
    closeModal(); toast("تم تسجيل القراءة وإصدار الفاتورة للعقد النشط", "success"); loadTab("properties");
  } catch (err) { toast(err.message, "error"); }
}

function showAddSeasonModal() {
  openModal("إضافة قاعدة تسعير موسمي", `
    <form onsubmit="submitSeason(event)">
      <div class="form-group"><label>اسم الموسم (عربي)</label><input id="sn-ar" value="موسم العيد" required /></div>
      <div class="form-group"><label>تاريخ البداية</label><input type="date" id="sn-start" value="2026-12-10" required /></div>
      <div class="form-group"><label>تاريخ النهاية</label><input type="date" id="sn-end" value="2026-12-25" required /></div>
      <div class="form-group"><label>نسبة الزيادة أو الخصم (%)</label><input type="number" id="sn-pct" value="25" required /></div>
      <button class="btn btn-primary btn-full">حفظ القاعدة</button>
    </form>`);
}

async function submitSeason(e) {
  e.preventDefault();
  try {
    await api("/api/seasonal-pricing", "POST", {
      ruleNameAr: document.getElementById("sn-ar").value,
      startDate: document.getElementById("sn-start").value,
      endDate: document.getElementById("sn-end").value,
      percentageAdjustment: document.getElementById("sn-pct").value
    });
    closeModal(); toast("تمت إضافة التسعير الموسمي", "success"); loadTab("properties");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 4. CUSTOMERS 360 ====================
async function renderCustomers(el) {
  const en = state.lang === "en";
  const data = await api("/api/customers");
  const canCreate = state.user.RoleCode === "Admin" || state.user.RoleCode === "Operator";

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Customers 360° (Loyalty, Blacklist & Confidential Notes)" : "ملف العملاء 360° (الولاء، القائمة السوداء، والملاحظات الداخلية)"}</h3>
        ${canCreate ? `<button class="btn btn-sm btn-primary" onclick="showAddCustomerModal()">+ ${en ? "Add Customer" : "إضافة عميل"}</button>` : ""}
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Code" : "الكود"}</th><th>${en ? "Name" : "الاسم"}</th><th>${en ? "ID (Masked)" : "الهوية"}</th><th>${en ? "ID Expiry" : "انتهاء الهوية"}</th><th>${en ? "Loyalty" : "الولاء"}</th><th>${en ? "Visits / Avg" : "الزيارات / التقييم"}</th><th>${en ? "Blacklist" : "الحظر"}</th><th>${en ? "Actions" : "إجراءات"}</th></tr></thead>
          <tbody>
            ${data.customers.map(c => `<tr>
              <td class="mono">${esc(c.CustomerCode)}</td>
              <td><strong>${esc(en ? (c.FullNameEn || c.FullNameAr) : c.FullNameAr)}</strong><div style="font-size:11px;color:#64748b">${esc(c.Mobile)}</div></td>
              <td class="mono">${esc(c.NationalIdMasked)}</td>
              <td class="mono">${esc(c.IdExpiryDate)}</td>
              <td><span class="badge ${c.LoyaltyTier === "Gold" ? "badge-warning" : (c.LoyaltyTier === "Silver" ? "badge-info" : "badge-gray")}">${esc(c.LoyaltyTier)}</span></td>
              <td>${c.visitsCount} / ⭐ ${c.avgRating || "-"}</td>
              <td>${c.IsBlacklisted ? `<span class="badge badge-danger">محظور: ${esc(c.BlacklistReason)}</span>` : `<span class="badge badge-success">${en ? "Clean" : "سليم"}</span>`}</td>
              <td style="display:flex;gap:6px;flex-wrap:wrap;">
                <button class="btn btn-xs btn-outline" onclick="showNoteModal(${c.CustomerId}, '${esc(c.FullNameAr)}')">📝 (${c.notes.length})</button>
                ${canCreate ? `<button class="btn btn-xs ${c.IsBlacklisted ? "btn-accent" : "btn-danger"}" onclick="toggleBlacklist(${c.CustomerId}, ${!c.IsBlacklisted})">${c.IsBlacklisted ? (en ? "Unblock" : "رفع الحظر") : (en ? "Blacklist" : "حظر")}</button>` : ""}
              </td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>`;
}

function showAddCustomerModal() {
  openModal("إضافة عميل جديد", `
    <form onsubmit="submitCustomer(event)">
      <div class="form-group"><label>الاسم الكامل</label><input id="cu-name" required /></div>
      <div class="form-group"><label>رقم الهوية (سيُشفر PII)</label><input id="cu-nid" required /></div>
      <div class="form-group"><label>تاريخ انتهاء الهوية</label><input type="date" id="cu-exp" value="2028-05-01" /></div>
      <div class="form-group"><label>الجوال</label><input id="cu-mob" required /></div>
      <button class="btn btn-primary btn-full">حفظ العميل</button>
    </form>`);
}

async function submitCustomer(e) {
  e.preventDefault();
  try {
    await api("/api/customers", "POST", {
      fullNameAr: document.getElementById("cu-name").value,
      nationalId: document.getElementById("cu-nid").value,
      idExpiryDate: document.getElementById("cu-exp").value,
      mobile: document.getElementById("cu-mob").value
    });
    closeModal(); toast("تم تسجيل العميل", "success"); loadTab("customers");
  } catch (err) { toast(err.message, "error"); }
}

async function toggleBlacklist(id, blk) {
  const reason = blk ? prompt("سبب الإدراج في القائمة السوداء:", "تأخر متكرر في السداد") : "";
  if (blk && reason === null) return;
  try {
    await api("/api/customers/blacklist", "POST", { customerId: id, isBlacklisted: blk, reason });
    toast("تم تحديث حالة القائمة السوداء", "success");
    loadTab("customers");
  } catch (err) { toast(err.message, "error"); }
}

function showNoteModal(cid, name) {
  openModal("ملاحظة داخلية سرية — " + name, `
    <form onsubmit="submitNote(event, ${cid})">
      <div class="form-group"><label>الأهمية</label><select id="nt-sev"><option value="Info">معلومة</option><option value="Alert">تنبيه</option><option value="Warning">تحذير</option></select></div>
      <div class="form-group"><label>نص الملاحظة (لا يظهر للعميل)</label><textarea id="nt-txt" rows="3" required></textarea></div>
      <button class="btn btn-primary btn-full">حفظ الملاحظة</button>
    </form>`);
}

async function submitNote(e, cid) {
  e.preventDefault();
  try {
    await api("/api/customers/notes", "POST", {
      customerId: cid,
      severity: document.getElementById("nt-sev").value,
      noteText: document.getElementById("nt-txt").value
    });
    closeModal(); toast("تم حفظ الملاحظة الداخلية", "success"); loadTab("customers");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 5. RESERVATIONS & CONTRACTS ====================
async function renderContracts(el) {
  const en = state.lang === "en";
  const [cData, rData, uData, cuData] = await Promise.all([
    api("/api/contracts"), api("/api/reservations"), api("/api/units"), api("/api/customers")
  ]);
  state.cache.units = uData.units;
  state.cache.customers = cuData.customers;
  const canManage = state.user.RoleCode === "Admin" || state.user.RoleCode === "Operator";

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Preliminary Reservations (Overlap Protection)" : "الحجوزات المبدئية (مع فحص منع التداخل)"}</h3>
        ${canManage ? `<button class="btn btn-sm btn-accent" onclick="showNewReservationModal()">+ ${en ? "New Reservation" : "حجز مبدئي جديد"}</button>` : ""}
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Res #" : "رقم الحجز"}</th><th>${en ? "Unit" : "الوحدة"}</th><th>${en ? "Customer" : "العميل"}</th><th>${en ? "Dates" : "الفترة"}</th><th>${en ? "Deposit" : "العربون"}</th><th>${en ? "Expires" : "الصلاحية"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${rData.reservations.map(r => `<tr>
              <td class="mono">${esc(r.ReservationNo)}</td><td class="mono">${esc(r.unitCode)}</td><td>${esc(r.customerNameAr)}</td>
              <td class="mono">${esc(r.StartDate)} → ${esc(r.EndDate)}</td><td>${fmtMoney(r.ReservationAmount)}</td>
              <td class="mono">${esc(r.HoldExpiresAt)}</td><td>${statusBadge(r.Status)}</td>
              <td>${canManage && (r.Status === "Confirmed" || r.Status === "Pending") ? `<button class="btn btn-xs btn-primary" onclick="convertRes(${r.ReservationId})">${en ? "Convert to Contract" : "تحويل لعقد"}</button>` : "-"}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Contracts Lifecycle (Ejar, Renewal & CheckOut)" : "العقود (إيجار، التجديد، والإغلاق بالتقييم وتقرير الخروج)"}</h3>
        ${canManage ? `<button class="btn btn-sm btn-primary" onclick="showNewContractModal()">+ ${en ? "New Contract" : "إنشاء عقد جديد"}</button>` : ""}
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Contract #" : "رقم العقد"}</th><th>${en ? "Unit / Property" : "الوحدة / العقار"}</th><th>${en ? "Customer" : "المستأجر"}</th><th>Ejar</th><th>${en ? "Period" : "المدة"}</th><th>${en ? "Total (incl. VAT)" : "الإجمالي+ضريبة"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Actions" : "إجراءات"}</th></tr></thead>
          <tbody>
            ${cData.contracts.map(c => `<tr>
              <td class="mono">${esc(c.ContractNo)}${c.ParentContractId ? `<div><span class="badge badge-info">تمديد #${c.ParentContractId}</span></div>` : ""}</td>
              <td><strong class="mono">${esc(c.unitCode)}</strong><div style="font-size:11px;color:#64748b">${esc(c.propertyNameAr)}</div></td>
              <td>${esc(c.customerNameAr)}</td>
              <td class="mono">${esc(c.EjarContractNo || "-")}</td>
              <td class="mono">${esc(c.StartDate)} → ${esc(c.EndDate)} (${c.DurationDays}d)</td>
              <td><strong>${fmtMoney(c.ContractAmount)}</strong></td>
              <td>${statusBadge(c.ContractStatus)} ${c.CheckoutRating ? `⭐${c.CheckoutRating}` : ""}</td>
              <td style="display:flex;gap:6px;flex-wrap:wrap;">
                ${canManage && c.ContractStatus === "Active" ? `<button class="btn btn-xs btn-accent" onclick="renewContract(${c.ContractId})">${en ? "Renew" : "تجديد"}</button>` : ""}
                ${c.ContractStatus === "Active" ? `<button class="btn btn-xs btn-danger" onclick="showCloseContractModal(${c.ContractId}, '${esc(c.ContractNo)}')">${en ? "Close" : "إغلاق وتقييم"}</button>` : ""}
              </td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>`;
}

function showNewReservationModal() {
  const uOpts = (state.cache.units || []).map(u => `<option value="${u.UnitId}">${esc(u.UnitCode)} (${esc(u.UnitStatus)})</option>`).join("");
  const cOpts = (state.cache.customers || []).map(c => `<option value="${c.CustomerId}">${esc(c.FullNameAr)} (${esc(c.LoyaltyTier)})</option>`).join("");
  openModal("تسجيل حجز مبدئي (يفحص التداخل تلقائياً)", `
    <form onsubmit="submitReservation(event)">
      <div class="form-group"><label>الوحدة</label><select id="rs-unit">${uOpts}</select></div>
      <div class="form-group"><label>العميل</label><select id="rs-cust">${cOpts}</select></div>
      <div class="form-group"><label>تاريخ البداية</label><input type="date" id="rs-start" value="2026-12-20" required /></div>
      <div class="form-group"><label>تاريخ النهاية</label><input type="date" id="rs-end" value="2027-01-19" required /></div>
      <div class="form-group"><label>مبلغ العربون</label><input type="number" id="rs-amt" value="1000" /></div>
      <button class="btn btn-accent btn-full">تأكيد الحجز وترحيل قيد العربون</button>
    </form>`);
}

async function submitReservation(e) {
  e.preventDefault();
  try {
    await api("/api/reservations", "POST", {
      unitId: document.getElementById("rs-unit").value,
      customerId: document.getElementById("rs-cust").value,
      startDate: document.getElementById("rs-start").value,
      endDate: document.getElementById("rs-end").value,
      reservationAmount: document.getElementById("rs-amt").value
    });
    closeModal(); toast("تم تسجيل الحجز المبدئي بنجاح", "success"); loadTab("contracts");
  } catch (err) { toast(err.message, "error"); }
}

async function convertRes(id) {
  try {
    await api("/api/reservations/convert", "POST", { reservationId: id, ejarContractNo: "EJAR-" + id });
    toast("تم تحويل الحجز إلى عقد نشط مع فاتورة ZATCA وقيد محاسبي", "success");
    loadTab("contracts");
  } catch (err) { toast(err.message, "error"); }
}

function showNewContractModal() {
  const uOpts = (state.cache.units || []).map(u => `<option value="${u.UnitId}">${esc(u.UnitCode)} (${esc(u.UnitStatus)})</option>`).join("");
  const cOpts = (state.cache.customers || []).map(c => `<option value="${c.CustomerId}">${esc(c.FullNameAr)} (${esc(c.LoyaltyTier)})</option>`).join("");
  openModal("إنشاء عقد جديد (ولاء + إيجار + ZATCA + تأمين)", `
    <form onsubmit="submitContract(event)">
      <div class="form-group"><label>الوحدة</label><select id="ct-unit">${uOpts}</select></div>
      <div class="form-group"><label>المستأجر</label><select id="ct-cust">${cOpts}</select></div>
      <div class="form-group"><label>رقم عقد إيجار (Ejar)</label><input id="ct-ejar" value="EJAR-2026-8811" /></div>
      <div class="form-group"><label>نوع الإيجار</label><select id="ct-type"><option value="Monthly">شهري</option><option value="Daily">يومي (يطبق التسعير الموسمي)</option><option value="Weekly">أسبوعي</option><option value="Annual">سنوي</option></select></div>
      <div class="form-group"><label>تاريخ البداية</label><input type="date" id="ct-start" value="2026-12-06" required /></div>
      <div class="form-group"><label>تاريخ النهاية</label><input type="date" id="ct-end" value="2027-01-05" required /></div>
      <button class="btn btn-primary btn-full">اعتماد العقد وإصدار الفاتورة والقيد</button>
    </form>`);
}

async function submitContract(e) {
  e.preventDefault();
  try {
    await api("/api/contracts", "POST", {
      unitId: document.getElementById("ct-unit").value,
      customerId: document.getElementById("ct-cust").value,
      ejarContractNo: document.getElementById("ct-ejar").value,
      rentalType: document.getElementById("ct-type").value,
      startDate: document.getElementById("ct-start").value,
      endDate: document.getElementById("ct-end").value
    });
    closeModal(); toast("تم إنشاء العقد وتوليد الفاتورة الضريبية والقيود الآلية", "success"); loadTab("contracts");
  } catch (err) { toast(err.message, "error"); }
}

async function renewContract(id) {
  try {
    await api("/api/contracts/renew", "POST", { contractId: id });
    toast("تم تجديد العقد وترحيل وديعة التأمين تلقائياً", "success");
    loadTab("contracts");
  } catch (err) { toast(err.message, "error"); }
}

function showCloseContractModal(id, no) {
  openModal("إغلاق وتقييم العقد " + no, `
    <form onsubmit="submitCloseContract(event, ${id})">
      <div class="form-group"><label>تقييم العميل (إلزامي من 1 إلى 5)</label><select id="cl-rate"><option value="5">5 - ممتاز</option><option value="4">4 - جيد جداً</option><option value="3">3 - مقبول</option><option value="2">2 - ضعيف</option><option value="1">1 - سيء</option></select></div>
      <div class="form-group"><label>حالة استلام الوحدة عند الخروج</label><select id="cl-cond"><option value="Excellent">ممتازة (تعود شاغرة)</option><option value="NeedsCleaning">تحتاج تنظيف</option><option value="Damaged">تالفة (تحول للصيانة تلقائياً)</option></select></div>
      <div class="form-group"><label>قراءة عداد الكهرباء عند الخروج</label><input type="number" id="cl-elec" value="13500" /></div>
      <div class="form-group"><label>ملاحظات تقرير الخروج</label><textarea id="cl-notes" rows="2"></textarea></div>
      <button class="btn btn-danger btn-full">إغلاق العقد وحفظ تقرير الخروج</button>
    </form>`);
}

async function submitCloseContract(e, id) {
  e.preventDefault();
  try {
    await api("/api/contracts/close", "POST", {
      contractId: id,
      checkoutRating: document.getElementById("cl-rate").value,
      exitUnitCondition: document.getElementById("cl-cond").value,
      electricityReading: document.getElementById("cl-elec").value,
      checkoutNotes: document.getElementById("cl-notes").value
    });
    closeModal(); toast("تم إغلاق العقد وتحديث حالة الوحدة والولاء", "success"); loadTab("contracts");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 6. FINANCE: ZATCA INVOICES, PAYMENTS, DEPOSITS, PDC ====================
async function renderFinance(el) {
  const en = state.lang === "en";
  const [iData, cnData, pData, dData, pdcData] = await Promise.all([
    api("/api/invoices"), api("/api/credit-notes"), api("/api/payments"), api("/api/deposits"), api("/api/pdc")
  ]);
  const isAdmin = state.user.RoleCode === "Admin";
  const isFin = isAdmin || state.user.RoleCode === "Accountant";

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head"><h3>${en ? "Tax Invoices (ZATCA Phase 2: UUID, ICV, PIH, TLV QR)" : "الفواتير الضريبية (متوافقة مع ZATCA المرحلة الثانية)"}</h3></div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Invoice #" : "رقم الفاتورة"}</th><th>${en ? "Customer" : "العميل"}</th><th>ICV / ZATCA</th><th>${en ? "Total" : "الإجمالي"}</th><th>${en ? "Paid" : "المدفوع"}</th><th>${en ? "Balance" : "المتبقي"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Actions" : "إجراءات"}</th></tr></thead>
          <tbody>
            ${iData.invoices.map(i => `<tr>
              <td class="mono">${esc(i.InvoiceNo)}</td>
              <td>${esc(i.customerNameAr)}</td>
              <td class="mono">#${i.InvoiceCounterValue} ${statusBadge(i.ZatcaStatus)}</td>
              <td>${fmtMoney(i.TotalAmount)}</td>
              <td>${fmtMoney(i.PaidAmount)}</td>
              <td><strong>${fmtMoney(i.balance)}</strong></td>
              <td>${statusBadge(i.Status)}</td>
              <td style="display:flex;gap:6px;flex-wrap:wrap;">
                <button class="btn btn-xs btn-outline" onclick="showZatcaModal('${esc(i.InvoiceNo)}','${esc(i.InvoiceUUID)}',${i.InvoiceCounterValue},'${esc(i.InvoiceHash)}','${esc(i.PreviousInvoiceHash)}','${esc(i.QRCodeData)}')">🔍 ZATCA</button>
                ${i.balance > 0 ? `<button class="btn btn-xs btn-primary" onclick="showPayInvoiceModal(${i.InvoiceId}, '${esc(i.InvoiceNo)}', ${i.balance}, ${i.RowVersion})">💵 ${en ? "Collect" : "تحصيل"}</button>` : ""}
                ${isFin && i.Status !== "Credited" ? `<button class="btn btn-xs btn-danger" onclick="showCreditNoteModal(${i.InvoiceId}, '${esc(i.InvoiceNo)}', ${i.Amount})">${en ? "Credit Note" : "إشعار دائن"}</button>` : ""}
              </td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head"><h3>${en ? "Security Deposits Settlement" : "التأمينات والودائع المستردة"}</h3></div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>ID</th><th>${en ? "Contract" : "العقد"}</th><th>${en ? "Amount" : "التأمين"}</th><th>${en ? "Refunded" : "المسترد"}</th><th>${en ? "Deducted" : "المخصوم"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${dData.deposits.map(d => `<tr>
              <td class="mono">#${d.DepositId}${d.ParentDepositId ? ` (من #${d.ParentDepositId})` : ""}</td>
              <td class="mono">#${d.ContractId}</td><td>${fmtMoney(d.DepositAmount)}</td><td>${fmtMoney(d.RefundedAmount)}</td><td>${fmtMoney(d.DeductedAmount)}</td>
              <td>${statusBadge(d.SettlementStatus)}</td>
              <td>${isAdmin && d.SettlementStatus === "Held" ? `<button class="btn btn-xs btn-accent" onclick="showSettleDepositModal(${d.DepositId}, ${d.DepositAmount})">${en ? "Settle" : "تسوية التأمين"}</button>` : esc(d.SettlementReason || "-")}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Post-Dated Cheques (PDC)" : "الشيكات الآجلة (PDC)"}</h3>
        <button class="btn btn-sm btn-primary" onclick="showNewPdcModal()">+ ${en ? "Register PDC" : "تسجيل شيك آجل"}</button>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Cheque #" : "رقم الشيك"}</th><th>${en ? "Bank" : "البنك"}</th><th>${en ? "Maturity" : "الاستحقاق"}</th><th>${en ? "Amount" : "المبلغ"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${pdcData.pdcs.map(c => `<tr>
              <td class="mono">${esc(c.ChequeNo)}</td><td>${esc(c.BankName)}</td><td class="mono">${esc(c.MaturityDate)}</td>
              <td>${fmtMoney(c.Amount)}</td><td>${statusBadge(c.Status)}</td>
              <td style="display:flex;gap:6px;">
                ${isFin && c.Status === "Received" ? `<button class="btn btn-xs btn-accent" onclick="updatePdc(${c.ChequeId}, 'Cleared')">✓ تحصيل</button><button class="btn btn-xs btn-danger" onclick="updatePdc(${c.ChequeId}, 'Bounced')">✕ ارتجاع</button>` : "-"}
              </td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head"><h3>${en ? "Credit Notes & Receipts History" : "سجل إشعارات الدائن وسندات القبض"}</h3></div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Voucher / CN #" : "رقم السند / الإشعار"}</th><th>${en ? "Type" : "النوع"}</th><th>${en ? "Date" : "التاريخ"}</th><th>${en ? "Amount" : "المبلغ"}</th><th>${en ? "Ref / Reason" : "المرجع / السبب"}</th></tr></thead>
          <tbody>
            ${cnData.creditNotes.map(cn => `<tr><td class="mono">${esc(cn.CreditNoteNo)}</td><td><span class="badge badge-danger">CreditNote</span></td><td class="mono">${esc(cn.IssueDate)}</td><td>${fmtMoney(cn.TotalAmount)}</td><td>${esc(cn.Reason)}</td></tr>`).join("")}
            ${pData.payments.map(p => `<tr><td class="mono">${esc(p.VoucherNo)}</td><td><span class="badge badge-success">${esc(p.PaymentMethod)}</span></td><td class="mono">${esc(p.PaymentDate)}</td><td>${fmtMoney(p.Amount)}</td><td class="mono">${esc(p.ReferenceNo)}</td></tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>`;
}

function showZatcaModal(no, uuid, icv, hash, pih, qr) {
  openModal("بيانات الفوترة الإلكترونية ZATCA المرحلة الثانية — " + no, `
    <div style="font-size:13px;">
      <p><strong>UUID:</strong> <span class="mono">${esc(uuid)}</span></p>
      <p><strong>ICV (العداد التسلسلي):</strong> <span class="mono">${icv}</span></p>
      <p><strong>Invoice Hash:</strong><br><span class="mono" style="word-break:break-all;">${esc(hash)}</span></p>
      <p><strong>Previous Invoice Hash (PIH):</strong><br><span class="mono" style="word-break:break-all;">${esc(pih)}</span></p>
      <p><strong>TLV QR Base64:</strong><br><textarea rows="3" class="mono" style="width:100%;" readonly>${esc(qr)}</textarea></p>
    </div>`);
}

function showPayInvoiceModal(invId, no, maxBal, rv) {
  openModal("تحصيل دفعة (كاملة أو جزئية) — " + no, `
    <form onsubmit="submitPayment(event, ${invId}, ${rv})">
      <div class="form-group"><label>المبلغ المحصل (المتبقي: ${maxBal})</label><input type="number" step="0.01" id="py-amt" value="${maxBal}" max="${maxBal}" required /></div>
      <div class="form-group"><label>طريقة الدفع</label><select id="py-method"><option value="BankTransfer">تحويل بنكي</option><option value="MadaCard">بطاقة / مدى</option><option value="Cash">نقدي</option></select></div>
      <div class="form-group"><label>رقم المرجع</label><input id="py-ref" value="TRF-2026" /></div>
      <button class="btn btn-primary btn-full">اعتماد التحصيل والترحيل المحاسبي</button>
    </form>`);
}

async function submitPayment(e, invId, rv) {
  e.preventDefault();
  try {
    await api("/api/payments", "POST", {
      invoiceId: invId,
      amount: document.getElementById("py-amt").value,
      paymentMethod: document.getElementById("py-method").value,
      referenceNo: document.getElementById("py-ref").value,
      rowVersion: rv
    });
    closeModal(); toast("تم تسجيل الدفعة وترحيل القيد بنجاح", "success"); loadTab("finance");
  } catch (err) { toast(err.message, "error"); }
}

function showCreditNoteModal(invId, no, maxAmt) {
  openModal("إصدار إشعار دائن ZATCA — " + no, `
    <form onsubmit="submitCreditNote(event, ${invId})">
      <div class="form-group"><label>المبلغ قبل الضريبة (الحد الأقصى ${maxAmt})</label><input type="number" step="0.01" id="cn-amt" value="${maxAmt}" required /></div>
      <div class="form-group"><label>سبب الإشعار</label><input id="cn-rsn" value="تسوية إنهاء مبكر / خصم" required /></div>
      <button class="btn btn-danger btn-full">إصدار إشعار الدائن والقيد العكسي</button>
    </form>`);
}

async function submitCreditNote(e, invId) {
  e.preventDefault();
  try {
    await api("/api/credit-notes", "POST", {
      originalInvoiceId: invId,
      amount: document.getElementById("cn-amt").value,
      reason: document.getElementById("cn-rsn").value
    });
    closeModal(); toast("تم إصدار إشعار الدائن", "success"); loadTab("finance");
  } catch (err) { toast(err.message, "error"); }
}

function showSettleDepositModal(id, amt) {
  openModal("تسوية وديعة التأمين #" + id, `
    <form onsubmit="submitSettleDeposit(event, ${id})">
      <div class="form-group"><label>المبلغ المخصوم للتلفيات/المتأخرات (الإجمالي ${amt})</label><input type="number" step="0.01" id="dp-ded" value="0" max="${amt}" /></div>
      <div class="form-group"><label>السبب</label><select id="dp-rsn"><option value="CleanCheckout">إخلاء سليم (استرداد كامل)</option><option value="Damages">تلفيات</option><option value="Arrears">متأخرات</option></select></div>
      <button class="btn btn-accent btn-full">اعتماد التسوية والترحيل</button>
    </form>`);
}

async function submitSettleDeposit(e, id) {
  e.preventDefault();
  try {
    await api("/api/deposits/settle", "POST", {
      depositId: id,
      deductedAmount: document.getElementById("dp-ded").value,
      reason: document.getElementById("dp-rsn").value
    });
    closeModal(); toast("تمت تسوية التأمين", "success"); loadTab("finance");
  } catch (err) { toast(err.message, "error"); }
}

function showNewPdcModal() {
  openModal("تسجيل شيك آجل (PDC)", `
    <form onsubmit="submitPdc(event)">
      <div class="form-group"><label>رقم الشيك</label><input id="pdc-no" value="CHQ-9901" required /></div>
      <div class="form-group"><label>البنك</label><input id="pdc-bank" value="مصرف الإنماء" required /></div>
      <div class="form-group"><label>تاريخ الاستحقاق</label><input type="date" id="pdc-date" value="2027-01-15" required /></div>
      <div class="form-group"><label>المبلغ</label><input type="number" id="pdc-amt" value="5000" required /></div>
      <button class="btn btn-primary btn-full">حفظ الشيك وإثبات القيد</button>
    </form>`);
}

async function submitPdc(e) {
  e.preventDefault();
  try {
    await api("/api/pdc", "POST", {
      chequeNo: document.getElementById("pdc-no").value,
      bankName: document.getElementById("pdc-bank").value,
      maturityDate: document.getElementById("pdc-date").value,
      amount: document.getElementById("pdc-amt").value
    });
    closeModal(); toast("تم تسجيل الشيك الآجل", "success"); loadTab("finance");
  } catch (err) { toast(err.message, "error"); }
}

async function updatePdc(id, st) {
  try {
    await api("/api/pdc/status", "POST", { chequeId: id, status: st });
    toast("تم تحديث حالة الشيك وترحيل القيد المحاسبي", "success");
    loadTab("finance");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 7. MAINTENANCE & VENDORS ====================
async function renderMaintenance(el) {
  const en = state.lang === "en";
  const [mData, eData, vpData] = await Promise.all([
    api("/api/maintenance"), api("/api/expenses"), api("/api/vendor-payments")
  ]);
  const propData = await api("/api/properties");
  const unitData = await api("/api/units");
  state.cache.properties = propData.properties;
  state.cache.units = unitData.units;
  state.cache.vendors = mData.vendors;
  const isFin = state.user.RoleCode === "Admin" || state.user.RoleCode === "Accountant";

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Maintenance Work Orders & Vendors" : "طلبات الصيانة وأوامر العمل والمقاولين"}</h3>
        <button class="btn btn-sm btn-primary" onclick="showNewMaintModal()">+ ${en ? "New Maintenance Request" : "طلب صيانة جديد"}</button>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Req #" : "الطلب"}</th><th>${en ? "Unit" : "الوحدة"}</th><th>${en ? "Type / Priority" : "النوع / الأولوية"}</th><th>${en ? "Vendor" : "المقاول"}</th><th>${en ? "Charge To" : "جهة التحمل"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${mData.requests.map(r => `<tr>
              <td class="mono">${esc(r.RequestNo)}</td><td class="mono">${esc(r.unitCode)}</td>
              <td>${esc(r.RequestType)} (${esc(r.Priority)})</td><td>${esc(r.vendorNameAr)}</td>
              <td><span class="badge badge-info">${esc(r.ChargeTo)}</span></td><td>${statusBadge(r.Status)}</td>
              <td>${r.Status !== "Completed" ? `<button class="btn btn-xs btn-accent" onclick="completeMaint(${r.RequestId})">${en ? "Complete" : "إنجاز وفوترة"}</button>` : fmtMoney(r.ActualCost)}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Expenses & Vendor Partial Payments" : "المصروفات وفواتير وسداد الموردين الجزئي"}</h3>
        <button class="btn btn-sm btn-outline" onclick="showNewExpenseModal()">+ ${en ? "Add Expense" : "تسجيل مصروف"}</button>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Ref #" : "المرجع"}</th><th>${en ? "Category" : "البند"}</th><th>${en ? "Borne By" : "جهة التحمل"}</th><th>${en ? "Total" : "الإجمالي"}</th><th>${en ? "Paid" : "المدفوع"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${eData.expenses.map(ex => {
              const rem = ex.TotalAmount - ex.PaidAmount;
              return `<tr>
                <td class="mono">${esc(ex.ReferenceNumber)}</td><td>${esc(ex.CategoryNameAr)}</td>
                <td><span class="badge badge-info">${esc(ex.BorneBy)}</span></td>
                <td>${fmtMoney(ex.TotalAmount)}</td><td>${fmtMoney(ex.PaidAmount)}</td><td>${statusBadge(ex.PaymentStatus)}</td>
                <td>${isFin && rem > 0 ? `<button class="btn btn-xs btn-primary" onclick="payVendor(${ex.ExpenseId}, ${rem})">${en ? "Pay Vendor" : "سداد مورد"}</button>` : "-"}</td>
              </tr>`;
            }).join("")}
          </tbody>
        </table>
      </div>
    </div>`;
}

function showNewMaintModal() {
  const pOpts = (state.cache.properties || []).map(p => `<option value="${p.PropertyId}">${esc(p.PropertyNameAr)}</option>`).join("");
  const uOpts = `<option value="0">-- صيانة عامة للعقار --</option>` + (state.cache.units || []).map(u => `<option value="${u.UnitId}">${esc(u.UnitCode)}</option>`).join("");
  const vOpts = (state.cache.vendors || []).map(v => `<option value="${v.VendorId}">${esc(v.VendorNameAr)}</option>`).join("");
  openModal("إنشاء طلب وأمر عمل صيانة", `
    <form onsubmit="submitMaint(event)">
      <div class="form-group"><label>العقار</label><select id="mn-prop">${pOpts}</select></div>
      <div class="form-group"><label>الوحدة</label><select id="mn-unit">${uOpts}</select></div>
      <div class="form-group"><label>المورد / المقاول</label><select id="mn-vend">${vOpts}</select></div>
      <div class="form-group"><label>نوع الصيانة</label><input id="mn-type" value="سباكة / كهرباء" required /></div>
      <div class="form-group"><label>جهة التحمل</label><select id="mn-chg"><option value="Owner">المالك</option><option value="Company">الشركة المشغلة</option><option value="CustomerDeposit">تأمين العميل</option></select></div>
      <div class="form-group"><label>عرض السعر التقديري</label><input type="number" id="mn-q" value="500" /></div>
      <div class="form-group"><label>الوصف</label><textarea id="mn-desc" rows="2" required></textarea></div>
      <button class="btn btn-primary btn-full">فتح طلب الصيانة</button>
    </form>`);
}

async function submitMaint(e) {
  e.preventDefault();
  try {
    await api("/api/maintenance", "POST", {
      propertyId: document.getElementById("mn-prop").value,
      unitId: document.getElementById("mn-unit").value,
      vendorId: document.getElementById("mn-vend").value,
      requestType: document.getElementById("mn-type").value,
      chargeTo: document.getElementById("mn-chg").value,
      quotedAmount: document.getElementById("mn-q").value,
      description: document.getElementById("mn-desc").value
    });
    closeModal(); toast("تم فتح أمر العمل", "success"); loadTab("maintenance");
  } catch (err) { toast(err.message, "error"); }
}

async function completeMaint(id) {
  const cost = prompt("أدخل التكلفة الفعلية قبل الضريبة (سيتم إنشاء فاتورة مصروف وتعديل حالة الوحدة):", "450");
  if (cost === null) return;
  try {
    await api("/api/maintenance/complete", "POST", { requestId: id, actualCost: cost });
    toast("تم إنجاز الصيانة وإتاحة الوحدة وإثبات المصروف", "success");
    loadTab("maintenance");
  } catch (err) { toast(err.message, "error"); }
}

function showNewExpenseModal() {
  const pOpts = (state.cache.properties || []).map(p => `<option value="${p.PropertyId}">${esc(p.PropertyNameAr)}</option>`).join("");
  const vOpts = (state.cache.vendors || []).map(v => `<option value="${v.VendorId}">${esc(v.VendorNameAr)}</option>`).join("");
  openModal("تسجيل مصروف عقاري / تشغيلي", `
    <form onsubmit="submitExpense(event)">
      <div class="form-group"><label>العقار</label><select id="ex-prop">${pOpts}</select></div>
      <div class="form-group"><label>المورد</label><select id="ex-vend">${vOpts}</select></div>
      <div class="form-group"><label>البيان</label><input id="ex-cat" value="فواتير خدمات / صيانة دورية" required /></div>
      <div class="form-group"><label>جهة التحمل</label><select id="ex-by"><option value="Owner">المالك</option><option value="Company">الشركة</option></select></div>
      <div class="form-group"><label>المبلغ قبل الضريبة</label><input type="number" id="ex-amt" value="800" required /></div>
      <button class="btn btn-primary btn-full">حفظ المصروف والترحيل</button>
    </form>`);
}

async function submitExpense(e) {
  e.preventDefault();
  try {
    await api("/api/expenses", "POST", {
      propertyId: document.getElementById("ex-prop").value,
      vendorId: document.getElementById("ex-vend").value,
      categoryNameAr: document.getElementById("ex-cat").value,
      borneBy: document.getElementById("ex-by").value,
      amount: document.getElementById("ex-amt").value
    });
    closeModal(); toast("تم إثبات المصروف وترحيل القيد", "success"); loadTab("maintenance");
  } catch (err) { toast(err.message, "error"); }
}

async function payVendor(expId, rem) {
  const amt = prompt("أدخل مبلغ السداد للمورد (المتبقي " + rem + "):", rem);
  if (!amt) return;
  try {
    await api("/api/vendor-payments", "POST", { expenseId: expId, amount: amt });
    toast("تم سداد المورد وترحيل القيد", "success");
    loadTab("maintenance");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 8. ACCOUNTING, VAT, BANK RECONCILIATION & DEFERRED ====================
async function renderAccounting(el) {
  const en = state.lang === "en";
  const d = await api("/api/accounting/overview");

  el.innerHTML = `
    <div class="kpi-grid">
      <div class="kpi-card"><div class="kpi-label">${en ? "Output VAT (Sales)" : "ضريبة المخرجات"}</div><div class="kpi-value">${fmtMoney(d.vatSummary.vatOutput)}</div></div>
      <div class="kpi-card teal"><div class="kpi-label">${en ? "Input VAT (Company)" : "ضريبة المدخلات"}</div><div class="kpi-value">${fmtMoney(d.vatSummary.vatInput)}</div></div>
      <div class="kpi-card amber"><div class="kpi-label">${en ? "Net VAT Payable" : "صافي الضريبة المستحقة"}</div><div class="kpi-value">${fmtMoney(d.vatSummary.netVatPayable)}</div></div>
      <div class="kpi-card green"><div class="kpi-label">${en ? "Main Bank Balance" : "رصيد البنك الرئيسي"}</div><div class="kpi-value">${fmtMoney(d.bankAccounts[0] ? d.bankAccounts[0].CurrentBalance : 0)}</div></div>
    </div>

    <div class="section-card">
      <div class="section-head"><h3>${en ? "Trial Balance (Chart of Accounts)" : "ميزان المراجعة (دليل الحسابات)"}</h3></div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Code" : "الرقم"}</th><th>${en ? "Account Name" : "اسم الحساب"}</th><th>${en ? "Type" : "التصنيف"}</th><th>${en ? "Debit" : "مدين"}</th><th>${en ? "Credit" : "دائن"}</th><th>${en ? "Balance" : "الرصيد"}</th></tr></thead>
          <tbody>
            ${d.trialBalance.map(a => `<tr>
              <td class="mono">${esc(a.AccountCode)}</td><td>${esc(en ? a.AccountNameEn : a.AccountNameAr)}</td>
              <td>${esc(a.AccountType)}</td><td>${fmtMoney(a.totalDebit)}</td><td>${fmtMoney(a.totalCredit)}</td><td><strong>${fmtMoney(a.balance)}</strong></td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Bank Reconciliations & Deferred Revenue Accrual" : "المطابقة البنكية + جدول الاعتراف بالإيراد المؤجل"}</h3>
        <button class="btn btn-sm btn-primary" onclick="runBankReconcile(${d.bankAccounts[0] ? d.bankAccounts[0].CurrentBalance : 0})">🏦 ${en ? "Reconcile Bank" : "إجراء مطابقة بنكية"}</button>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Month" : "شهر الاستحقاق"}</th><th>${en ? "Contract #" : "العقد"}</th><th>${en ? "Amount" : "القيمة الشهرية"}</th><th>${en ? "Status" : "الحالة"}</th><th>${en ? "Action" : "إجراء"}</th></tr></thead>
          <tbody>
            ${d.deferredRevenues.map(df => `<tr>
              <td class="mono">${esc(df.RecognitionMonth)}</td><td class="mono">#${df.ContractId}</td>
              <td>${fmtMoney(df.RecognizedAmount)}</td><td>${statusBadge(df.Status)}</td>
              <td>${df.Status === "Scheduled" ? `<button class="btn btn-xs btn-accent" onclick="recognizeDef(${df.DeferredScheduleId})">${en ? "Post Monthly Entry" : "ترحيل قيد الاستحقاق"}</button>` : `JV #${df.JournalEntryId || "-"}`}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head"><h3>${en ? "Automated Journal Entries (Line-level CostCenter & FX)" : "القيود اليومية الآلية (مركز التكلفة والعملة الأجنبية على السطر)"}</h3></div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Journal #" : "رقم القيد"}</th><th>${en ? "Date" : "التاريخ"}</th><th>${en ? "Description" : "البيان"}</th><th>${en ? "Ref" : "المرجع"}</th><th>${en ? "Lines" : "الأسطر (حساب / مركز / مدين / دائن)"}</th></tr></thead>
          <tbody>
            ${d.journals.slice(0, 15).map(j => `<tr>
              <td class="mono">${esc(j.JournalNo)}</td><td class="mono">${esc(j.JournalDate)}</td><td>${esc(j.Description)}</td>
              <td class="mono">${esc(j.ReferenceType)} #${j.ReferenceId || ""}</td>
              <td style="font-size:11.5px;">${j.Details.map(l => `<div>• Acc <strong>${l.AccountId}</strong> ${l.CostCenterId ? `(CC:${l.CostCenterId})` : ""} | Dr: ${l.Debit} | Cr: ${l.Credit} <span style="color:#64748b">${esc(l.Notes)}</span></div>`).join("")}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>`;
}

async function runBankReconcile(bookBal) {
  const stmt = prompt("أدخل الرصيد الختامي من كشف حساب البنك (الرصيد الدفتري الحالي: " + bookBal + "):", bookBal);
  if (stmt === null) return;
  try {
    const res = await api("/api/accounting/reconcile", "POST", { bankAccountId: 1, statementClosingBalance: stmt });
    toast("حالة المطابقة: " + res.reconciliation.Status + " (الفرق: " + res.reconciliation.DifferenceAmount + ")", "success");
    loadTab("accounting");
  } catch (err) { toast(err.message, "error"); }
}

async function recognizeDef(id) {
  try {
    await api("/api/accounting/deferred-recognize", "POST", { deferredScheduleId: id });
    toast("تم ترحيل قيد الاعتراف الشهري بالإيراد", "success");
    loadTab("accounting");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 9. BACKUP & AUDIT LOGS ====================
async function renderBackup(el) {
  const en = state.lang === "en";
  const [bData, aData] = await Promise.all([api("/api/backups"), api("/api/audit-logs")]);

  el.innerHTML = `
    <div class="section-card">
      <div class="section-head">
        <h3>${en ? "Database Backup & Disaster Recovery (3-2-1 + SHA-256 + WORM)" : "الحفظ الاحتياطي واستعادة البيانات (3-2-1 + SHA-256)"}</h3>
        <button class="btn btn-sm btn-primary" onclick="runBackupNow()">💾 ${en ? "Create Instant Backup (.zip)" : "إنشاء نسخة احتياطية فورية الآن"}</button>
      </div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Schedule" : "الجدولة"}</th><th>${en ? "Type" : "النوع"}</th><th>Cron</th><th>${en ? "Target" : "المسار / السحابة"}</th><th>${en ? "Retention" : "الاحتفاظ"}</th></tr></thead>
          <tbody>
            ${bData.schedules.map(s => `<tr><td>${esc(s.ScheduleName)}</td><td>${esc(s.BackupType)}</td><td class="mono">${esc(s.CronExpression)}</td><td class="mono">${esc(s.CloudStorageTarget)}</td><td>${s.RetentionDays} يوم</td></tr>`).join("")}
          </tbody>
        </table>
      </div>
      <h4 style="margin-top:16px;">${en ? "Backup Execution & Restore Verification Logs" : "سجل النسخ الاحتياطية واختبارات الاستعادة"}</h4>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "File" : "الملف"}</th><th>${en ? "Type" : "النوع"}</th><th>${en ? "Date" : "التاريخ"}</th><th>${en ? "Size" : "الحجم"}</th><th>SHA-256</th><th>${en ? "Verified" : "اختبار استعادة"}</th><th>${en ? "Actions" : "إجراءات"}</th></tr></thead>
          <tbody>
            ${bData.logs.map(l => `<tr>
              <td class="mono">${esc(l.FileName)}</td><td>${esc(l.BackupType)}</td><td class="mono">${esc(l.CompletedAt)}</td>
              <td>${l.FileSizeMB} MB</td><td class="mono">${esc((l.ChecksumSHA256 || "").slice(0, 14))}...</td>
              <td>${l.IsVerifiedRestore ? `<span class="badge badge-success">Verified ✓</span>` : `<span class="badge badge-warning">Pending</span>`}</td>
              <td style="display:flex;gap:6px;">
                <button class="btn btn-xs btn-accent" onclick="verifyBackup(${l.BackupLogId})">🔍 ${en ? "Verify" : "اختبار"}</button>
                <a class="btn btn-xs btn-outline" href="/api/backups/download?id=${l.BackupLogId}&token=${encodeURIComponent(state.token)}">⬇ ${en ? "Download" : "تنزيل"}</a>
              </td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>

    <div class="section-card">
      <div class="section-head"><h3>${en ? "Audit Trail (Old/New JSON Diff)" : "سجل التدقيق الشامل (AuditLogs)"}</h3></div>
      <div class="table-wrap">
        <table>
          <thead><tr><th>${en ? "Time" : "الوقت"}</th><th>${en ? "User" : "المستخدم"}</th><th>${en ? "Action" : "الإجراء"}</th><th>${en ? "Entity" : "الكيان"}</th><th>${en ? "Details JSON" : "التفاصيل"}</th></tr></thead>
          <tbody>
            ${aData.logs.slice(0, 25).map(lg => `<tr>
              <td class="mono">${esc(lg.CreatedAt)}</td><td><strong>${esc(lg.Username)}</strong></td>
              <td><span class="badge badge-info">${esc(lg.Action)}</span></td><td class="mono">${esc(lg.EntityName)} #${esc(lg.EntityId)}</td>
              <td class="mono" style="max-width:360px;overflow:hidden;text-overflow:ellipsis;">${esc(lg.NewValuesJson || lg.OldValuesJson || "-")}</td>
            </tr>`).join("")}
          </tbody>
        </table>
      </div>
    </div>`;
}

async function runBackupNow() {
  try {
    const res = await api("/api/backups/run", "POST", { backupType: "ManualOnDemand" });
    toast("تم إنشاء النسخة الاحتياطية: " + res.backup.FileName, "success");
    loadTab("backup");
  } catch (err) { toast(err.message, "error"); }
}

async function verifyBackup(id) {
  try {
    await api("/api/backups/verify", "POST", { backupLogId: id });
    toast("تم التحقق من سلامة الأرشيف وبصمة SHA-256 بنجاح", "success");
    loadTab("backup");
  } catch (err) { toast(err.message, "error"); }
}

// ==================== 10. SELF-SERVICE PORTAL (OWNER / TENANT) ====================
async function renderPortal(el) {
  const en = state.lang === "en";
  const d = await api("/api/portal/summary");
  if (d.portalType === "Owner") {
    el.innerHTML = `
      <div class="section-card">
        <h3>${en ? "Owner Self-Service Portal — Properties & Statements" : "بوابة المالك الذاتية — العقارات وكشوف الحساب"}</h3>
        <p>${en ? "Read-only isolated portal showing your owned properties, unit occupancy, and approved statements." : "بوابة معزولة تعرض عقاراتكم وحالة إشغالها وكشوف الحساب الخاصة بكم فقط."}</p>
        <div class="units-grid">
          ${d.units.map(u => `<div class="unit-tile ${esc(u.UnitStatus)}"><strong class="mono">${esc(u.UnitCode)}</strong> ${statusBadge(u.UnitStatus)}<div>${esc(u.UnitCategory)}</div></div>`).join("")}
        </div>
        <h4 style="margin-top:16px;">${en ? "Your Statements" : "كشوف حسابكم"}</h4>
        <div class="table-wrap"><table><thead><tr><th>رقم الكشف</th><th>الفترة</th><th>الإيراد</th><th>المصروفات</th><th>الصافي</th><th>الحالة</th></tr></thead>
          <tbody>${d.statements.map(s => `<tr><td class="mono">${esc(s.StatementNo)}</td><td>${esc(s.PeriodStart)}→${esc(s.PeriodEnd)}</td><td>${fmtMoney(s.GrossCollectedRevenue)}</td><td>${fmtMoney(s.OwnerBorneExpenses)}</td><td><strong>${fmtMoney(s.NetPayableToOwner)}</strong></td><td>${statusBadge(s.PayoutStatus)}</td></tr>`).join("")}</tbody>
        </table></div>
      </div>`;
  } else {
    el.innerHTML = `
      <div class="section-card">
        <div class="section-head">
          <h3>${en ? "Tenant Self-Service Portal — Contracts, Invoices & Maintenance" : "بوابة المستأجر الذاتية — العقود والفواتير وطلبات الصيانة"}</h3>
          <button class="btn btn-sm btn-primary" onclick="showPortalMaintModal()">+ ${en ? "Submit Maintenance Ticket" : "رفع طلب صيانة"}</button>
        </div>
        <h4>${en ? "Active Contracts" : "عقودكم"}</h4>
        <div class="table-wrap"><table><thead><tr><th>رقم العقد</th><th>Ejar</th><th>الفترة</th><th>الإجمالي</th><th>الحالة</th></tr></thead>
          <tbody>${d.contracts.map(c => `<tr><td class="mono">${esc(c.ContractNo)}</td><td class="mono">${esc(c.EjarContractNo || "-")}</td><td class="mono">${esc(c.StartDate)}→${esc(c.EndDate)}</td><td>${fmtMoney(c.ContractAmount)}</td><td>${statusBadge(c.ContractStatus)}</td></tr>`).join("")}</tbody>
        </table></div>
        <h4 style="margin-top:16px;">${en ? "Invoices" : "فواتيركم"}</h4>
        <div class="table-wrap"><table><thead><tr><th>رقم الفاتورة</th><th>التاريخ</th><th>الإجمالي</th><th>المدفوع</th><th>الحالة</th></tr></thead>
          <tbody>${d.invoices.map(i => `<tr><td class="mono">${esc(i.InvoiceNo)}</td><td class="mono">${esc(i.InvoiceDate)}</td><td>${fmtMoney(i.TotalAmount)}</td><td>${fmtMoney(i.PaidAmount)}</td><td>${statusBadge(i.Status)}</td></tr>`).join("")}</tbody>
        </table></div>
      </div>`;
  }
}

function showPortalMaintModal() {
  openModal("رفع طلب صيانة من بوابة المستأجر", `
    <form onsubmit="submitPortalMaint(event)">
      <div class="form-group"><label>نوع العطل</label><input id="pm-type" value="سباكة / تكييف" required /></div>
      <div class="form-group"><label>الوصف</label><textarea id="pm-desc" rows="3" required></textarea></div>
      <button class="btn btn-primary btn-full">إرسال الطلب</button>
    </form>`);
}

async function submitPortalMaint(e) {
  e.preventDefault();
  try {
    await api("/api/maintenance", "POST", {
      propertyId: 1,
      requestType: document.getElementById("pm-type").value,
      description: document.getElementById("pm-desc").value
    });
    closeModal(); toast("تم إرسال بلاغ الصيانة بنجاح", "success"); loadTab("portal");
  } catch (err) { toast(err.message, "error"); }
}

// Init on load
(async function init() {
  applyLanguage();
  if (state.token) {
    try {
      const me = await api("/api/auth/me");
      state.user = me.user;
      if (me.user.LanguageCode) {
        state.lang = me.user.LanguageCode;
        applyLanguage();
      }
      enterApp();
    } catch {
      logout();
    }
  }
})();
