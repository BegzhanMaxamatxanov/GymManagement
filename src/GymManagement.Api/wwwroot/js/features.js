/* Features added on top of app.js. Both files share the global scope; there is no build step. */

const MIN_PASSWORD_LENGTH = 8;
const KEY_PROFILE = "gym_user";

// ==========================================================
// SESSION (the token lives only in an HttpOnly cookie)
// ==========================================================

/** Maps an auth response to the profile kept in memory. The token is deliberately dropped. */
function toProfile(response) {
  const profile = { ...response };
  ["token", "challengeToken", "requiresTwoFactor", "maskedTarget", "expiresInSeconds", "resendCooldownSeconds"]
    .forEach(key => delete profile[key]);
  profile.id = profile.userId || profile.id;
  profile.userId = profile.id;
  return profile;
}

function cacheProfile(profile) {
  try {
    localStorage.setItem(KEY_PROFILE, JSON.stringify(toProfile(profile)));
  } catch (err) {
    console.warn("Could not cache the profile:", err);
  }
}

function readCachedProfile() {
  try {
    localStorage.removeItem("apex_saved_accounts");
    const parsed = JSON.parse(localStorage.getItem(KEY_PROFILE) || "null");
    return parsed && parsed.email && parsed.role ? toProfile(parsed) : null;
  } catch {
    localStorage.removeItem(KEY_PROFILE);
    return null;
  }
}

function rememberLogin(profile) {
  try {
    localStorage.setItem(KEY_LAST_LOGIN, JSON.stringify({ email: profile.email, role: profile.role }));
  } catch (err) {
    console.warn("Could not remember the email:", err);
  }
}

/** @returns {{email: string, role: string} | null} */
function readRememberedLogin() {
  try {
    const last = JSON.parse(localStorage.getItem(KEY_LAST_LOGIN) || "null");
    if (!last || !["User", "Trainer", "Admin"].includes(last.role)) return null;
    const clean = { email: String(last.email || ""), role: last.role };
    // Rewrites entries saved by earlier versions, which could contain a password.
    localStorage.setItem(KEY_LAST_LOGIN, JSON.stringify(clean));
    return clean;
  } catch {
    return null;
  }
}

/**
 * Re-reads the profile from the server. An expired or revoked session is handled by api().
 * @throws When the server cannot be reached.
 */
async function refreshSession() {
  if (!currentUser) return;
  try {
    const fresh = await api("/api/auth/me");
    if (!currentUser || !fresh) return;
    const changed = fresh.role !== currentUser.role;
    currentUser = toProfile(fresh);
    cacheProfile(currentUser);
    renderAuthState();
    if (changed) navigateTo(getDefaultHomeView(currentUser.role));
  } catch (err) {
    if (err.status !== 401) console.warn("Could not refresh the session:", err);
  }
}

/** Drops every piece of per-user state and returns to the landing page. */
function endSession(message) {
  if (!currentUser) return;
  currentUser = null;
  localStorage.removeItem(KEY_PROFILE);
  resetUserState();
  resetRegistrationWizard(true);
  closePasswordReset();
  renderUserPassCard(null);
  updateWalletUI();
  renderAuthState();
  populateRememberedLogin();
  toggleAuthMode("login");
  document.querySelectorAll(".modal:not(.hidden)").forEach(m => { if (m.id) closeModal(m.id); });
  filterExercisesCombined(document.getElementById("exerciseSearchInput")?.value || "");
  navigateTo("landing");
  loadCoaches();
  if (message) showToast(message, "info");
}

function resetUserState() {
  userWallet = { balance: 0, transactions: [] };
  userActiveMembership = null;
  userMembershipsCache = [];
  progressCache = { workoutDates: [], records: {} };
  clientBookingsCache = [];
  clientCheckInsCache = [];
  trainerBookingsCache = [];
  trainerClientsCache = [];
  workoutPlansCache = [];
  adminBookingsCache = [];
  adminMembershipsCache = [];
  adminUsersCache = [];
  adminInvitesCache = [];
  adminCheckInsCache = [];
  trainerActiveTab = "bookings";
  adminActiveTab = "bookings";
  stopGatePassTimer();
  renderNotificationBadge(0);
}

// ==========================================================
// PASSWORD RESET
// ==========================================================
let passwordResetToken = "";

function openPasswordReset() {
  passwordResetToken = "";
  document.getElementById("authLoginPane")?.classList.add("hidden");
  document.getElementById("authRegisterPane")?.classList.add("hidden");
  document.getElementById("authResetPane")?.classList.remove("hidden");
  document.getElementById("resetRequestForm")?.classList.remove("hidden");
  document.getElementById("resetConfirmForm")?.classList.add("hidden");
  const email = document.getElementById("resetEmail");
  if (email) {
    email.value = document.getElementById("loginEmail")?.value.trim() || "";
    email.focus();
  }
}

function closePasswordReset() {
  const pane = document.getElementById("authResetPane");
  if (!pane || pane.classList.contains("hidden")) return;
  passwordResetToken = "";
  ["resetCode", "resetNewPassword"].forEach(id => {
    const el = document.getElementById(id);
    if (el) el.value = "";
  });
  pane.classList.add("hidden");
  toggleAuthMode("login");
}

/** Runs an async form action with the submit button disabled and errors shown as a toast. */
async function withBusyButton(buttonId, action) {
  const button = document.getElementById(buttonId);
  if (button?.disabled) return;
  if (button) button.disabled = true;
  try {
    await action();
  } catch (err) {
    showToast(err.message, "error");
  } finally {
    if (button) button.disabled = false;
  }
}

async function handlePasswordResetRequest(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const email = document.getElementById("resetEmail").value.trim();
  await withBusyButton("resetRequestBtn", async () => {
    const res = await api("/api/auth/forgot-password", "POST", { email });
    passwordResetToken = res.challengeToken;
    document.getElementById("resetRequestForm").classList.add("hidden");
    document.getElementById("resetConfirmForm").classList.remove("hidden");
    document.getElementById("resetCode").focus();
    showToast(isRu ? "Если аккаунт существует, код отправлен на Email." : "If the account exists, a code has been sent.", "info");
  });
}

async function handlePasswordResetConfirm(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const code = document.getElementById("resetCode").value.trim();
  const newPassword = document.getElementById("resetNewPassword").value;
  if (!/^\d{6}$/.test(code)) {
    showToast(isRu ? "Введите 6-значный код" : "Enter the 6-digit code", "error");
    return;
  }
  if (newPassword.length < MIN_PASSWORD_LENGTH) {
    showToast(isRu ? `Пароль должен содержать минимум ${MIN_PASSWORD_LENGTH} символов` : `Password must be at least ${MIN_PASSWORD_LENGTH} characters`, "error");
    return;
  }
  await withBusyButton("resetConfirmBtn", async () => {
    await api("/api/auth/reset-password", "POST", { challengeToken: passwordResetToken, code, newPassword });
    const email = document.getElementById("resetEmail").value.trim();
    closePasswordReset();
    document.getElementById("loginEmail").value = email;
    document.getElementById("loginPassword").focus();
    showToast(isRu ? "Пароль изменён. Войдите с новым паролем." : "Password changed. Sign in with the new one.", "success");
  });
}

// ==========================================================
// CLUB SETTINGS AND TARIFFS
// ==========================================================
let clubInfo = {
  currencySymbol: "$", timeZoneId: "UTC", today: "", openHour: 6, closeHour: 23,
  bookingHorizonDays: 30, cancellationCutoffHours: 2, freezeDays: 14, timeSlots: []
};
let tariffsCache = [];

async function loadClubInfo() {
  try {
    clubInfo = await api("/api/club");
  } catch (err) {
    console.warn("Could not load club settings:", err);
  }
  renderClubHours();
}

async function loadTariffs() {
  try {
    tariffsCache = await api("/api/tariffs") || [];
  } catch (err) {
    console.warn("Could not load tariffs:", err);
  }
  renderTariffCards();
}

/** Formats an amount in the club currency. */
function formatMoney(value) {
  const amount = Number(value || 0);
  const digits = Number.isInteger(amount) ? 0 : 2;
  return `${amount < 0 ? "-" : ""}${clubInfo.currencySymbol}${Math.abs(amount).toFixed(digits)}`;
}

function findTariff(type) {
  return tariffsCache.find(t => t.type === type) || null;
}

function tariffName(type) {
  return findTariff(type)?.name || type || "";
}

function formatDuration(months) {
  if (currentApexLang !== "ru") return months === 1 ? "1 month" : `${months} months`;
  const mod10 = months % 10;
  const mod100 = months % 100;
  const word = mod10 === 1 && mod100 !== 11 ? "месяц" : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "месяца" : "месяцев";
  return `${months} ${word}`;
}

function formatDate(value) {
  return new Date(value).toLocaleDateString(currentApexLang === "ru" ? "ru-RU" : "en-US", { day: "2-digit", month: "short", year: "numeric" });
}

function clubHoursText() {
  const pad = h => `${String(h).padStart(2, "0")}:00`;
  return `${pad(clubInfo.openHour)} – ${pad(clubInfo.closeHour)}`;
}

/** What every tariff really gives; tariffs differ only in duration and price. */
function clubPerks() {
  const days = clubInfo.freezeDays;
  return currentApexLang === "ru"
    ? [`Доступ в зал ${clubHoursText()}`, "База упражнений с видео", "Запись на персональные тренировки",
       "Программы тренировок от тренера", "Учёт посещений и личных рекордов", `Одна заморозка до ${days} дней`]
    : [`Gym access ${clubHoursText()}`, "Exercise library with videos", "Personal session booking",
       "Workout plans from your coach", "Visit and personal record tracking", `One freeze of up to ${days} days`];
}

function renderClubHours() {
  const el = document.getElementById("footerClubHours");
  if (el) el.textContent = `${currentApexLang === "ru" ? "Часы работы" : "Opening hours"}: ${clubHoursText()}`;
}

function renderTariffCards() {
  const isRu = (currentApexLang === "ru");
  const perks = clubPerks();
  const cards = tariffsCache.filter(t => t.isActive).map(t => {
    const featured = t.type === "Quarterly";
    const perMonth = formatMoney(Math.round((t.price / t.durationMonths) * 100) / 100);
    return `
      <div class="pricing-card ${featured ? "featured" : ""}">
        <div>
          <h3 class="pricing-tier-name ${featured ? "text-lime" : ""}">${escapeHtml(t.name)}</h3>
          <div class="pricing-price-wrap">
            <span class="pricing-amount ${featured ? "text-lime" : ""}">${escapeHtml(formatMoney(t.price))}</span>
            <span class="pricing-cycle">/ ${formatDuration(t.durationMonths)}</span>
          </div>
          <p style="font-size:0.78rem; color:var(--text-gray); margin-bottom:1rem;">≈ ${escapeHtml(perMonth)} ${isRu ? "в месяц" : "per month"}</p>
          <ul class="pricing-benefits-list">
            ${perks.map(p => `<li class="pricing-benefit-item"><span class="benefit-check">✓</span> <span>${escapeHtml(p)}</span></li>`).join("")}
          </ul>
        </div>
        <button type="button" class="btn ${featured ? "btn-lime" : "btn-ghost"} btn-block" onclick="openBuyMembershipModal('${escapeHtml(t.type)}')">
          ${isRu ? "Выбрать" : "Choose"} ${escapeHtml(t.name)}
        </button>
      </div>`;
  }).join("");
  const empty = `<p style="color:var(--text-gray);">${isRu ? "Тарифы временно недоступны." : "Tariffs are temporarily unavailable."}</p>`;
  ["landingPricingGrid", "membershipTiersGrid"].forEach(id => {
    const grid = document.getElementById(id);
    if (grid) grid.innerHTML = cards || empty;
  });
}

// ==========================================================
// GATE PASS (client) AND GYM LOAD
// ==========================================================
let gatePassTimer = null;

function stopGatePassTimer() {
  if (gatePassTimer) clearInterval(gatePassTimer);
  gatePassTimer = null;
}

/** Requests a short-lived code that reception enters to let the client in. */
async function openGatePass() {
  const isRu = (currentApexLang === "ru");
  if (!currentUser) {
    showToast(isRu ? "Войдите в аккаунт, чтобы получить пропуск" : "Sign in to get a gate pass", "info");
    navigateTo("auth");
    return;
  }
  if (currentUser.role !== "User") {
    showToast(isRu ? "Пропуск по абонементу нужен только клиентам клуба." : "Gate passes are for club clients only.", "info");
    return;
  }
  await withBusyButton("gatePassRefreshBtn", async () => {
    const pass = await api("/api/check-ins/pass", "POST");
    const codeEl = document.getElementById("gatePassCode");
    const leftEl = document.getElementById("gatePassLeft");
    const expiresAt = new Date(pass.expiresAt).getTime();
    codeEl.textContent = `${pass.code.slice(0, 3)} ${pass.code.slice(3)}`;
    stopGatePassTimer();
    const tick = () => {
      const seconds = Math.max(0, Math.round((expiresAt - Date.now()) / 1000));
      leftEl.textContent = seconds > 0
        ? (isRu ? `Действует ещё ${seconds} с. Назовите код на ресепшене.` : `Valid for ${seconds}s. Show it at reception.`)
        : (isRu ? "Код истёк. Получите новый." : "The code has expired. Get a new one.");
      if (seconds === 0) {
        codeEl.textContent = "––– –––";
        stopGatePassTimer();
      }
    };
    tick();
    gatePassTimer = setInterval(tick, 1000);
    openModal("gatePassModal");
  });
}

async function loadGymLoad() {
  const el = document.getElementById("gymLoadLine");
  if (!el || !currentUser) return;
  const isRu = (currentApexLang === "ru");
  try {
    const load = await api("/api/club/load");
    el.textContent = isRu
      ? `Входов за последние 2 часа: ${load.visitsLastTwoHours} · сегодня: ${load.visitsToday}`
      : `Entries in the last 2 hours: ${load.visitsLastTwoHours} · today: ${load.visitsToday}`;
  } catch {
    el.textContent = "";
  }
}

// ==========================================================
// NOTIFICATIONS
// ==========================================================
function renderNotificationBadge(unread) {
  const badge = document.getElementById("navNotifBadge");
  if (!badge) return;
  badge.textContent = unread > 99 ? "99+" : String(unread);
  badge.classList.toggle("hidden", !unread);
}

async function refreshNotificationBadge() {
  if (!currentUser) return;
  try {
    const feed = await api("/api/notifications");
    renderNotificationBadge(feed.unread);
  } catch (err) {
    console.warn("Could not load notifications:", err);
  }
}

async function toggleNotificationsDrawer() {
  const list = document.getElementById("notificationsList");
  if (!currentUser || !list) return;
  const isRu = (currentApexLang === "ru");
  openModal("notificationsDrawer");
  list.innerHTML = `<p style="color:var(--text-gray);">${isRu ? "Загрузка…" : "Loading…"}</p>`;
  try {
    const feed = await api("/api/notifications");
    const locale = isRu ? "ru-RU" : "en-US";
    list.innerHTML = feed.items.length
      ? feed.items.map(n => `
          <div class="movement-row-item">
            <div>
              <div style="font-weight:700; font-size:0.88rem;">${escapeHtml(n.title)}</div>
              <div style="font-size:0.78rem; color:var(--text-gray);">${escapeHtml(n.message)}</div>
              <div style="font-size:0.7rem; color:var(--text-gray);">${new Date(n.createdAt).toLocaleString(locale)}</div>
            </div>
            ${n.isRead ? "" : `<span class="badge badge-Active">${isRu ? "НОВОЕ" : "NEW"}</span>`}
          </div>`).join("")
      : `<p style="color:var(--text-gray);">${isRu ? "Уведомлений пока нет." : "No notifications yet."}</p>`;
    if (feed.unread) await api("/api/notifications/read", "POST");
    renderNotificationBadge(0);
  } catch (err) {
    list.innerHTML = `<p style="color:#ff8b8b;">${escapeHtml(err.message)}</p>`;
  }
}

// ==========================================================
// PROGRESS (stored on the server)
// ==========================================================
let progressCache = { workoutDates: [], records: {} };
const LIFT_TITLES = { bench: ["Жим лёжа", "Bench press"], squat: ["Присед со штангой", "Barbell squat"], deadlift: ["Становая тяга", "Deadlift"] };
const MAX_RECORD_KG = 600;

function applyProgress(progress) {
  progressCache = { workoutDates: progress?.workoutDates || [], records: progress?.records || {} };
  renderDashboardWorkoutPlan();
  renderClientStreakFromCheckIns();
  updateClientRealMetrics();
}

async function loadProgress() {
  if (!currentUser || currentUser.role !== "User") return;
  try {
    applyProgress(await api("/api/progress"));
  } catch (err) {
    console.warn("Could not load progress:", err);
  }
}

function getCompletedWorkoutDates() {
  return progressCache.workoutDates;
}

async function unlockDailyWorkoutCompletion() {
  if (!currentUser || currentUser.role !== "User") return;
  const isRu = (currentApexLang === "ru");
  try {
    applyProgress(await api("/api/progress/workouts/today", "POST"));
    showToast(isRu ? "Тренировка за сегодня отмечена в прогрессе." : "Today's workout has been recorded.", "success");
  } catch (err) {
    showToast(err.message, "error");
  }
}

function getUserPrs() {
  return progressCache.records;
}

function openRecordModal(lift) {
  if (!currentUser || currentUser.role !== "User" || !LIFT_TITLES[lift]) return;
  document.getElementById("recordLift").value = lift;
  document.getElementById("recordModalTitle").textContent = LIFT_TITLES[lift][currentApexLang === "ru" ? 0 : 1];
  const input = document.getElementById("recordWeight");
  input.value = progressCache.records[lift] ?? "";
  openModal("recordModal");
  input.focus();
}

async function handleSaveRecord(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const lift = document.getElementById("recordLift").value;
  const raw = document.getElementById("recordWeight").value.trim();
  const weightKg = raw === "" ? null : Number(raw.replace(",", "."));
  if (weightKg !== null && !(weightKg > 0 && weightKg <= MAX_RECORD_KG)) {
    showToast(isRu ? `Укажите вес от 1 до ${MAX_RECORD_KG} кг.` : `Enter a weight between 1 and ${MAX_RECORD_KG} kg.`, "error");
    return;
  }
  await withBusyButton("recordSaveBtn", async () => {
    applyProgress(await api(`/api/progress/records/${lift}`, "PUT", { weightKg }));
    closeModal("recordModal");
    showToast(isRu ? "Личный рекорд сохранён." : "Personal record saved.", "success");
  });
}

// ==========================================================
// BOOKING SLOTS (hours, horizon and "today" come from the club)
// ==========================================================

/** Today (plus offset) as yyyy-MM-dd in the club time zone. */
function getTodayIsoLocal(offsetDays = 0) {
  const date = new Date(Date.now() + offsetDays * 86400000);
  try {
    return new Intl.DateTimeFormat("en-CA", { timeZone: clubInfo.timeZoneId, year: "numeric", month: "2-digit", day: "2-digit" }).format(date);
  } catch {
    return toLocalIsoDate(date);
  }
}

function clubTimeNow() {
  const options = { hour: "2-digit", minute: "2-digit", hourCycle: "h23" };
  try {
    return new Intl.DateTimeFormat("en-GB", { ...options, timeZone: clubInfo.timeZoneId }).format(new Date());
  } catch {
    return new Intl.DateTimeFormat("en-GB", options).format(new Date());
  }
}

/** Fills a time select with the club slots, disabling booked and past ones. */
async function fillSlotSelect({ trainerId, dateInputId, selectId, hintId, submitId, preferred }) {
  const dateInput = document.getElementById(dateInputId);
  const select = document.getElementById(selectId);
  if (!select || !dateInput) return;
  const isRu = (currentApexLang === "ru");
  const today = getTodayIsoLocal(0);
  dateInput.min = today;
  dateInput.max = getTodayIsoLocal(clubInfo.bookingHorizonDays);
  const date = dateInput.value;
  const hint = document.getElementById(hintId);
  const submit = document.getElementById(submitId);

  let occupied = [];
  if (currentUser && trainerId > 0 && date) {
    try {
      occupied = await api(`/api/bookings/slots?trainerId=${trainerId}&date=${encodeURIComponent(date)}`) || [];
    } catch (err) {
      if (hint) hint.textContent = err.message;
    }
  }
  if (dateInput.value !== date) return; // a newer request is on its way

  const taken = new Set(occupied);
  const wanted = preferred || select.value;
  const now = clubTimeNow();
  const slots = clubInfo.timeSlots.map(time => {
    const isTaken = taken.has(time);
    const isPast = date < today || (date === today && time <= now);
    const label = isTaken ? `${time} — ${isRu ? "ЗАНЯТО" : "BOOKED"}` : isPast ? `${time} — ${isRu ? "ПРОШЛО" : "PAST"}` : time;
    return { time, label, free: !isTaken && !isPast };
  });
  select.innerHTML = slots.map(s => `<option value="${s.time}" ${s.free ? "" : "disabled"}>${s.label}</option>`).join("");
  const free = slots.filter(s => s.free);
  select.value = free.some(s => s.time === wanted) ? wanted : (free[0]?.time || "");

  if (hint) {
    hint.textContent = free.length === 0
      ? (isRu ? "На эту дату свободных окон нет — выберите другой день." : "No free slots on this date — pick another day.")
      : (isRu ? `Свободных окон: ${free.length} из ${slots.length}` : `Open slots: ${free.length} of ${slots.length}`);
    hint.style.color = free.length === 0 ? "#ff6b78" : "var(--text-gray)";
  }
  if (submit) submit.disabled = free.length === 0;
}

function loadOccupiedBookingSlots() {
  return fillSlotSelect({
    trainerId: Number(document.getElementById("bookingTrainerIdInput")?.value || 0),
    dateInputId: "bookDateInput", selectId: "bookTimeInput", hintId: "bookingSlotHint", submitId: "bookSubmitBtn"
  });
}

function loadRescheduleOccupiedSlots(preferred) {
  return fillSlotSelect({
    trainerId: Number(document.getElementById("rescheduleTrainerIdInput")?.value || 0),
    dateInputId: "rescheduleDateInput", selectId: "rescheduleTimeInput", hintId: "rescheduleSlotHint", submitId: "rescheduleSubmitBtn",
    preferred: typeof preferred === "string" ? preferred : undefined
  });
}

function loadAdminBookingOccupiedSlots() {
  return fillSlotSelect({
    trainerId: Number(document.getElementById("admCreateBookTrainerSelect")?.value || 0),
    dateInputId: "admCreateBookDateInput", selectId: "admCreateBookTimeSelect", hintId: "admCreateBookSlotHint", submitId: "admCreateBookSubmitBtn"
  });
}

// ==========================================================
// TRAINER CLIENTS AND PLAN ASSIGNMENT
// ==========================================================
let trainerClientsCache = [];

function isOwnTrainerCard(coach) {
  return !!(currentUser && coach?.userId && Number(coach.userId) === Number(currentUser.id));
}

function canManagePlan(plan) {
  if (currentUser?.role === "Admin") return true;
  const own = getLinkedTrainerForCurrentUser();
  return !!own && Number(plan.trainerId) === Number(own.id);
}

async function loadTrainerClients() {
  const container = document.getElementById("trainerClientsContainer");
  if (!container || currentUser?.role !== "Trainer") return;
  const isRu = (currentApexLang === "ru");
  try {
    trainerClientsCache = await api("/api/trainers/me/clients") || [];
  } catch (err) {
    container.innerHTML = `<p style="color:#ff8b8b;">${escapeHtml(err.message)}</p>`;
    return;
  }
  container.innerHTML = trainerClientsCache.length
    ? trainerClientsCache.map(c => `
        <div class="compact-row">
          <div class="compact-row-main">
            <strong>${escapeHtml(c.name)}</strong>
            <span style="font-size:0.76rem; color:var(--text-gray);">${escapeHtml(c.email)}</span>
            ${c.phoneNumber ? `<span style="font-size:0.76rem; color:var(--accent-cyan);">📱 ${escapeHtml(c.phoneNumber)}</span>` : ""}
          </div>
        </div>`).join("")
    : `<p style="color:var(--text-gray); padding:1.5rem; text-align:center;">${isRu ? "Клиентов пока нет: они появятся после первых записей к вам." : "No clients yet: they appear after their first bookings with you."}</p>`;
}

async function openPlanAssignModal(planId) {
  const plan = workoutPlansCache.find(p => Number(p.id) === Number(planId));
  if (!plan || !canManagePlan(plan)) return;
  document.getElementById("planAssignId").value = String(plan.id);
  document.getElementById("planAssignName").textContent = plan.name;
  document.getElementById("planAssignList").innerHTML = "";
  document.getElementById("planAssignUser").innerHTML = "";
  openModal("planAssignModal");
  await renderPlanAssignees();
}

async function renderPlanAssignees() {
  const planId = Number(document.getElementById("planAssignId").value);
  const list = document.getElementById("planAssignList");
  const select = document.getElementById("planAssignUser");
  const isRu = (currentApexLang === "ru");
  try {
    const [assignees, candidates] = await Promise.all([
      api(`/api/workout-plans/${planId}/assignments`),
      currentUser.role === "Admin" ? api("/api/users?role=User&pageSize=500") : api("/api/trainers/me/clients")
    ]);
    const assigned = new Set(assignees.map(a => a.userId));
    list.innerHTML = assignees.length
      ? assignees.map(a => `
          <div class="compact-row">
            <div class="compact-row-main"><strong>${escapeHtml(a.name)}</strong> <span style="font-size:0.74rem; color:var(--text-gray);">${escapeHtml(a.email)}</span></div>
            <button type="button" class="btn-mini danger" onclick="handleUnassignPlan(${Number(a.userId)})">${isRu ? "Снять" : "Remove"}</button>
          </div>`).join("")
      : `<p style="color:var(--text-gray); font-size:0.84rem;">${isRu ? "Программа пока никому не назначена." : "The plan is not assigned yet."}</p>`;
    const free = candidates.filter(c => !assigned.has(c.id));
    select.innerHTML = free.length
      ? free.map(c => `<option value="${Number(c.id)}">${escapeHtml(c.name)} (${escapeHtml(c.email)})</option>`).join("")
      : `<option value="">${isRu ? "Нет доступных клиентов" : "No clients available"}</option>`;
  } catch (err) {
    list.innerHTML = `<p style="color:#ff8b8b;">${escapeHtml(err.message)}</p>`;
  }
}

async function handleAssignPlan(e) {
  e.preventDefault();
  const planId = Number(document.getElementById("planAssignId").value);
  const userId = Number(document.getElementById("planAssignUser").value);
  if (!userId) return;
  await withBusyButton("planAssignBtn", async () => {
    await api(`/api/workout-plans/${planId}/assignments`, "POST", { userId });
    await renderPlanAssignees();
    showToast(currentApexLang === "ru" ? "Программа назначена клиенту." : "Plan assigned.", "success");
  });
}

async function handleUnassignPlan(userId) {
  const planId = Number(document.getElementById("planAssignId").value);
  try {
    await api(`/api/workout-plans/${planId}/assignments/${userId}`, "DELETE");
    await renderPlanAssignees();
  } catch (err) {
    showToast(err.message, "error");
  }
}

// ==========================================================
// OWN PROFILE, EMAIL CHANGE, ACCOUNT DELETION
// ==========================================================
let emailChangeToken = "";

function openEditProfileModal() {
  if (!currentUser) return;
  const set = (id, value) => { document.getElementById(id).value = value; };
  set("editProfileNameInput", currentUser.name || "");
  set("editProfilePhone", currentUser.phoneNumber || "");
  ["editProfileCurrPass", "editProfileNewPass", "emailChangeNew", "emailChangePass", "emailChangeCode", "deleteAccountPass"].forEach(id => set(id, ""));
  document.getElementById("editProfileTwoFactor").checked = !!currentUser.twoFactorEnabled;
  document.getElementById("emailChangeCurrent").textContent = currentUser.email;
  document.getElementById("emailChangeConfirm").classList.add("hidden");
  emailChangeToken = "";
  openModal("editProfileModal");
}

function acceptNewSession(response) {
  currentUser = toProfile(response);
  cacheProfile(currentUser);
  rememberLogin(currentUser);
  renderAuthState();
}

async function handleSaveOwnAuthProfile(e) {
  e.preventDefault();
  if (!currentUser) return;
  const isRu = (currentApexLang === "ru");
  const name = document.getElementById("editProfileNameInput").value.trim();
  const phoneNumber = document.getElementById("editProfilePhone").value.trim() || null;
  const twoFactorEnabled = document.getElementById("editProfileTwoFactor").checked;
  const currentPassword = document.getElementById("editProfileCurrPass").value || null;
  const newPassword = document.getElementById("editProfileNewPass").value || null;

  if (name.length < 2) {
    showToast(isRu ? "Имя должно содержать минимум 2 символа." : "Name must be at least 2 characters.", "error");
    return;
  }
  const sensitive = newPassword || twoFactorEnabled !== !!currentUser.twoFactorEnabled;
  if (sensitive && !currentPassword) {
    showToast(isRu ? "Для смены пароля или 2FA укажите текущий пароль." : "Enter your current password to change the password or 2FA.", "error");
    return;
  }
  await withBusyButton("editProfileSaveBtn", async () => {
    acceptNewSession(await api("/api/auth/me", "PUT", { name, phoneNumber, twoFactorEnabled, currentPassword, newPassword }));
    closeModal("editProfileModal");
    if (currentUser.role === "Trainer") {
      await loadCoaches();
      await loadTrainerWorkspace();
    }
    showToast(isRu ? "Профиль обновлён." : "Profile updated.", "success");
  });
}

async function handleEmailChangeRequest() {
  const isRu = (currentApexLang === "ru");
  const newEmail = document.getElementById("emailChangeNew").value.trim();
  const currentPassword = document.getElementById("emailChangePass").value;
  if (!newEmail || !currentPassword) {
    showToast(isRu ? "Укажите новый Email и текущий пароль." : "Enter the new email and your password.", "error");
    return;
  }
  await withBusyButton("emailChangeSendBtn", async () => {
    const res = await api("/api/auth/me/email", "POST", { newEmail, currentPassword });
    emailChangeToken = res.challengeToken;
    document.getElementById("emailChangeConfirm").classList.remove("hidden");
    document.getElementById("emailChangeCode").focus();
    showToast(isRu ? `Код отправлен на ${newEmail}` : `A code was sent to ${newEmail}`, "success");
  });
}

async function handleEmailChangeConfirm() {
  const isRu = (currentApexLang === "ru");
  const code = document.getElementById("emailChangeCode").value.trim();
  if (!/^\d{6}$/.test(code)) {
    showToast(isRu ? "Введите 6-значный код" : "Enter the 6-digit code", "error");
    return;
  }
  await withBusyButton("emailChangeConfirmBtn", async () => {
    acceptNewSession(await api("/api/auth/me/email/confirm", "POST", { challengeToken: emailChangeToken, code }));
    closeModal("editProfileModal");
    showToast(isRu ? "Email изменён." : "Email changed.", "success");
  });
}

async function handleDeleteOwnAccount() {
  const isRu = (currentApexLang === "ru");
  const currentPassword = document.getElementById("deleteAccountPass").value;
  if (!currentPassword) {
    showToast(isRu ? "Введите текущий пароль." : "Enter your current password.", "error");
    return;
  }
  if (!confirm(isRu
    ? "Удалить аккаунт без возможности восстановления? Абонементы будут отменены; остаток на кошельке выдаётся на ресепшене."
    : "Delete your account permanently? Memberships are cancelled; any wallet balance is settled at reception.")) return;
  await withBusyButton("deleteAccountBtn", async () => {
    await api("/api/auth/me", "DELETE", { currentPassword });
    localStorage.removeItem(KEY_LAST_LOGIN);
    endSession(isRu ? "Аккаунт удалён." : "Account deleted.");
  });
}

// ==========================================================
// ADMIN: USERS
// ==========================================================
const USERS_PAGE_SIZE = 60;
let adminUserList = { items: [], total: 0, page: 1 };
let adminUserSearchTimer = null;
let adminUserRequest = 0;

/** Server-side search with "load more"; the unfiltered cache used by pickers is kept separately. */
async function loadAdminUserList(page = 1) {
  if (currentUser?.role !== "Admin") return;
  const params = new URLSearchParams({ page: String(page), pageSize: String(USERS_PAGE_SIZE) });
  const search = document.getElementById("admUserSearch")?.value.trim();
  if (search) params.set("search", search);
  if (adminUserRoleFilter !== "all") params.set("role", adminUserRoleFilter);
  const request = ++adminUserRequest;
  try {
    const result = await apiPage(`/api/users?${params}`);
    if (request !== adminUserRequest) return;
    adminUserList = { items: page === 1 ? result.items : adminUserList.items.concat(result.items), total: result.total, page };
    renderAdminUsers();
  } catch (err) {
    showToast(err.message, "error");
  }
}

function onAdminUserSearchInput() {
  clearTimeout(adminUserSearchTimer);
  adminUserSearchTimer = setTimeout(() => loadAdminUserList(1), 300);
}

function setAdminUserRoleFilter(role, btnEl) {
  adminUserRoleFilter = role;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  loadAdminUserList(1);
}

function findAdminUser(userId) {
  return adminUserList.items.concat(adminUsersCache).find(u => Number(u.id) === Number(userId)) || null;
}

async function adminSetBlocked(userId, blocked) {
  const user = findAdminUser(userId);
  const isRu = (currentApexLang === "ru");
  if (!user) return;
  if (blocked && !confirm(isRu ? `Заблокировать ${user.name}? Вход закроется сразу, предстоящие записи будут отменены.` : `Block ${user.name}? Access is revoked immediately and upcoming bookings are cancelled.`)) return;
  try {
    await api(`/api/users/${userId}/blocked`, "PUT", { blocked });
    showToast(blocked ? (isRu ? "Пользователь заблокирован." : "User blocked.") : (isRu ? "Пользователь разблокирован." : "User unblocked."), "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message, "error");
  }
}

async function adminDeleteUser(userId) {
  const user = findAdminUser(userId);
  const isRu = (currentApexLang === "ru");
  if (!user) return;
  if (!confirm(isRu
    ? `Удалить аккаунт ${user.name} (${user.email})? Личные данные будут стёрты без возможности восстановления.`
    : `Delete ${user.name} (${user.email})? Personal data is erased permanently.`)) return;
  try {
    const res = await api(`/api/users/${userId}`, "DELETE");
    showToast(res?.message || (isRu ? "Аккаунт удалён." : "Account deleted."), "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message, "error");
  }
}

// ==========================================================
// ADMIN: TRAINER ARCHIVE
// ==========================================================
let adminTrainerList = [];

async function handleRestoreTrainer(id) {
  try {
    await api(`/api/trainers/${id}/restore`, "POST");
    showToast(currentApexLang === "ru" ? "Тренер восстановлен из архива." : "Coach restored.", "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message, "error");
  }
}

// ==========================================================
// ADMIN: REVENUE, TARIFFS, AUDIT LOG
// ==========================================================
function revenueRangeQuery() {
  const params = new URLSearchParams();
  const from = document.getElementById("revFrom")?.value;
  const to = document.getElementById("revTo")?.value;
  if (from) params.set("from", from);
  if (to) params.set("to", to);
  return params.toString();
}

async function loadRevenueReport() {
  const box = document.getElementById("revenueReport");
  if (!box) return;
  const isRu = (currentApexLang === "ru");
  try {
    const r = await api(`/api/analytics/revenue?${revenueRangeQuery()}`);
    document.getElementById("revFrom").value = r.from;
    document.getElementById("revTo").value = r.to;
    document.getElementById("revCsvLink").href = `/api/analytics/revenue.csv?${revenueRangeQuery()}`;
    const rows = [
      [isRu ? "Итого" : "Total", formatMoney(r.total)],
      [isRu ? "Продажи с кошелька" : "Wallet sales", formatMoney(r.walletSales)],
      [isRu ? "Продажи на ресепшене" : "Reception sales", formatMoney(r.receptionSales)],
      [isRu ? "Возвраты" : "Refunds", formatMoney(r.refunds)],
      [isRu ? "Платежей" : "Payments", String(r.paymentsCount)]
    ];
    box.innerHTML = rows.map(([label, value]) => `
      <div class="role-kpi-card"><span class="role-kpi-label">${label}</span><span class="role-kpi-value">${escapeHtml(value)}</span></div>`).join("");
  } catch (err) {
    box.innerHTML = `<p style="color:#ff8b8b;">${escapeHtml(err.message)}</p>`;
  }
}

function renderTariffEditor() {
  const box = document.getElementById("tariffEditor");
  if (!box) return;
  const isRu = (currentApexLang === "ru");
  box.innerHTML = tariffsCache.map(t => {
    const type = escapeHtml(t.type);
    return `
      <form class="tariff-row" onsubmit="handleSaveTariff(event, '${type}')">
        <label for="tariffName-${type}">${type} · ${formatDuration(t.durationMonths)}</label>
        <input type="text" id="tariffName-${type}" class="auth-input" value="${escapeHtml(t.name)}" required maxlength="60">
        <input type="number" id="tariffPrice-${type}" class="auth-input" value="${Number(t.price)}" min="0.01" step="0.01" required aria-label="${isRu ? "Цена" : "Price"}">
        <label class="check-row" for="tariffActive-${type}"><input type="checkbox" id="tariffActive-${type}" ${t.isActive ? "checked" : ""}> <span>${isRu ? "Продаётся" : "On sale"}</span></label>
        <button type="submit" id="tariffSave-${type}" class="btn btn-lime btn-sm">${isRu ? "Сохранить" : "Save"}</button>
      </form>`;
  }).join("");
}

async function handleSaveTariff(e, type) {
  e.preventDefault();
  const payload = {
    name: document.getElementById(`tariffName-${type}`).value.trim(),
    price: Number(document.getElementById(`tariffPrice-${type}`).value),
    isActive: document.getElementById(`tariffActive-${type}`).checked
  };
  await withBusyButton(`tariffSave-${type}`, async () => {
    await api(`/api/tariffs/${type}`, "PUT", payload);
    await loadTariffs();
    renderTariffEditor();
    showToast(currentApexLang === "ru" ? "Тариф сохранён." : "Tariff saved.", "success");
  });
}

async function loadAuditLog() {
  const box = document.getElementById("auditLog");
  if (!box) return;
  const isRu = (currentApexLang === "ru");
  try {
    const entries = await api("/api/audit?pageSize=100") || [];
    box.innerHTML = entries.length
      ? entries.map(a => `
          <div class="compact-row">
            <div class="compact-row-main" style="flex-wrap:wrap;">
              <span style="font-size:0.74rem; color:var(--text-gray);">${new Date(a.createdAt).toLocaleString(isRu ? "ru-RU" : "en-US")}</span>
              <strong>${escapeHtml(a.action)}</strong>
              <span style="font-size:0.76rem; color:var(--text-gray);">#${Number(a.actorUserId || 0)} → ${escapeHtml(a.targetType)} ${Number(a.targetId || 0)}</span>
              <span style="font-size:0.76rem; overflow-wrap:anywhere;">${escapeHtml(a.details)}</span>
            </div>
          </div>`).join("")
      : `<p style="color:var(--text-gray);">${isRu ? "Журнал пуст." : "The log is empty."}</p>`;
  } catch (err) {
    box.innerHTML = `<p style="color:#ff8b8b;">${escapeHtml(err.message)}</p>`;
  }
}

async function loadAdminFinance() {
  await loadTariffs();
  renderTariffEditor();
  await Promise.all([loadRevenueReport(), loadAuditLog()]);
}

// Escape closes the topmost open dialog through its own close button (so its cleanup runs).
document.addEventListener("keydown", event => {
  if (event.key !== "Escape") return;
  const open = [...document.querySelectorAll('[role="dialog"]:not(.hidden)')].pop();
  open?.querySelector(".modal-close-btn")?.click();
});

// ==========================================================
// COACH SPECIALIZATIONS (a list stored on the server)
// ==========================================================
let specializationsCache = [];

async function loadSpecializations() {
  try {
    specializationsCache = await api("/api/specializations") || [];
  } catch (err) {
    console.warn("Could not load specializations:", err);
  }
  fillSpecializationSelect("regTrSpec");
  renderSpecializationManager();
}

/** Fills a select with the list. A current value that was removed from the list stays selectable. */
function fillSpecializationSelect(selectId, current) {
  const select = document.getElementById(selectId);
  if (!select) return;
  const wanted = current ?? select.value;
  const names = specializationsCache.map(s => s.name);
  if (wanted && !names.includes(wanted)) names.unshift(wanted);
  const placeholder = currentApexLang === "ru" ? "Выберите специализацию" : "Choose a specialization";
  select.innerHTML = `<option value="">${placeholder}</option>`
    + names.map(n => `<option value="${escapeHtml(n)}">${escapeHtml(n)}</option>`).join("");
  select.value = wanted || "";
}

function renderSpecializationManager() {
  const box = document.getElementById("specList");
  if (!box) return;
  const remove = currentApexLang === "ru" ? "Удалить" : "Remove";
  box.innerHTML = specializationsCache.map(s => `
    <span class="spec-chip">${escapeHtml(s.name)}
      <button type="button" onclick="handleDeleteSpecialization(${Number(s.id)})" aria-label="${remove}: ${escapeHtml(s.name)}" title="${remove}">✕</button>
    </span>`).join("");
}

async function handleAddSpecialization(e) {
  e.preventDefault();
  const input = document.getElementById("specNewName");
  await withBusyButton("specAddBtn", async () => {
    await api("/api/specializations", "POST", { name: input.value.trim() });
    input.value = "";
    await loadSpecializations();
  });
}

async function handleDeleteSpecialization(id) {
  const entry = specializationsCache.find(s => Number(s.id) === Number(id));
  if (!entry) return;
  if (!confirm(currentApexLang === "ru"
    ? `Убрать «${entry.name}» из списка? У тренеров, которые её выбрали, она сохранится.`
    : `Remove "${entry.name}" from the list? Coaches who chose it keep it.`)) return;
  try {
    await api(`/api/specializations/${id}`, "DELETE");
    await loadSpecializations();
  } catch (err) {
    showToast(err.message, "error");
  }
}
