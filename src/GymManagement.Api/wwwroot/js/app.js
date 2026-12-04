let currentUser = null;
let exercisesCache = [];
let trainersCache = [];
let activePlayerExercise = null;
let playerCurrentSet = 1;
let playerWeight = 70;
let playerReps = 10;
let restTimerInterval = null;
let playerStopwatchInterval = null;
let playerElapsedSeconds = 0;
let currentActiveView = "landing";
let activeCoachCategory = "All";

function escapeHtml(str) {
  if (str === null || str === undefined) return "";
  return String(str)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#039;");
}

function sanitizeUrl(url, fallback = "") {
  if (!url || typeof url !== "string") return fallback;
  const trimmed = url.trim();
  if (!trimmed) return fallback;
  if ((trimmed.startsWith("/images/") || trimmed.startsWith("/uploads/")) && !trimmed.includes("..")) {
    return trimmed;
  }
  if (/^https?:\/\//i.test(trimmed)) {
    return trimmed;
  }
  if (/^data:image\/(jpeg|jpg|png|webp|gif);base64,[A-Za-z0-9+/=]+$/i.test(trimmed)) {
    return trimmed;
  }
  return fallback;
}

function togglePasswordVisibility(inputId, btnEl) {
  const input = document.getElementById(inputId);
  if (!input) return;
  const show = input.type === "password";
  input.type = show ? "text" : "password";
  if (btnEl) btnEl.textContent = show ? "🙈" : "👁️";
}

function canEditMedia() {
  return !!(currentUser && (currentUser.role === "Admin" || currentUser.role === "Trainer"));
}

document.addEventListener("DOMContentLoaded", () => {
  // The session itself lives in an HttpOnly cookie; only the profile is cached for the first paint.
  currentUser = readCachedProfile();

  const savedLang = localStorage.getItem("apex_lang") || "ru";
  currentApexLang = savedLang;

  restoreListViewSwitches();
  populateRememberedLogin();

  renderAuthState();
  if (!currentUser) {
    loadExercises();
  }
  loadClubInfo().then(loadTariffs);
  loadCoaches();

  setupScrollEffects();
  setupScrollObserver();

  // Initialize Bilingual System (Russian & English only)
  setLanguage(savedLang);
  if (currentUser) {
    navigateTo(getDefaultHomeView(currentUser.role));
    refreshSession();
  }
});

function translateTerm(term) {
  if (!term) return "";
  const lang = currentApexLang || "ru";
  if (i18nTerms[lang]) {
    if (i18nTerms[lang][term]) return i18nTerms[lang][term];
    const lower = term.toLowerCase();
    for (const [k, v] of Object.entries(i18nTerms[lang])) {
      if (k.toLowerCase() === lower) return v;
    }
  }
  return term;
}

let currentApexLang = "ru";

function setLanguage(lang) {
  if (!i18nData[lang]) return;
  currentApexLang = lang;
  try {
    localStorage.setItem("apex_lang", lang);
  } catch (err) {
    console.warn("Storage warning:", err);
  }
  document.documentElement.lang = lang;
  document.title = (lang === "ru") ? "APEX GYM — Создан Дисциплиной | Премиальный Клуб & Цифровая Экосистема" : "APEX GYM — Built By Discipline | Performance Club & Digital Ecosystem";

  // Update active states on switcher buttons
  const isRu = (lang === "ru");
  ["langBtnRu", "mobileLangBtnRu"].forEach(id => {
    const btn = document.getElementById(id);
    if (btn) btn.classList.toggle("active", isRu);
  });
  ["langBtnEn", "mobileLangBtnEn"].forEach(id => {
    const btn = document.getElementById(id);
    if (btn) btn.classList.toggle("active", !isRu);
  });

  // Update all elements with data-i18n
  const dict = i18nData[lang];
  document.querySelectorAll("[data-i18n]").forEach(el => {
    const key = el.getAttribute("data-i18n");
    if (dict && dict[key] !== undefined) {
      el.innerHTML = dict[key];
    }
  });

  // Update input placeholders with data-i18n-placeholder
  document.querySelectorAll("[data-i18n-placeholder]").forEach(el => {
    const key = el.getAttribute("data-i18n-placeholder");
    if (dict && dict[key] !== undefined) {
      el.placeholder = dict[key];
    }
  });

  // Update select option text with data-i18n
  document.querySelectorAll("option[data-i18n]").forEach(opt => {
    const key = opt.getAttribute("data-i18n");
    if (dict && dict[key] !== undefined) {
      opt.textContent = dict[key];
    }
  });

  // Re-render exercises with updated localized badges and buttons
  if (typeof exercisesCache !== "undefined" && exercisesCache.length) {
    filterExercisesCombined(document.getElementById("exerciseSearchInput")?.value || "");
  }

  // Re-render dashboard greeting with proper localized language
  updateDashboardData();

  // Update role badge in navbar
  if (typeof currentUser !== "undefined" && currentUser) {
    const navUserRole = document.getElementById("navUserRoleBadge");
    if (navUserRole) {
      const rawRole = (currentUser.role || "MEMBER").toUpperCase();
      navUserRole.textContent = isRu
        ? (rawRole === "ADMIN" ? "АДМИН" : rawRole === "TRAINER" ? "ТРЕНЕР" : "АТЛЕТ")
        : rawRole;
    }
  }

  // Update user pass card in membership view
  if (typeof userActiveMembership !== "undefined") {
    renderUserPassCard(userActiveMembership);
  }

  // Update membership checkout summary box
  if (typeof updateMembershipSummaryBox === "function") {
    updateMembershipSummaryBox();
  }

  // Update Top-Up modal submit button label
  if (typeof updateTopUpSubmitBtnText === "function") {
    updateTopUpSubmitBtnText(document.getElementById("topUpAmountInput")?.value || 100);
  }

  // Re-render coaches with updated localized labels & active filter
  if (typeof trainersCache !== "undefined" && trainersCache.length) {
    if (typeof applyCoachFilter === "function") {
      applyCoachFilter(activeCoachCategory);
    } else {
      renderCoaches(trainersCache);
    }
  }

  // Re-render wallet transactions with localized dates and texts
  if (typeof renderWalletTransactions === "function" && typeof userWallet !== "undefined" && userWallet && userWallet.transactions) {
    renderWalletTransactions(userWallet.transactions);
  }

  // Re-render role workspaces and bookings on language switch
  if (typeof renderRoleChrome === "function") renderRoleChrome();
  if (typeof updateAuthPortalCopy === "function") updateAuthPortalCopy();
  if (typeof renderRegStepChrome === "function") renderRegStepChrome();
  renderClubHours();
  renderTariffCards();
  if (typeof renderLandingCoaches === "function") renderLandingCoaches();
  if (typeof renderDashboardWorkoutPlan === "function") renderDashboardWorkoutPlan();
  if (typeof renderClientStreakFromCheckIns === "function") renderClientStreakFromCheckIns();
  if (typeof updateClientRealMetrics === "function") updateClientRealMetrics();
  if (typeof renderClientBookings === "function") renderClientBookings();
  if (typeof renderDashboardBookings === "function") renderDashboardBookings();
  if (typeof renderWorkoutPlansList === "function") renderWorkoutPlansList();
  if (currentActiveView === "trainer" && typeof renderTrainerActiveTab === "function") renderTrainerActiveTab();
  if (currentActiveView === "admin" && typeof renderAdminActiveTab === "function") renderAdminActiveTab();
}

function setupScrollEffects() {
  const navbar = document.getElementById("siteNavbar");
  window.addEventListener("scroll", () => {
    if (!navbar) return;
    if (window.scrollY > 40) {
      navbar.classList.add("navbar-scrolled");
    } else {
      navbar.classList.remove("navbar-scrolled");
    }
  }, { passive: true });
}

function setupScrollObserver() {
  const reveals = document.querySelectorAll(".reveal-on-scroll");
  if (!("IntersectionObserver" in window)) {
    reveals.forEach(r => r.classList.add("is-revealed"));
    return;
  }
  const observer = new IntersectionObserver((entries) => {
    entries.forEach(entry => {
      if (entry.isIntersecting) {
        entry.target.classList.add("is-revealed");
        observer.unobserve(entry.target);
      }
    });
  }, { threshold: 0.1, rootMargin: "0px 0px -40px 0px" });

  reveals.forEach(r => observer.observe(r));
}

// TOAST SYSTEM (STRICT SINGLE-TOAST)
let activeToastTimer = null;

function showToast(message, type = "info") {
  const container = document.getElementById("toastContainer");
  if (!container) return;

  // Clear any pending timeout and wipe container completely — always only 1 toast
  if (activeToastTimer) {
    clearTimeout(activeToastTimer);
    activeToastTimer = null;
  }
  container.innerHTML = "";

  const toast = document.createElement("div");
  toast.className = `toast ${type}`;
  toast.dataset.msg = message;
  toast.style.cursor = "pointer";
  toast.title = (currentApexLang === "ru") ? "Нажмите, чтобы закрыть" : "Click to dismiss";
  toast.innerHTML = `<span>${type === 'success' ? '⚡' : type === 'error' ? '✕' : 'ℹ'}</span> <span>${escapeHtml(message)}</span>`;
  
  toast.onclick = () => {
    toast.style.opacity = "0";
    setTimeout(() => toast.remove(), 150);
  };

  container.appendChild(toast);
  activeToastTimer = setTimeout(() => {
    if (toast.parentElement) {
      toast.style.opacity = "0";
      setTimeout(() => toast.remove(), 250);
    }
  }, 3000);
}

// API WRAPPER
/** Paths where HTTP 401 means "wrong credentials", not "the session ended". */
const CREDENTIAL_PATHS = ["/api/auth/login", "/api/auth/verify-login-otp", "/api/auth/resend-login-otp", "/api/auth/logout"];

/**
 * Calls the API with the session cookie.
 * @param {string} path Absolute API path.
 * @param {string} [method] HTTP method.
 * @param {object|FormData|null} [data] JSON body, or form data for uploads.
 * @returns {Promise<any>} Parsed response body.
 * @throws {Error & {status?: number, errors?: object}} On network or HTTP failure.
 */
async function api(path, method = "GET", data = null, onResponse = null) {
  const options = { method, headers: {}, credentials: "same-origin" };
  if (data instanceof FormData) {
    options.body = data;
  } else if (data) {
    options.headers["Content-Type"] = "application/json";
    options.body = JSON.stringify(data);
  }

  const isRu = (currentApexLang === "ru");
  let res;
  try {
    res = await fetch(path, options);
  } catch {
    throw new Error(isRu ? "Нет связи с сервером. Проверьте подключение." : "Cannot reach the server. Check your connection.");
  }

  let body = null;
  const text = await res.text();
  if (text) {
    try { body = JSON.parse(text); } catch { body = text; }
  }

  if (res.ok) {
    onResponse?.(res);
    return body;
  }

  if (res.status === 401 && currentUser && !CREDENTIAL_PATHS.includes(path)) {
    endSession(isRu ? "Сессия завершена. Войдите снова." : "Your session has ended. Please sign in again.");
  }
  let errMsg = body?.message || body?.title || body?.detail;
  if (!errMsg && body?.errors && typeof body.errors === "object") {
    const firstKey = Object.keys(body.errors).find(k => k !== "actualRole" && k !== "registrationPending");
    if (firstKey && Array.isArray(body.errors[firstKey])) errMsg = body.errors[firstKey][0];
  }
  if (!errMsg && res.status === 429) {
    errMsg = isRu ? "Слишком много запросов. Подождите минуту." : "Too many requests. Wait a minute.";
  }
  const err = new Error(errMsg || (typeof body === "string" && body.trim() ? body : `Ошибка запроса к серверу (HTTP ${res.status})`));
  err.status = res.status;
  err.errors = body?.errors || null;
  err.actualRole = body?.errors?.actualRole?.[0] || null;
  err.registrationPending = body?.errors?.registrationPending?.[0] === "true";
  throw err;
}

/** A page of a list endpoint together with the total number of matches. */
async function apiPage(path) {
  let total = 0;
  const items = await api(path, "GET", null, res => { total = Number(res.headers.get("X-Total-Count") || 0); });
  return { items: Array.isArray(items) ? items : [], total };
}

// NAVIGATION SYSTEM
function getDefaultHomeView(role) {
  if (role === "Admin") return "admin";
  if (role === "Trainer") return "trainer";
  return "dashboard";
}

function navigateTo(viewName) {
  const isRu = (currentApexLang === "ru");
  const role = currentUser?.role || "Guest";
  const guestAllowed = ["landing", "auth", "exercises", "coaches"];
  const userAllowed = ["dashboard", "coaches", "plans", "exercises", "membership", "progress", "achievements", "profile"];

  if (!currentUser) {
    if (!guestAllowed.includes(viewName)) {
      showToast(isRu ? "Войдите в аккаунт для доступа к этому разделу" : "Please sign in to access this section", "info");
      viewName = "auth";
    }
  } else if (role === "Admin") {
    viewName = "admin";
  } else if (role === "Trainer") {
    viewName = "trainer";
  } else if (!userAllowed.includes(viewName)) {
    if (viewName === "admin") {
      showToast(isRu ? "Раздел доступен только администратору" : "Administrators only", "error");
    } else if (viewName === "trainer") {
      showToast(isRu ? "Раздел доступен только тренеру" : "Trainers only", "error");
    }
    viewName = "dashboard";
  }

  currentActiveView = viewName;
  const allViews = [
    "landing", "auth", "dashboard", "exercises", "progress",
    "coaches", "membership", "achievements", "profile",
    "plans", "trainer", "admin"
  ];

  allViews.forEach(v => {
    const el = document.getElementById(`view-${v}`);
    if (el) el.classList.toggle("hidden", v !== viewName);

    const navBtn = document.getElementById(`nav-${v}`);
    if (navBtn) navBtn.classList.toggle("active", v === viewName);

    const dockBtn = document.getElementById(`dock-${v}`);
    if (dockBtn) dockBtn.classList.toggle("active", v === viewName);
  });

  window.scrollTo({ top: 0, behavior: viewName === "auth" ? "instant" : "smooth" });

  if (currentUser) refreshNotificationBadge();
  if (viewName === "landing") renderLandingCoaches();
  if (viewName === "dashboard") {
    loadGymLoad();
    loadProgress();
    updateDashboardData();
    loadClientBookings();
    loadClientCheckIns();
    loadWorkoutPlansCache().then(() => renderDashboardWorkoutPlan());
    renderClientStreakFromCheckIns();
    updateClientRealMetrics();
  }
  if (viewName === "progress" || viewName === "achievements" || viewName === "profile") {
    if (currentUser && currentUser.role === "User") {
      loadProgress();
      loadClientCheckIns();
      loadClientBookings();
      loadUserMembership().then(() => updateClientRealMetrics());
      updateClientRealMetrics();
    }
  }
  if (viewName === "membership") loadUserMembership();
  if (viewName === "coaches") {
    loadCoaches();
    if (currentUser && currentUser.role === "User") loadClientBookings();
  }
  if (viewName === "plans") loadWorkoutPlansView();
  if (viewName === "trainer") loadTrainerWorkspace();
  if (viewName === "admin") loadAdminWorkspace();
}

function scrollToLandingSection(sectionId) {
  if (currentUser) {
    navigateTo(getDefaultHomeView(currentUser.role));
    return;
  }

  const scrollWithOffset = (id) => {
    const el = document.getElementById(id);
    if (!el) return;
    const nav = document.getElementById("siteNavbar");
    const navHeight = nav ? nav.offsetHeight : 80;
    const targetY = el.getBoundingClientRect().top + window.pageYOffset - navHeight - 24;
    window.scrollTo({ top: Math.max(0, targetY), behavior: "smooth" });
  };

  if (currentActiveView !== "landing") {
    navigateTo("landing");
    setTimeout(() => scrollWithOffset(sectionId), 150);
  } else {
    scrollWithOffset(sectionId);
  }
}

function toggleMobileMenu() {
  const drawer = document.getElementById("mobileNavDrawer");
  const toggle = document.getElementById("mobileNavToggle");
  if (drawer) drawer.classList.toggle("hidden");
  if (toggle) toggle.classList.toggle("open");
}

function handleBrandClick() {
  if (currentUser) {
    navigateTo(getDefaultHomeView(currentUser.role));
  } else {
    scrollToLandingSection('hero');
  }
}

function handleLandingStartTraining() {
  if (currentUser) {
    navigateTo(getDefaultHomeView(currentUser.role));
  } else {
    navigateTo("auth");
  }
}

function renderRoleChrome() {
  const isRu = (currentApexLang === "ru");
  const role = currentUser?.role || "Guest";

  // 1. Update #view-coaches heading & subtitle per role
  const cTitle = document.getElementById("coachesViewTitle");
  const cSub = document.getElementById("coachesViewSub");
  if (cTitle && cSub) {
    if (role === "Admin") {
      cTitle.textContent = isRu ? "УПРАВЛЕНИЕ ТРЕНЕРАМИ" : "COACHES MANAGEMENT";
      cSub.textContent = isRu ? "Редактирование профилей, специализаций и тренерского штата клуба" : "Manage coach profiles, specialties and coaching staff";
    } else if (role === "Trainer") {
      cTitle.textContent = isRu ? "ТРЕНЕРСКИЙ ШТАБ" : "COACHING STAFF";
      cSub.textContent = isRu ? "Ваш тренерский профиль и коллеги по клубу APEX" : "Your coach profile and APEX club colleagues";
    } else {
      cTitle.textContent = isRu ? "НАЙТИ ТРЕНЕРА" : "FIND A COACH";
      cSub.textContent = isRu ? "Биомеханика мирового класса, олимпийские тренеры и сертифицированные мастера" : "World-class biomechanics, Olympic coaches & certified specialists";
    }
  }

  // 2. Rebuild #mobileDock per role (strictly isolated per role)
  const dock = document.getElementById("mobileDock");
  if (dock) {
    let dockItems;
    if (role === "Admin") {
      dockItems = [
        { id: "dock-adm-bookings", action: "switchAdminTabByName('bookings')", active: adminActiveTab === "bookings", icon: "📅", label: isRu ? "Записи" : "Bookings" },
        { id: "dock-adm-memberships", action: "switchAdminTabByName('memberships')", active: adminActiveTab === "memberships", icon: "🎟️", label: isRu ? "Абонементы" : "Passes" },
        { id: "dock-adm-trainers", action: "switchAdminTabByName('trainers')", active: adminActiveTab === "trainers", icon: "🏋️", label: isRu ? "Тренеры" : "Coaches" },
        { id: "dock-adm-catalog", action: "switchAdminTabByName('catalog')", active: adminActiveTab === "catalog", icon: "🎬", label: isRu ? "Каталог" : "Catalog" },
        { id: "dock-adm-users", action: "switchAdminTabByName('users')", active: adminActiveTab === "users", icon: "👥", label: isRu ? "СКУД" : "Users" }
      ];
    } else if (role === "Trainer") {
      dockItems = [
        { id: "dock-tr-bookings", action: "switchTrainerTabByName('bookings')", active: trainerActiveTab === "bookings", icon: "📅", label: isRu ? "Записи" : "Bookings" },
        { id: "dock-tr-plans", action: "switchTrainerTabByName('plans')", active: trainerActiveTab === "plans", icon: "📋", label: isRu ? "Программы" : "Plans" },
        { id: "dock-tr-media", action: "switchTrainerTabByName('media')", active: trainerActiveTab === "media", icon: "🎬", label: isRu ? "Медиа" : "Media" },
        { id: "dock-tr-profile", action: "switchTrainerTabByName('profile')", active: trainerActiveTab === "profile", icon: "👤", label: isRu ? "Профиль" : "Profile" }
      ];
    } else if (role === "User") {
      dockItems = [
        { id: "dock-dashboard", action: "navigateTo('dashboard')", active: currentActiveView === "dashboard", icon: "🎯", label: isRu ? "Кабинет" : "Dashboard" },
        { id: "dock-coaches", action: "navigateTo('coaches')", active: currentActiveView === "coaches", icon: "🏋️", label: isRu ? "Тренеры" : "Coaches" },
        { id: "dock-membership", action: "navigateTo('membership')", active: currentActiveView === "membership", icon: "🎟️", label: isRu ? "Пропуск" : "Pass" },
        { id: "dock-exercises", action: "navigateTo('exercises')", active: currentActiveView === "exercises", icon: "💪", label: isRu ? "Упражнения" : "Workouts" },
        { id: "dock-profile", action: "navigateTo('profile')", active: currentActiveView === "profile", icon: "👤", label: isRu ? "Профиль" : "Profile" }
      ];
    } else {
      dockItems = [
        { id: "dock-landing", action: "navigateTo('landing')", active: currentActiveView === "landing", icon: "⚡", label: isRu ? "Главная" : "Home" },
        { id: "dock-exercises", action: "navigateTo('exercises')", active: currentActiveView === "exercises", icon: "💪", label: isRu ? "Упражнения" : "Workouts" },
        { id: "dock-coaches", action: "navigateTo('coaches')", active: currentActiveView === "coaches", icon: "🏋️", label: isRu ? "Тренеры" : "Coaches" },
        { id: "dock-auth", action: "navigateTo('auth')", active: currentActiveView === "auth", icon: "🔑", label: isRu ? "Войти" : "Sign In" }
      ];
    }

    dock.innerHTML = dockItems.map(it => `
      <button type="button" class="mobile-dock-btn ${it.active ? 'active' : ''}" id="${it.id}" onclick="${it.action}">
        <span class="dock-icon">${it.icon}</span>
        <span>${escapeHtml(it.label)}</span>
      </button>
    `).join("");
  }

  // 3. Rebuild #mobileNavLinksContainer & #mobileDrawerFooterWrap strictly per role
  const linksBox = document.getElementById("mobileNavLinksContainer");
  const footerBox = document.getElementById("mobileDrawerFooterWrap");
  if (linksBox) {
    if (role === "Admin") {
      linksBox.innerHTML = `
        <button onclick="toggleMobileMenu(); switchAdminTabByName('bookings');">${isRu ? '01. ЗАПИСИ КЛИЕНТОВ 📅' : '01. BOOKINGS 📅'}</button>
        <button onclick="toggleMobileMenu(); switchAdminTabByName('memberships');">${isRu ? '02. АБОНЕМЕНТЫ КЛУБА 🎟️' : '02. MEMBERSHIPS 🎟️'}</button>
        <button onclick="toggleMobileMenu(); switchAdminTabByName('trainers');">${isRu ? '03. ТРЕНЕРСКИЙ ШТАТ 🏋️' : '03. COACHES 🏋️'}</button>
        <button onclick="toggleMobileMenu(); switchAdminTabByName('catalog');">${isRu ? '04. УПРАЖНЕНИЯ И ПРОГРАММЫ 🎬' : '04. EXERCISES & PLANS 🎬'}</button>
        <button onclick="toggleMobileMenu(); switchAdminTabByName('users');">${isRu ? '05. КЛИЕНТЫ И СКУД 👥' : '05. USERS & ACS 👥'}</button>
        <button onclick="toggleMobileMenu(); openEditProfileModal();">${isRu ? '06. ИМЯ И ПАРОЛЬ ⚙️' : '06. NAME & PASSWORD ⚙️'}</button>
      `;
    } else if (role === "Trainer") {
      linksBox.innerHTML = `
        <button onclick="toggleMobileMenu(); switchTrainerTabByName('bookings');">${isRu ? '01. ЗАПИСИ КЛИЕНТОВ 📅' : '01. CLIENT BOOKINGS 📅'}</button>
        <button onclick="toggleMobileMenu(); switchTrainerTabByName('plans');">${isRu ? '02. МОИ ПРОГРАММЫ 📋' : '02. MY WORKOUT PLANS 📋'}</button>
        <button onclick="toggleMobileMenu(); switchTrainerTabByName('media');">${isRu ? '03. УПРАЖНЕНИЯ И МЕДИА 🎬' : '03. EXERCISE MEDIA 🎬'}</button>
        <button onclick="toggleMobileMenu(); switchTrainerTabByName('profile');">${isRu ? '04. ПРОФИЛЬ ТРЕНЕРА 👤' : '04. COACH PROFILE 👤'}</button>
        <button onclick="toggleMobileMenu(); openEditProfileModal();">${isRu ? '05. ИМЯ И ПАРОЛЬ ⚙️' : '05. NAME & PASSWORD ⚙️'}</button>
      `;
    } else if (role === "User") {
      linksBox.innerHTML = `
        <button onclick="toggleMobileMenu(); navigateTo('dashboard');">${isRu ? '01. ЛИЧНЫЙ КАБИНЕТ 🎯' : '01. PERSONAL DASHBOARD 🎯'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('coaches');">${isRu ? '02. ТРЕНЕРЫ И ЗАПИСЬ 🏋️' : '02. COACHES & BOOKING 🏋️'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('plans');">${isRu ? '03. ПРОГРАММЫ ТРЕНИРОВОК 📋' : '03. WORKOUT PLANS 📋'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('exercises');">${isRu ? '04. УПРАЖНЕНИЯ (213+) 💪' : '04. EXERCISES (213+) 💪'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('membership');">${isRu ? '05. АБОНЕМЕНТ И ПРОПУСК 🎟️' : '05. PASS & MEMBERSHIP 🎟️'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('progress');">${isRu ? '06. ПРОГРЕСС И ГРАФИКИ 📈' : '06. PROGRESS & CHARTS 📈'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('achievements');">${isRu ? '07. ДОСТИЖЕНИЯ 🏆' : '07. ACHIEVEMENTS 🏆'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('profile');">${isRu ? '08. ПРОФИЛЬ И КОШЕЛЕК 💳' : '08. PROFILE & WALLET 💳'}</button>
        <button onclick="toggleMobileMenu(); openEditProfileModal();">${isRu ? '09. ИМЯ И ПАРОЛЬ ⚙️' : '09. NAME & PASSWORD ⚙️'}</button>
      `;
    } else {
      linksBox.innerHTML = `
        <button onclick="toggleMobileMenu(); scrollToLandingSection('hero');">${i18nData[currentApexLang]?.mob_01 || '01. HOME ↗'}</button>
        <button onclick="toggleMobileMenu(); scrollToLandingSection('about');">${i18nData[currentApexLang]?.mob_02 || '02. PHILOSOPHY ↗'}</button>
        <button onclick="toggleMobileMenu(); scrollToLandingSection('programs');">${i18nData[currentApexLang]?.mob_03 || '03. PROGRAMS ↗'}</button>
        <button onclick="toggleMobileMenu(); scrollToLandingSection('trainers');">${i18nData[currentApexLang]?.mob_04 || '04. COACHES ↗'}</button>
        <button onclick="toggleMobileMenu(); scrollToLandingSection('gallery');">${i18nData[currentApexLang]?.mob_05 || '05. THE FACILITY ↗'}</button>
        <button onclick="toggleMobileMenu(); scrollToLandingSection('pricing');">${i18nData[currentApexLang]?.mob_06 || '06. MEMBERSHIP ↗'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('exercises');">${i18nData[currentApexLang]?.mob_07 || '07. 213+ EXERCISES ⚡'}</button>
        <button onclick="toggleMobileMenu(); navigateTo('coaches');">${isRu ? '08. НАШИ ТРЕНЕРЫ 🏋️' : '08. OUR COACHES 🏋️'}</button>
      `;
    }
  }
  if (footerBox) {
    if (currentUser) {
      footerBox.innerHTML = `
        <button class="btn btn-ghost btn-block" style="color:#ff6b78; border-color:rgba(255,51,68,0.35);" onclick="toggleMobileMenu(); handleLogout();">
          🚪 ${isRu ? 'ВЫЙТИ ИЗ АККАУНТА' : 'LOG OUT'}
        </button>
      `;
    } else {
      footerBox.innerHTML = `
        <button class="btn btn-lime btn-block" onclick="toggleMobileMenu(); handleLandingStartTraining();">
          ${i18nData[currentApexLang]?.mob_join_btn || 'JOIN APEX NOW →'}
        </button>
      `;
    }
  }
}

// AUTH STATE RENDERING
function renderAuthState() {
  const navAuthCta = document.getElementById("navAuthCtaWrap");
  const navUserCapsule = document.getElementById("navUserCapsuleWrap");
  const navNotifBtn = document.getElementById("navNotifBtn");
  const navUserName = document.getElementById("navUserName");
  const navUserRole = document.getElementById("navUserRoleBadge");
  const navUserAvatar = document.getElementById("navUserAvatar");
  const adminTrainerBtn = document.getElementById("addTrainerAdminBtn");
  const adminExBtn = document.getElementById("addExerciseAdminBtn");

  const navLandingBtn = document.getElementById("nav-landing");
  const navAboutBtn = document.getElementById("nav-about");
  const navLandProgBtn = document.getElementById("nav-landing-programs");
  const navTrainersBtn = document.getElementById("nav-trainers");
  const navLandPriceBtn = document.getElementById("nav-landing-pricing");
  const navDashBtn = document.getElementById("nav-dashboard");
  const navCoachesBtn = document.getElementById("nav-coaches");
  const navPlansBtn = document.getElementById("nav-plans");
  const navExercisesBtn = document.getElementById("nav-exercises");
  const navMembershipBtn = document.getElementById("nav-membership");
  const navProgressBtn = document.getElementById("nav-progress");
  const navWallet = document.getElementById("navWalletWrap");

  const trNavIds = ["nav-tr-bookings", "nav-tr-plans", "nav-tr-media", "nav-tr-profile"];
  const admNavIds = ["nav-adm-bookings", "nav-adm-memberships", "nav-adm-trainers", "nav-adm-catalog", "nav-adm-users"];

  const dropAdminBtn = document.getElementById("dropAdminBtn");
  const dropTrainerBtn = document.getElementById("dropTrainerBtn");
  const dropTrainerProfileBtn = document.getElementById("dropTrainerProfileBtn");
  const dropWalletBtn = document.getElementById("dropWalletBtn");
  const dropDashBtn = document.getElementById("dropDashBtn");
  const dropPlansBtn = document.getElementById("dropPlansBtn");
  const dropProfileBtn = document.getElementById("dropProfileBtn");
  const dropProgressBtn = document.getElementById("dropProgressBtn");
  const dropNfcBtn = document.getElementById("dropNfcBtn");
  const dropAchieveBtn = document.getElementById("dropAchieveBtn");
  const dropAccountSettingsBtn = document.getElementById("dropAccountSettingsBtn");
  const clientBookingsPanel = document.getElementById("clientBookingsPanel");

  if (currentUser) {
    const role = currentUser.role || "User";
    const isAdmin = role === "Admin";
    const isTrainer = role === "Trainer";
    const isClient = role === "User";

    if (navAuthCta) navAuthCta.classList.add("hidden");
    if (navUserCapsule) navUserCapsule.classList.remove("hidden");
    if (navNotifBtn) navNotifBtn.classList.remove("hidden");

    // Strictly isolate navbar pills per role: Guest anchors hidden for all signed-in users
    if (navLandingBtn) navLandingBtn.classList.add("hidden");
    if (navAboutBtn) navAboutBtn.classList.add("hidden");
    if (navLandProgBtn) navLandProgBtn.classList.add("hidden");
    if (navTrainersBtn) navTrainersBtn.classList.add("hidden");
    if (navLandPriceBtn) navLandPriceBtn.classList.add("hidden");

    // Client-only topbar items
    if (navDashBtn) navDashBtn.classList.toggle("hidden", !isClient);
    if (navCoachesBtn) navCoachesBtn.classList.toggle("hidden", !isClient);
    if (navPlansBtn) navPlansBtn.classList.toggle("hidden", !isClient);
    if (navExercisesBtn) navExercisesBtn.classList.toggle("hidden", !isClient);
    if (navMembershipBtn) navMembershipBtn.classList.toggle("hidden", !isClient);
    if (navProgressBtn) navProgressBtn.classList.toggle("hidden", !isClient);
    if (navWallet) navWallet.classList.toggle("hidden", !isClient);

    // Trainer-only & Admin-only topbar tab pills
    trNavIds.forEach(id => document.getElementById(id)?.classList.toggle("hidden", !isTrainer));
    admNavIds.forEach(id => document.getElementById(id)?.classList.toggle("hidden", !isAdmin));

    // Dropdown menu items isolated per role
    if (dropAdminBtn) dropAdminBtn.classList.toggle("hidden", !isAdmin);
    if (dropTrainerBtn) dropTrainerBtn.classList.toggle("hidden", !isTrainer);
    if (dropTrainerProfileBtn) dropTrainerProfileBtn.classList.toggle("hidden", !isTrainer);
    if (dropWalletBtn) dropWalletBtn.classList.toggle("hidden", !isClient);
    if (dropDashBtn) dropDashBtn.classList.toggle("hidden", !isClient);
    if (dropPlansBtn) dropPlansBtn.classList.toggle("hidden", !isClient);
    if (dropProfileBtn) dropProfileBtn.classList.toggle("hidden", !isClient);
    if (dropProgressBtn) dropProgressBtn.classList.toggle("hidden", !isClient);
    if (dropNfcBtn) dropNfcBtn.classList.toggle("hidden", !isClient);
    if (dropAchieveBtn) dropAchieveBtn.classList.toggle("hidden", !isClient);
    if (dropAccountSettingsBtn) dropAccountSettingsBtn.classList.remove("hidden");
    if (clientBookingsPanel) clientBookingsPanel.classList.toggle("hidden", !isClient);

    const addPlanBtn = document.getElementById("addPlanViewBtn");
    if (addPlanBtn) addPlanBtn.classList.toggle("hidden", !(isAdmin || isTrainer));

    const name = currentUser.name || currentUser.email.split("@")[0];
    if (navUserName) navUserName.textContent = name;
    if (navUserRole) {
      const rawRole = role.toUpperCase();
      const isRu = (currentApexLang === "ru");
      navUserRole.textContent = isRu
        ? (rawRole === "ADMIN" ? "АДМИН" : rawRole === "TRAINER" ? "ТРЕНЕР" : "АТЛЕТ")
        : rawRole;
      navUserRole.className = "user-nav-role";
    }
    if (navUserAvatar) navUserAvatar.textContent = name.charAt(0).toUpperCase();

    const profileAvatar = document.getElementById("profilePageAvatar");
    const profileName = document.getElementById("profilePageName");
    if (profileAvatar) profileAvatar.textContent = name.charAt(0).toUpperCase();
    if (profileName) profileName.textContent = name;

    if (adminTrainerBtn) adminTrainerBtn.classList.toggle("hidden", !isAdmin);
    if (adminExBtn) adminExBtn.classList.toggle("hidden", !isAdmin);

    updateDashboardData();
    loadExercises();
    if (typeof renderLandingCoaches === "function") renderLandingCoaches();
    if (isClient) {
      loadUserMembership();
      loadWallet();
      loadProgress();
      loadClientBookings();
      loadClientCheckIns();
      loadWorkoutPlansCache().then(() => renderDashboardWorkoutPlan());
      renderClientStreakFromCheckIns();
      updateClientRealMetrics();
    }
  } else {
    if (navLandingBtn) navLandingBtn.classList.remove("hidden");
    if (navAboutBtn) navAboutBtn.classList.remove("hidden");
    if (navLandProgBtn) navLandProgBtn.classList.remove("hidden");
    if (navTrainersBtn) navTrainersBtn.classList.remove("hidden");
    if (navLandPriceBtn) navLandPriceBtn.classList.remove("hidden");
    if (navExercisesBtn) navExercisesBtn.classList.remove("hidden");

    if (navDashBtn) navDashBtn.classList.add("hidden");
    if (navCoachesBtn) navCoachesBtn.classList.add("hidden");
    if (navPlansBtn) navPlansBtn.classList.add("hidden");
    if (navMembershipBtn) navMembershipBtn.classList.add("hidden");
    if (navProgressBtn) navProgressBtn.classList.add("hidden");
    if (navWallet) navWallet.classList.add("hidden");

    trNavIds.forEach(id => document.getElementById(id)?.classList.add("hidden"));
    admNavIds.forEach(id => document.getElementById(id)?.classList.add("hidden"));

    if (navAuthCta) navAuthCta.classList.remove("hidden");
    if (navUserCapsule) navUserCapsule.classList.add("hidden");
    if (navNotifBtn) navNotifBtn.classList.add("hidden");
    if (adminTrainerBtn) adminTrainerBtn.classList.add("hidden");
    if (adminExBtn) adminExBtn.classList.add("hidden");
    if (clientBookingsPanel) clientBookingsPanel.classList.add("hidden");
  }
  renderRoleChrome();
  if (currentUser?.role === "Trainer" && typeof syncTrainerTabHighlight === "function") {
    syncTrainerTabHighlight(trainerActiveTab);
  }
  if (currentUser?.role === "Admin" && typeof syncAdminTabHighlight === "function") {
    syncAdminTabHighlight(adminActiveTab);
  }
}

// PORTAL AUTH HELPERS
const KEY_LAST_LOGIN = "apex_last_login";
let authPortalRole = "User";
let authMode = "login";
let regFlowState = {
  step: 1,
  name: "",
  email: "",
  challengeToken: "",
  maskedTarget: "",
  registrationToken: "",
  role: "User"
};
let loginOtpState = { challengeToken: "", maskedTarget: "", email: "" };
let otpCooldownTimers = {};

function formatOtpDeliveryNotice(channel, target, isRu) {
  return {
    hint: isRu
      ? `✓ 6-значный код отправлен на Email: ${target}.`
      : `✓ A 6-digit code was sent to Email: ${target}.`,
    toast: isRu
      ? `Код отправлен на ${target}`
      : `Code sent to ${target}`
  };
}

function startOtpCooldownTimer(btnId, seconds, idleLabel) {
  const btn = document.getElementById(btnId);
  if (!btn) return;
  if (otpCooldownTimers[btnId]) {
    clearInterval(otpCooldownTimers[btnId]);
    delete otpCooldownTimers[btnId];
  }
  let remaining = Number(seconds || 30);
  const isRu = (currentApexLang === "ru");
  const update = () => {
    if (remaining <= 0) {
      clearInterval(otpCooldownTimers[btnId]);
      delete otpCooldownTimers[btnId];
      btn.disabled = false;
      btn.textContent = idleLabel;
      return;
    }
    btn.disabled = true;
    btn.textContent = isRu ? `⏳ ${remaining}с` : `⏳ ${remaining}s`;
    remaining -= 1;
  };
  update();
  otpCooldownTimers[btnId] = setInterval(update, 1000);
}

function backToLoginCredentials() {
  loginOtpState = { challengeToken: "", maskedTarget: "", email: "" };
  document.getElementById("loginCredentialsStep")?.classList.remove("hidden");
  document.getElementById("loginOtpStep")?.classList.add("hidden");
  const otpEl = document.getElementById("loginOtpCodeInput");
  if (otpEl) otpEl.value = "";
}

function formatRoleDisplayName(role, isRu) {
  if (role === "Admin") return isRu ? "Админ" : "Admin";
  if (role === "Trainer") return isRu ? "Тренер" : "Coach";
  return isRu ? "Атлет" : "Athlete";
}

function hidePortalMismatchBanner() {
  const banner = document.getElementById("portalMismatchBanner");
  if (banner) banner.classList.add("hidden");
}

function updateAuthPortalCopy() {
  const isRu = (currentApexLang === "ru");
  const heroTag = document.getElementById("authHeroTag");
  const heroTitle = document.getElementById("authHeroTitle");
  const heroSub = document.getElementById("authHeroSub");
  const heroChips = document.getElementById("authHeroChips");
  const portalTabs = document.getElementById("authPortalTabs");
  const loginTitle = document.getElementById("authLoginTitle");
  const loginSub = document.getElementById("authLoginSub");
  const loginEmail = document.getElementById("loginEmail");
  const noAccPrompt = document.getElementById("authPromptNoAcc");
  const loginBtn = document.getElementById("loginSubmitBtn");

  if (portalTabs) {
    portalTabs.classList.toggle("hidden", authMode === "register");
  }

  if (authMode === "register") {
    if (heroTag) heroTag.textContent = isRu ? "РЕГИСТРАЦИЯ APEX" : "APEX ONBOARDING";
    if (heroTitle) {
      heroTitle.innerHTML = isRu
        ? '3 ПРОСТЫХ ШАГА.<br><span class="text-lime">БЫСТРЫЙ СТАРТ.</span>'
        : '3 SIMPLE STEPS.<br><span class="text-lime">FAST START.</span>';
    }
    if (heroSub) {
      heroSub.textContent = isRu
        ? "1. Введите имя и Email → 2. Подтвердите код из письма → 3. Выберите роль: Атлет или Тренер."
        : "1. Enter your name and Email → 2. Verify code from inbox → 3. Choose Athlete or Trainer.";
    }
    if (heroChips) {
      const chips = isRu
        ? ["✉️ КОД НА EMAIL", "🏃 АТЛЕТ / ⚡ ТРЕНЕР", "🔐 БЕЗОПАСНЫЙ ВХОД"]
        : ["✉️ EMAIL CODE", "🏃 ATHLETE / ⚡ TRAINER", "🔐 SECURE SIGN IN"];
      heroChips.innerHTML = chips.map(c => `<span class="badge badge-Active">${c}</span>`).join("");
    }
    return;
  }

  const copyMap = {
    User: {
      tag: "APEX PERFORMANCE OS",
      heroTitle: isRu ? 'СНАЧАЛА ТРЕНИРОВКА.<br><span class="text-lime">ПОТОМ РАЗБЛОКИРОВКА.</span>' : 'TRAIN FIRST.<br><span class="text-lime">UNLOCK LATER.</span>',
      heroSub: isRu
        ? "Выполняй ежедневные тренировки, укрепляй дисциплину, бронируй тренеров и открывай доступ к клубному пропуску."
        : "Complete daily workouts, track PRs, book master coaches and manage your digital RFID club pass.",
      chips: isRu ? ["⚡ 100% ФОКУС", "🛡️ АБОНЕМЕНТ", "📊 NFC ПРОПУСК"] : ["⚡ 100% FOCUS", "🛡️ CLUB PASS", "📊 NFC CHECK-IN"],
      loginTitle: isRu ? "ВХОД ДЛЯ АТЛЕТА" : "ATHLETE PORTAL",
      loginSub: isRu ? "Войдите в личный кабинет клиента клуба APEX." : "Sign in to your personal athlete dashboard.",
      placeholder: "user@gym.com",
      noAccHtml: isRu
        ? `Нет аккаунта? <a onclick="toggleAuthMode('register')">Зарегистрироваться</a>`
        : `No account yet? <a onclick="toggleAuthMode('register')">Create account</a>`,
      btnBg: "var(--neon-lime)",
      btnFg: "#080a09"
    },
    Trainer: {
      tag: "COACH STUDIO PORTAL",
      heroTitle: isRu ? 'ВЕДИ АТЛЕТОВ<br><span class="text-cyan">К РЕЗУЛЬТАТУ.</span>' : 'COACH CHAMPIONS.<br><span class="text-cyan">BUILD DISCIPLINE.</span>',
      heroSub: isRu
        ? "Персональное расписание клиентов, конструктор программ тренировок, загрузка видеоразборов и ваш профиль в каталоге."
        : "Manage client bookings, author training programs, upload technique media and update your coach profile.",
      chips: isRu ? ["📅 ЗАПИСИ КЛИЕНТОВ", "📋 ПРОГРАММЫ", "🎬 МЕДИАБАЗА"] : ["📅 CLIENT SESSIONS", "📋 WORKOUT PLANS", "🎬 MEDIA LAB"],
      loginTitle: isRu ? "ВХОД ДЛЯ ТРЕНЕРА" : "COACH PORTAL LOGIN",
      loginSub: isRu ? "Отдельный вход для тренерского состава клуба APEX." : "Dedicated workspace sign-in for APEX coaching staff.",
      placeholder: "trainer@gym.com",
      noAccHtml: isRu
        ? `Новый тренер клуба? <a onclick="toggleAuthMode('register')">Пройти регистрацию</a>`
        : `New club coach? <a onclick="toggleAuthMode('register')">Register now</a>`,
      btnBg: "var(--accent-cyan)",
      btnFg: "#050a0c"
    },
    Admin: {
      tag: "ADMIN CONTROL CENTER",
      heroTitle: isRu ? 'ПОЛНЫЙ КОНТРОЛЬ<br><span style="color:var(--accent-gold);">КЛУБА 24/7.</span>' : 'FULL CLUB<br><span style="color:var(--accent-gold);">CONTROL 24/7.</span>',
      heroSub: isRu
        ? "Управление записями на ресепшене, абонементами, тренерским штатом, инвайт-кодами, выручкой и турникетами СКУД."
        : "Manage reception bookings, memberships, coaching staff, invite codes, revenue analytics and gate ACS.",
      chips: isRu ? ["💰 АНАЛИТИКА", "🔑 ИНВАЙТ-КОДЫ", "📡 СКУД КОНТРОЛЬ"] : ["💰 REVENUE KPI", "🔑 STAFF INVITES", "📡 ACS GATES"],
      loginTitle: isRu ? "ВХОД ДЛЯ АДМИНИСТРАТОРА" : "ADMIN PORTAL LOGIN",
      loginSub: isRu ? "Служебный портал управляющих и администраторов зала." : "Restricted club administration and reception portal.",
      placeholder: "admin@gym.com",
      noAccHtml: isRu
        ? `Новый пользователь? <a onclick="toggleAuthMode('register')">Регистрация Атлета / Тренера</a>`
        : `New user? <a onclick="toggleAuthMode('register')">Register Athlete / Coach</a>`,
      btnBg: "var(--accent-gold)",
      btnFg: "#0b0905"
    }
  };

  const cfg = copyMap[authPortalRole] || copyMap.User;
  if (heroTag) heroTag.textContent = cfg.tag;
  if (heroTitle) heroTitle.innerHTML = cfg.heroTitle;
  if (heroSub) heroSub.textContent = cfg.heroSub;
  if (heroChips) heroChips.innerHTML = cfg.chips.map(c => `<span class="badge badge-Active">${c}</span>`).join("");
  if (loginTitle) loginTitle.textContent = cfg.loginTitle;
  if (loginSub) loginSub.textContent = cfg.loginSub;
  if (loginEmail && !loginEmail.value) loginEmail.placeholder = cfg.placeholder;
  if (noAccPrompt) noAccPrompt.innerHTML = cfg.noAccHtml;
  if (loginBtn && !loginBtn.disabled) {
    loginBtn.style.background = cfg.btnBg;
    loginBtn.style.color = cfg.btnFg;
  }

  document.querySelectorAll("#authPortalTabs .auth-portal-tab").forEach(btn => {
    btn.classList.toggle("active", btn.dataset.portal === authPortalRole);
  });

  const subEl = document.getElementById("loginOtpSubtitle");
  if (subEl && loginOtpState.challengeToken) {
    const tgt = loginOtpState.maskedTarget || loginOtpState.email || "";
    subEl.textContent = formatOtpDeliveryNotice("Email", tgt, isRu).hint;
  }
}

function setAuthPortalRole(role) {
  if (!["User", "Trainer", "Admin"].includes(role)) role = "User";
  authPortalRole = role;
  hidePortalMismatchBanner();
  closePasswordReset();
  backToLoginCredentials();
  const emailEl = document.getElementById("loginEmail");
  const passEl = document.getElementById("loginPassword");
  if (emailEl && passEl) {
    const last = readRememberedLogin();
    emailEl.value = last?.role === role ? last.email : "";
    passEl.value = "";
  }
  updateAuthPortalCopy();
}

function openAuthPortal(role = "User", mode = "login") {
  if (currentUser) {
    navigateTo(getDefaultHomeView(currentUser.role));
    return;
  }
  navigateTo("auth");
  setAuthPortalRole(role);
  toggleAuthMode(mode);
}

function switchAuthToMismatchRole(targetRole) {
  const emailVal = document.getElementById("loginEmail")?.value || "";
  setAuthPortalRole(targetRole);
  const emailEl = document.getElementById("loginEmail");
  if (emailEl && emailVal) emailEl.value = emailVal;
  document.getElementById("loginPassword")?.focus();
}

function continuePendingRegistration(emailVal) {
  hidePortalMismatchBanner();
  resetRegistrationWizard(false);
  toggleAuthMode("register");
  const regEmailEl = document.getElementById("regEmail");
  if (regEmailEl && emailVal) regEmailEl.value = emailVal;
  document.getElementById("regName")?.focus();
}

function applyAuthenticatedSession(res, successMsg) {
  currentUser = toProfile(res);
  cacheProfile(currentUser);
  rememberLogin(currentUser);
  hidePortalMismatchBanner();
  showToast(successMsg, "success");
  renderAuthState();
  navigateTo(getDefaultHomeView(currentUser.role));
}

function populateRememberedLogin() {
  const last = readRememberedLogin();
  if (last) authPortalRole = last.role;
  const emailEl = document.getElementById("loginEmail");
  const passEl = document.getElementById("loginPassword");
  if (emailEl && passEl) {
    emailEl.value = last?.email || "";
    passEl.value = "";
  }
  updateAuthPortalCopy();
}

async function performLogin(email, password, expectedRoleOverride = undefined) {
  const btn = document.getElementById("loginSubmitBtn");
  const isRu = (currentApexLang === "ru");
  const expectedRole = expectedRoleOverride !== undefined ? expectedRoleOverride : authPortalRole;
  hidePortalMismatchBanner();
  if (btn) {
    btn.disabled = true;
    btn.innerHTML = `<span>${isRu ? "ВХОД..." : "SIGNING IN..."}</span>`;
  }

  try {
    const payload = expectedRole ? { email, password, expectedRole } : { email, password };
    const res = await api("/api/auth/login", "POST", payload);

    if (res && res.requiresTwoFactor) {
      const target = res.maskedTarget || email;
      loginOtpState = { challengeToken: res.challengeToken, maskedTarget: target, email };
      document.getElementById("loginCredentialsStep")?.classList.add("hidden");
      document.getElementById("loginOtpStep")?.classList.remove("hidden");
      const subEl = document.getElementById("loginOtpSubtitle");
      const notice = formatOtpDeliveryNotice("Email", target, isRu);
      if (subEl) subEl.textContent = notice.hint;

      startOtpCooldownTimer("loginOtpResendBtn", res.resendCooldownSeconds || 30, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
      const otpInput = document.getElementById("loginOtpCodeInput");
      if (otpInput) {
        otpInput.value = "";
        otpInput.focus();
      }
      showToast(notice.toast, "info");
      return;
    }

    applyAuthenticatedSession(res, isRu ? `Добро пожаловать, ${res.name}!` : `Welcome back, ${res.name}!`);
  } catch (err) {
    if (err.status === 403 && err.registrationPending) {
      const banner = document.getElementById("portalMismatchBanner");
      const textEl = document.getElementById("portalMismatchText");
      const switchBtn = document.getElementById("portalMismatchSwitchBtn");
      if (textEl) {
        textEl.textContent = isRu
          ? "Вы указали имя и Email, но ещё не подтвердили код и не выбрали роль."
          : "This email was saved but verification and role choice were not finished yet.";
      }
      if (switchBtn) {
        switchBtn.textContent = isRu ? "Продолжить регистрацию →" : "Continue registration →";
        switchBtn.onclick = () => continuePendingRegistration(email);
      }
      if (banner) banner.classList.remove("hidden");
    } else if (err.status === 403 && err.actualRole) {
      const banner = document.getElementById("portalMismatchBanner");
      const textEl = document.getElementById("portalMismatchText");
      const switchBtn = document.getElementById("portalMismatchSwitchBtn");
      const actualName = formatRoleDisplayName(err.actualRole, isRu);
      const selName = formatRoleDisplayName(expectedRole, isRu);
      if (textEl) {
        textEl.textContent = isRu
          ? `Аккаунт имеет роль «${actualName}», а сейчас открыт портал «${selName}».`
          : `This account is registered as "${actualName}", not "${selName}".`;
      }
      if (switchBtn) {
        switchBtn.textContent = isRu ? `Переключить на портал «${actualName}» →` : `Switch to ${actualName} portal →`;
        switchBtn.onclick = () => switchAuthToMismatchRole(err.actualRole);
      }
      if (banner) banner.classList.remove("hidden");
    }
    showToast(err.message || (isRu ? "Неверный email или пароль" : "Invalid email or password"), "error");
  } finally {
    if (btn) {
      btn.disabled = false;
      const ruNow = (currentApexLang === "ru");
      btn.innerHTML = `<span data-i18n="auth_login_btn">${ruNow ? "ВОЙТИ В АККАУНТ" : "SIGN IN"}</span> <span>→</span>`;
      updateAuthPortalCopy();
    }
  }
}

async function handleVerifyLoginOtp(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const code = (document.getElementById("loginOtpCodeInput")?.value || "").trim();
  if (!loginOtpState.challengeToken) {
    backToLoginCredentials();
    return;
  }
  if (!/^\d{6}$/.test(code)) {
    showToast(isRu ? "Введите 6-значный код подтверждения с Email" : "Enter the 6-digit verification code from Email", "error");
    document.getElementById("loginOtpCodeInput")?.focus();
    return;
  }

  const btn = document.getElementById("loginOtpSubmitBtn");
  if (btn) {
    btn.disabled = true;
    btn.innerHTML = `<span>${isRu ? "ПРОВЕРКА..." : "VERIFYING..."}</span>`;
  }

  try {
    const res = await api("/api/auth/verify-login-otp", "POST", {
      challengeToken: loginOtpState.challengeToken,
      code
    });
    backToLoginCredentials();
    applyAuthenticatedSession(res, isRu ? `Вход подтверждён! Добро пожаловать, ${res.name}!` : `Verified! Welcome back, ${res.name}!`);
  } catch (err) {
    showToast(err.message || (isRu ? "Неверный код подтверждения" : "Invalid verification code"), "error");
  } finally {
    if (btn) {
      btn.disabled = false;
      const ruNow = (currentApexLang === "ru");
      btn.innerHTML = `<span data-i18n="login_2fa_confirm_btn">${ruNow ? "ПОДТВЕРДИТЬ И ВОЙТИ" : "VERIFY & SIGN IN"}</span> <span>✓</span>`;
    }
  }
}

async function handleResendLoginOtp() {
  const isRu = (currentApexLang === "ru");
  if (!loginOtpState.challengeToken) {
    backToLoginCredentials();
    return;
  }
  const btn = document.getElementById("loginOtpResendBtn");
  if (btn) btn.disabled = true;

  try {
    const res = await api("/api/auth/resend-login-otp", "POST", { challengeToken: loginOtpState.challengeToken });
    const target = res.maskedTarget || loginOtpState.maskedTarget;
    const notice = formatOtpDeliveryNotice("Email", target, isRu);
    loginOtpState.challengeToken = res.challengeToken;
    loginOtpState.maskedTarget = target;
    const subEl = document.getElementById("loginOtpSubtitle");
    if (subEl) subEl.textContent = notice.hint;

    startOtpCooldownTimer("loginOtpResendBtn", res.resendCooldownSeconds || 30, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
    showToast(notice.toast, "success");
  } catch (err) {
    const retryAfter = parseInt(err?.errors?.retryAfterSeconds?.[0] || "0", 10);
    if (err.status === 429 && retryAfter > 0 && retryAfter <= 300) {
      startOtpCooldownTimer("loginOtpResendBtn", retryAfter, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
    } else if (btn) {
      btn.disabled = false;
    }
    showToast(err.message || (isRu ? "Подождите перед повторной отправкой" : "Wait before resending"), "error");
  }
}

function updateDashboardData() {
  if (!currentUser) return;
  const name = currentUser.name || currentUser.email.split("@")[0];
  const hour = new Date().getHours();
  const isRu = (currentApexLang === "ru");
  let greeting = "";
  if (isRu) {
    greeting = hour < 12 ? "Доброе утро" : hour < 18 ? "Добрый день" : "Добрый вечер";
  } else {
    greeting = hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
  }
  const headerEl = document.getElementById("dashGreetingHeader");
  if (headerEl) headerEl.textContent = `${greeting}, ${name} 👋`;
  renderTrainerPendingBanner();
}

function renderTrainerPendingBanner() {
  const card = document.getElementById("trainerPendingStatusCard");
  if (!card) return;
  if (!currentUser || currentUser.role !== "User") {
    card.classList.add("hidden");
    card.innerHTML = "";
    return;
  }

  const status = (currentUser.trainerApprovalStatus || "None");
  const isRu = (currentApexLang === "ru");

  if (status === "Pending") {
    const spec = escapeHtml(currentUser.requestedSpecialization || (isRu ? "Тренер клуба" : "Club Coach"));
    const exp = Number(currentUser.requestedExperienceYears || 0);
    card.style.borderColor = "rgba(0, 240, 255, 0.45)";
    card.style.background = "rgba(0, 240, 255, 0.08)";
    card.classList.remove("hidden");
    card.innerHTML = `
      <div style="display:flex; justify-content:space-between; align-items:center; gap:0.8rem; flex-wrap:wrap;">
        <div>
          <div style="font-family:var(--font-mono); font-size:0.78rem; font-weight:800; color:var(--accent-cyan);">
            ⏳ ${isRu ? "ЗАЯВКА НА РОЛЬ ТРЕНЕРА НА РАССМОТРЕНИИ" : "COACH REQUEST PENDING APPROVAL"}
          </div>
          <div style="font-size:0.8rem; color:#d7f3f9; margin-top:0.25rem; line-height:1.4;">
            ${isRu
              ? `Специализация: <strong>${spec}</strong> (${exp} л.). Как только администратор подтвердит заявку, ваш аккаунт откроет кабинет тренера.`
              : `Specialization: <strong>${spec}</strong> (${exp} yrs). Once approved by admin, your Coach Workspace will unlock automatically.`}
          </div>
        </div>
        <button type="button" class="btn-mini cyan" onclick="refreshCurrentUserStatus(false)">🔄 ${isRu ? "Проверить статус" : "Check status"}</button>
      </div>
    `;
    return;
  }

  if (status === "Rejected") {
    card.style.borderColor = "rgba(255, 77, 109, 0.4)";
    card.style.background = "rgba(255, 77, 109, 0.08)";
    card.classList.remove("hidden");
    card.innerHTML = `
      <div style="font-size:0.8rem; color:#ffd6dd; line-height:1.4;">
        ⚠️ ${isRu
          ? "Заявка на роль тренера отклонена администратором. Вы можете продолжать пользоваться платформой как Атлет."
          : "Your trainer request was declined by the administrator. You can continue using the platform as an Athlete."}
      </div>
    `;
    return;
  }

  card.classList.add("hidden");
  card.innerHTML = "";
}

async function refreshCurrentUserStatus(silent = false) {
  if (!currentUser) return;
  const isRu = (currentApexLang === "ru");
  const prevRole = currentUser.role;
  try {
    await refreshSession();
    if (!currentUser) return;
    if (currentUser.role === "Trainer" && prevRole !== "Trainer") {
      showToast(isRu ? `Заявка одобрена! Добро пожаловать в кабинет тренера, ${currentUser.name}!` : `Approved! Welcome to Coach Studio, ${currentUser.name}!`, "success");
      navigateTo("trainer");
    } else if (!silent) {
      showToast(isRu ? "Заявка ещё на рассмотрении у администратора." : "Still pending administrator approval.", "info");
    }
  } catch (err) {
    if (!silent) showToast(err.message || (isRu ? "Не удалось обновить статус" : "Failed to refresh status"), "error");
  }
}

function toggleAuthMode(mode) {
  document.getElementById("authResetPane")?.classList.add("hidden");
  authMode = (mode === "register") ? "register" : "login";
  const loginPane = document.getElementById("authLoginPane");
  const regPane = document.getElementById("authRegisterPane");
  const modeLoginBtn = document.getElementById("authModeLoginBtn");
  const modeRegBtn = document.getElementById("authModeRegBtn");

  if (modeLoginBtn) modeLoginBtn.classList.toggle("active", authMode === "login");
  if (modeRegBtn) modeRegBtn.classList.toggle("active", authMode === "register");

  if (authMode === "register") {
    loginPane.classList.add("hidden");
    regPane.classList.remove("hidden");
    goToRegStep(regFlowState.step || 1);
  } else {
    loginPane.classList.remove("hidden");
    regPane.classList.add("hidden");
    backToLoginCredentials();
  }
  updateAuthPortalCopy();
}

async function handleLogin(e) {
  e.preventDefault();
  const email = document.getElementById("loginEmail").value.trim();
  const password = document.getElementById("loginPassword").value;
  const isRu = (currentApexLang === "ru");

  if (!email || !password) {
    showToast(isRu ? "Заполните email и пароль" : "Please enter email and password", "error");
    return;
  }

  await performLogin(email, password, authPortalRole);
}

// ====================================================
// 3-STEP EMAIL REGISTRATION WIZARD
// ====================================================
function renderRegStepChrome() {
  const step = regFlowState.step || 1;
  const isRu = (currentApexLang === "ru");
  const stepLabels = isRu
    ? { 1: "ШАГ 1: ИМЯ И EMAIL", 2: "ШАГ 2: КОД С EMAIL", 3: "ШАГ 3: РОЛЬ И ПАРОЛЬ" }
    : { 1: "STEP 1: NAME & EMAIL", 2: "STEP 2: EMAIL CODE", 3: "STEP 3: ROLE & PASSWORD" };

  const lblEl = document.getElementById("regStepLabel");
  const cntEl = document.getElementById("regStepCounter");
  const fillEl = document.getElementById("regProgressFill");
  if (lblEl) lblEl.textContent = stepLabels[step] || "";
  if (cntEl) cntEl.textContent = `${step} / 3`;
  if (fillEl) fillEl.style.width = `${Math.round((step / 3) * 100)}%`;

  const noticeEl = document.getElementById("regStep2Notice");
  if (noticeEl) {
    const shownEmail = escapeHtml(regFlowState.email || regFlowState.maskedTarget || "");
    noticeEl.innerHTML = isRu
      ? `📧 Имя и Email <strong>${shownEmail}</strong> сохранены в базе.<br>Введите 6-значный код подтверждения, отправленный на вашу почту.`
      : `📧 Name and Email <strong>${shownEmail}</strong> saved.<br>Enter the 6-digit verification code sent to your inbox.`;
  }

  const verifiedEl = document.getElementById("regStep3VerifiedBadge");
  if (verifiedEl) {
    const safeName = escapeHtml(regFlowState.name || "");
    const safeEmail = escapeHtml(regFlowState.email || "");
    verifiedEl.innerHTML = isRu
      ? `<span>✓ Email подтверждён: <strong>${safeEmail}</strong></span><span style="opacity:0.85;">${safeName}</span>`
      : `<span>✓ Email verified: <strong>${safeEmail}</strong></span><span style="opacity:0.85;">${safeName}</span>`;
  }

  selectRegistrationRole(regFlowState.role || "User");
}

function goToRegStep(step) {
  if (step === 2 && !regFlowState.challengeToken) step = 1;
  if (step === 3 && !regFlowState.registrationToken) step = regFlowState.challengeToken ? 2 : 1;

  regFlowState.step = step;
  for (let s = 1; s <= 3; s++) {
    const el = document.getElementById(`regStep${s}`);
    if (el) el.classList.toggle("hidden", s !== step);
  }
  renderRegStepChrome();

  if (step === 2) {
    document.getElementById("regOtpCode")?.focus();
  } else if (step === 3) {
    document.getElementById("regPassword")?.focus();
  }
}

function selectRegistrationRole(role) {
  regFlowState.role = (role === "Trainer") ? "Trainer" : "User";
  const isTrainer = regFlowState.role === "Trainer";
  const isRu = (currentApexLang === "ru");

  document.querySelectorAll("#regRoleCards .select-card").forEach(card => {
    card.classList.toggle("selected", card.dataset.regRole === regFlowState.role);
  });

  const trainerBox = document.getElementById("regTrainerFields");
  if (trainerBox) trainerBox.classList.toggle("hidden", !isTrainer);

  const specEl = document.getElementById("regTrSpec");
  const expEl = document.getElementById("regTrExp");
  if (specEl) specEl.required = isTrainer;
  if (expEl) expEl.required = isTrainer;

  const submitBtn = document.getElementById("regStep3SubmitBtn");
  if (submitBtn && !submitBtn.disabled) {
    if (isTrainer) {
      submitBtn.style.background = "var(--accent-cyan)";
      submitBtn.style.color = "#050a0c";
      submitBtn.innerHTML = `<span data-i18n="reg_s3_btn">${isRu ? "ОТПРАВИТЬ ЗАЯВКУ ТРЕНЕРА" : "SUBMIT TRAINER REQUEST"}</span> <span>✓</span>`;
    } else {
      submitBtn.style.background = "var(--neon-lime)";
      submitBtn.style.color = "#080a09";
      submitBtn.innerHTML = `<span data-i18n="reg_s3_btn">${isRu ? "ЗАВЕРШИТЬ КАК АТЛЕТ" : "COMPLETE AS ATHLETE"}</span> <span>✓</span>`;
    }
  }
}

function resetRegistrationWizard(clearInputs = true) {
  regFlowState = {
    step: 1,
    name: "",
    email: "",
    challengeToken: "",
    maskedTarget: "",
    registrationToken: "",
    role: "User"
  };
  if (clearInputs) {
    ["regName", "regEmail", "regOtpCode", "regPassword", "regPhone", "regTrSpec", "regTrBio"].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.value = "";
    });
    const expEl = document.getElementById("regTrExp");
    if (expEl) expEl.value = "3";
    const termsEl = document.getElementById("regAcceptTerms");
    if (termsEl) termsEl.checked = false;
  }
  goToRegStep(1);
}

async function handleRegStep1Submit(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const nameInput = document.getElementById("regName");
  const emailInput = document.getElementById("regEmail");
  const name = nameInput ? nameInput.value.trim() : "";
  const email = emailInput ? emailInput.value.trim() : "";

  if (name.length < 2) {
    showToast(isRu ? "Введите имя (от 2 символов)" : "Enter your name (min 2 chars)", "error");
    nameInput?.focus();
    return;
  }
  if (!email || !email.includes("@")) {
    showToast(isRu ? "Введите корректный Email" : "Enter a valid Email address", "error");
    emailInput?.focus();
    return;
  }

  const btn = document.getElementById("regStep1SubmitBtn");
  const emailErrEl = document.getElementById("regEmailError");
  if (emailErrEl) emailErrEl.textContent = "";
  if (btn) {
    btn.disabled = true;
    btn.innerHTML = `<span>${isRu ? "ПРОВЕРКА EMAIL И ОТПРАВКА..." : "CHECKING EMAIL & SENDING..."}</span>`;
  }

  try {
    const res = await api("/api/auth/start-register", "POST", { name, email });
    regFlowState.name = res.name || name;
    regFlowState.email = res.email || email;
    regFlowState.challengeToken = res.challengeToken || "";
    regFlowState.maskedTarget = res.maskedTarget || email;
    regFlowState.registrationToken = "";
    const otpEl = document.getElementById("regOtpCode");
    if (otpEl) otpEl.value = "";

    goToRegStep(2);
    startOtpCooldownTimer("regResendOtpBtn", res.resendCooldownSeconds || 30, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
    showToast(isRu ? `Данные сохранены! Код отправлен на ${regFlowState.email}` : `Saved! Code sent to ${regFlowState.email}`, "success");
  } catch (err) {
    const retryAfter = parseInt(err?.errors?.retryAfterSeconds?.[0] || "0", 10);
    if (err.status === 429 && retryAfter > 0 && regFlowState.challengeToken) {
      goToRegStep(2);
      startOtpCooldownTimer("regResendOtpBtn", retryAfter, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
    }
    const msg = err.message || (isRu ? "Не удалось отправить код на Email" : "Failed to send verification code");
    if (emailErrEl && (err?.errors?.email || err.status === 400 || err.status === 409)) {
      emailErrEl.textContent = msg;
      emailInput?.focus();
    }
    showToast(msg, "error");
  } finally {
    if (btn) {
      btn.disabled = false;
      const ruNow = (currentApexLang === "ru");
      btn.innerHTML = `<span data-i18n="reg_s1_btn">${ruNow ? "ПРОДОЛЖИТЬ И ОТПРАВИТЬ КОД" : "CONTINUE & SEND CODE"}</span> <span>→</span>`;
    }
  }
}

async function handleResendRegOtp() {
  const isRu = (currentApexLang === "ru");
  if (!regFlowState.name || !regFlowState.email) {
    goToRegStep(1);
    return;
  }
  const btn = document.getElementById("regResendOtpBtn");
  if (btn) btn.disabled = true;

  try {
    const res = await api("/api/auth/start-register", "POST", {
      name: regFlowState.name,
      email: regFlowState.email
    });
    regFlowState.challengeToken = res.challengeToken || "";
    regFlowState.maskedTarget = res.maskedTarget || regFlowState.email;
    startOtpCooldownTimer("regResendOtpBtn", res.resendCooldownSeconds || 30, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
    showToast(isRu ? `Новый код отправлен на ${regFlowState.email}` : `New code sent to ${regFlowState.email}`, "success");
  } catch (err) {
    const retryAfter = parseInt(err?.errors?.retryAfterSeconds?.[0] || "0", 10);
    if (err.status === 429 && retryAfter > 0 && retryAfter <= 300) {
      startOtpCooldownTimer("regResendOtpBtn", retryAfter, isRu ? "↻ Отправить код повторно" : "↻ Resend code");
    } else if (btn) {
      btn.disabled = false;
    }
    showToast(err.message || (isRu ? "Подождите перед повторной отправкой" : "Wait before resending"), "error");
  }
}

async function handleRegStep2Submit(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const codeInput = document.getElementById("regOtpCode");
  const code = codeInput ? codeInput.value.trim() : "";

  if (!regFlowState.challengeToken) {
    goToRegStep(1);
    return;
  }
  if (!/^\d{6}$/.test(code)) {
    showToast(isRu ? "Введите 6-значный код с Email" : "Enter the 6-digit code from Email", "error");
    codeInput?.focus();
    return;
  }

  const btn = document.getElementById("regStep2SubmitBtn");
  if (btn) {
    btn.disabled = true;
    btn.innerHTML = `<span>${isRu ? "ПРОВЕРКА..." : "VERIFYING..."}</span>`;
  }

  try {
    const res = await api("/api/auth/verify-register-email", "POST", {
      challengeToken: regFlowState.challengeToken,
      code
    });
    regFlowState.registrationToken = res.registrationToken;
    regFlowState.name = res.name || regFlowState.name;
    regFlowState.email = res.email || regFlowState.email;
    regFlowState.role = (authPortalRole === "Trainer") ? "Trainer" : "User";
    goToRegStep(3);
    showToast(isRu ? "Email подтверждён! Выберите роль и задайте пароль." : "Email verified! Choose your role and password.", "success");
  } catch (err) {
    showToast(err.message || (isRu ? "Неверный код подтверждения" : "Invalid verification code"), "error");
  } finally {
    if (btn) {
      btn.disabled = false;
      const ruNow = (currentApexLang === "ru");
      btn.innerHTML = `<span data-i18n="reg_s2_btn">${ruNow ? "ПОДТВЕРДИТЬ КОД" : "VERIFY CODE"}</span> <span>→</span>`;
    }
  }
}

async function handleRegStep3Submit(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  if (!regFlowState.registrationToken) {
    goToRegStep(1);
    return;
  }

  const role = regFlowState.role === "Trainer" ? "Trainer" : "User";
  const password = document.getElementById("regPassword")?.value || "";
  if (password.length < MIN_PASSWORD_LENGTH) {
    showToast(isRu ? `Пароль должен содержать минимум ${MIN_PASSWORD_LENGTH} символов` : `Password must be at least ${MIN_PASSWORD_LENGTH} characters`, "error");
    document.getElementById("regPassword")?.focus();
    return;
  }
  if (!document.getElementById("regAcceptTerms")?.checked) {
    showToast(isRu ? "Подтвердите возраст и согласие с условиями" : "Confirm your age and accept the terms", "error");
    document.getElementById("regAcceptTerms")?.focus();
    return;
  }

  const payload = {
    registrationToken: regFlowState.registrationToken,
    role,
    password,
    acceptTerms: true,
    phoneNumber: document.getElementById("regPhone")?.value.trim() || null
  };

  if (role === "Trainer") {
    const specialization = document.getElementById("regTrSpec")?.value.trim() || "";
    const experienceYears = parseInt(document.getElementById("regTrExp")?.value || "3", 10);
    const bio = document.getElementById("regTrBio")?.value.trim() || "";
    if (!specialization) {
      showToast(isRu ? "Укажите вашу специализацию" : "Enter your specialization", "error");
      document.getElementById("regTrSpec")?.focus();
      return;
    }
    payload.specialization = specialization;
    payload.experienceYears = Number.isNaN(experienceYears) ? 3 : experienceYears;
    payload.bio = bio;
  }

  const btn = document.getElementById("regStep3SubmitBtn");
  if (btn) {
    btn.disabled = true;
    btn.innerHTML = `<span>${isRu ? "ЗАВЕРШЕНИЕ..." : "FINISHING..."}</span>`;
  }

  try {
    const res = await api("/api/auth/complete-register", "POST", payload);
    resetRegistrationWizard(true);
    const successText = res.trainerApprovalStatus === "Pending"
      ? (isRu ? "Заявка тренера отправлена администратору! Пока она проверяется, доступен базовый кабинет." : "Trainer request sent to admin! Basic account unlocked while pending approval.")
      : (role === "Trainer"
          ? (isRu ? `Добро пожаловать в штат тренеров, ${res.name}!` : `Welcome to the coaching team, ${res.name}!`)
          : (isRu ? `Профиль атлета создан! Добро пожаловать, ${res.name}!` : `Athlete profile created! Welcome, ${res.name}!`));
    applyAuthenticatedSession(res, successText);
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось завершить регистрацию" : "Failed to complete registration"), "error");
  } finally {
    if (btn) {
      btn.disabled = false;
      selectRegistrationRole(regFlowState.role);
    }
  }
}

/** Signs out on the server (clears the cookie) and resets the interface. */
async function handleLogout() {
  const isRu = (currentApexLang === "ru");
  try {
    await api("/api/auth/logout", "POST");
  } catch (err) {
    showToast(err.message, "error");
    return;
  }
  endSession(isRu ? "Вы вышли из системы" : "Logged out successfully");
}

// EXERCISES & SKELETON
const exerciseDiffLookup = {"push-up": "Beginner", "knee push-up": "Beginner", "incline push-up": "Beginner", "machine chest press": "Beginner", "pec deck fly": "Beginner", "dumbbell fly": "Beginner", "dumbbell floor press": "Beginner", "low-to-high cable fly": "Beginner", "svend press": "Beginner", "band chest press": "Beginner", "bench press": "Intermediate", "dumbbell bench press": "Intermediate", "incline dumbbell press": "Intermediate", "decline dumbbell press": "Intermediate", "cable crossover": "Intermediate", "dumbbell pullover": "Intermediate", "wide-grip bench press": "Intermediate", "close-grip dumbbell press": "Intermediate", "flat bench cable fly": "Intermediate", "high-to-low cable fly": "Intermediate", "incline bench press": "Advanced", "decline bench press": "Advanced", "chest dips": "Advanced", "weighted chest dips": "Advanced", "deficit push-up": "Advanced", "clap push-up": "Advanced", "pause bench press": "Advanced", "spoto press": "Advanced", "ring dips": "Advanced", "heavy dumbbell flat press": "Advanced", "lat pulldown": "Beginner", "wide lat pulldown": "Beginner", "close-grip lat pulldown": "Beginner", "seated cable row": "Beginner", "face pull": "Beginner", "straight-arm pulldown": "Beginner", "hyperextension": "Beginner", "reverse fly machine": "Beginner", "inverted row": "Beginner", "resistance band row": "Beginner", "chin-up": "Intermediate", "neutral-grip chin-up": "Intermediate", "dumbbell row": "Intermediate", "single-arm cable row": "Intermediate", "meadows row": "Intermediate", "chest-supported t-bar row": "Intermediate", "lat pushdown cable": "Intermediate", "cable shrugs": "Intermediate", "rack pull": "Intermediate", "dumbbell shrugs": "Intermediate", "pull-up": "Advanced", "wide-grip pull-up": "Advanced", "weighted pull-up": "Advanced", "barbell row": "Advanced", "pendlay row": "Advanced", "t-bar row": "Advanced", "yates row": "Advanced", "snatch-grip deadlift": "Advanced", "kroc row": "Advanced", "barbell shrugs": "Advanced", "goblet squat": "Beginner", "leg press": "Beginner", "walking lunges": "Beginner", "leg extension": "Beginner", "seated leg curl": "Beginner", "lying leg curl": "Beginner", "standing calf raise": "Beginner", "seated calf raise": "Beginner", "glute bridge": "Beginner", "step-ups": "Beginner", "romanian deadlift": "Intermediate", "dumbbell romanian deadlift": "Intermediate", "hack squat": "Intermediate", "sissy squat": "Intermediate", "reverse lunges": "Intermediate", "single-leg press": "Intermediate", "good morning": "Intermediate", "barbell hip thrust": "Intermediate", "single-leg rdl": "Intermediate", "donkey calf raise": "Intermediate", "barbell squat": "Advanced", "front squat": "Advanced", "bulgarian split squat": "Advanced", "deficit deadlift": "Advanced", "sumo deadlift": "Advanced", "conventional deadlift": "Advanced", "overhead squat": "Advanced", "pistol squat": "Advanced", "box squat": "Advanced", "zercher squat": "Advanced", "lateral raise": "Beginner", "cable lateral raise": "Beginner", "front raise": "Beginner", "cable front raise": "Beginner", "rear delt fly": "Beginner", "reverse pec deck": "Beginner", "machine shoulder press": "Beginner", "dumbbell shrug": "Beginner", "cable upright row": "Beginner", "scaption raise": "Beginner", "dumbbell shoulder press": "Intermediate", "arnold press": "Intermediate", "upright row": "Intermediate", "incline rear delt fly": "Intermediate", "lean-away lateral raise": "Intermediate", "landmine press": "Intermediate", "bradford press": "Intermediate", "plate front raise": "Intermediate", "face pull high": "Intermediate", "cuban press": "Intermediate", "overhead press": "Advanced", "push press": "Advanced", "military press": "Advanced", "handstand push-up": "Advanced", "z-press": "Advanced", "behind-the-neck press": "Advanced", "klokov press": "Advanced", "heavy barbell upright row": "Advanced", "heavy dumbbell seated press": "Advanced", "barbell push press heavy": "Advanced", "dumbbell curl": "Beginner", "hammer curl": "Beginner", "cable bicep curl": "Beginner", "tricep pushdown": "Beginner", "cable rope pushdown": "Beginner", "bench dips": "Beginner", "cable overhead tricep extension": "Beginner", "concentration curl": "Beginner", "wrist curl": "Beginner", "reverse wrist curl": "Beginner", "barbell curl": "Intermediate", "ez-bar curl": "Intermediate", "preacher curl": "Intermediate", "incline dumbbell curl": "Intermediate", "spider curl": "Intermediate", "overhead tricep extension": "Intermediate", "single-arm cable tricep pushdown": "Intermediate", "tricep kickback": "Intermediate", "cable hammer curl": "Intermediate", "cross body hammer curl": "Intermediate", "skull crushers": "Advanced", "close-grip bench press": "Advanced", "weighted dips": "Advanced", "ez-bar preacher curl heavy": "Advanced", "cheat barbell curl": "Advanced", "barbell drag curl": "Advanced", "jm press": "Advanced", "tate press": "Advanced", "floor skull crushers": "Advanced", "incline skull crushers": "Advanced", "plank": "Beginner", "side plank": "Beginner", "crunch": "Beginner", "dead bug": "Beginner", "bird dog": "Beginner", "lying leg raise": "Beginner", "kneeling cable crunch": "Beginner", "heel touches": "Beginner", "hollow body hold": "Beginner", "cat-cow core hold": "Beginner", "russian twist": "Intermediate", "bicycle crunch": "Intermediate", "mountain climber": "Intermediate", "captain's chair leg raise": "Intermediate", "reverse crunch": "Intermediate", "ab wheel rollout": "Intermediate", "cable woodchopper": "Intermediate", "side plank dip": "Intermediate", "v-up": "Intermediate", "flutter kicks": "Intermediate", "hanging leg raise": "Advanced", "toes-to-bar": "Advanced", "dragon flag": "Advanced", "hanging windshield wipers": "Advanced", "barbell rollout": "Advanced", "weighted cable crunch": "Advanced", "standing ab wheel": "Advanced", "l-sit hold": "Advanced", "weighted russian twist": "Advanced", "turkish get-up": "Advanced", "jumping jacks": "Beginner", "bodyweight squat": "Beginner", "step jacks": "Beginner", "low-impact high knees": "Beginner", "stationary bike sprint": "Beginner", "shadow boxing": "Beginner", "butt kicks": "Beginner", "skater jumps": "Beginner", "mountain climbers light": "Beginner", "jump rope basic": "Beginner", "high knees": "Intermediate", "kettlebell swing": "Intermediate", "rowing machine sprint": "Intermediate", "battle ropes waves": "Intermediate", "russian kettlebell clean": "Intermediate", "medicine ball slam": "Intermediate", "speed skaters": "Intermediate", "squat jacks": "Intermediate", "jump rope double unders": "Intermediate", "lateral box shuffles": "Intermediate", "burpees": "Advanced", "box jump": "Advanced", "barbell thruster": "Advanced", "man makers": "Advanced", "devil press": "Advanced", "assault bike max sprint": "Advanced", "plyo push-up burpees": "Advanced", "heavy kettlebell snatch": "Advanced", "box jump overs": "Advanced", "weighted burpees": "Advanced"};
const exerciseEquipLookup = {"push-up": "Bodyweight", "knee push-up": "Bodyweight", "incline push-up": "Bodyweight", "machine chest press": "Machine", "pec deck fly": "Machine", "dumbbell fly": "Dumbbell", "dumbbell floor press": "Dumbbell", "low-to-high cable fly": "Cable", "svend press": "Dumbbell", "band chest press": "Bodyweight", "bench press": "Barbell", "dumbbell bench press": "Dumbbell", "incline dumbbell press": "Dumbbell", "decline dumbbell press": "Dumbbell", "cable crossover": "Cable", "dumbbell pullover": "Dumbbell", "wide-grip bench press": "Barbell", "close-grip dumbbell press": "Dumbbell", "flat bench cable fly": "Cable", "high-to-low cable fly": "Cable", "incline bench press": "Barbell", "decline bench press": "Barbell", "chest dips": "Bodyweight", "weighted chest dips": "Bodyweight", "deficit push-up": "Bodyweight", "clap push-up": "Bodyweight", "pause bench press": "Barbell", "spoto press": "Barbell", "ring dips": "Bodyweight", "heavy dumbbell flat press": "Dumbbell", "lat pulldown": "Cable", "wide lat pulldown": "Cable", "close-grip lat pulldown": "Cable", "seated cable row": "Cable", "face pull": "Cable", "straight-arm pulldown": "Cable", "hyperextension": "Machine", "reverse fly machine": "Machine", "inverted row": "Bodyweight", "resistance band row": "Bodyweight", "chin-up": "Bodyweight", "neutral-grip chin-up": "Bodyweight", "dumbbell row": "Dumbbell", "single-arm cable row": "Cable", "meadows row": "Barbell", "chest-supported t-bar row": "Machine", "lat pushdown cable": "Cable", "cable shrugs": "Cable", "rack pull": "Barbell", "dumbbell shrugs": "Dumbbell", "pull-up": "Bodyweight", "wide-grip pull-up": "Bodyweight", "weighted pull-up": "Bodyweight", "barbell row": "Barbell", "pendlay row": "Barbell", "t-bar row": "Barbell", "yates row": "Barbell", "snatch-grip deadlift": "Barbell", "kroc row": "Dumbbell", "barbell shrugs": "Barbell", "goblet squat": "Dumbbell", "leg press": "Machine", "walking lunges": "Dumbbell", "leg extension": "Machine", "seated leg curl": "Machine", "lying leg curl": "Machine", "standing calf raise": "Machine", "seated calf raise": "Machine", "glute bridge": "Bodyweight", "step-ups": "Dumbbell", "romanian deadlift": "Barbell", "dumbbell romanian deadlift": "Dumbbell", "hack squat": "Machine", "sissy squat": "Bodyweight", "reverse lunges": "Dumbbell", "single-leg press": "Machine", "good morning": "Barbell", "barbell hip thrust": "Barbell", "single-leg rdl": "Dumbbell", "donkey calf raise": "Machine", "barbell squat": "Barbell", "front squat": "Barbell", "bulgarian split squat": "Dumbbell", "deficit deadlift": "Barbell", "sumo deadlift": "Barbell", "conventional deadlift": "Barbell", "overhead squat": "Barbell", "pistol squat": "Bodyweight", "box squat": "Barbell", "zercher squat": "Barbell", "lateral raise": "Dumbbell", "cable lateral raise": "Cable", "front raise": "Dumbbell", "cable front raise": "Cable", "rear delt fly": "Dumbbell", "reverse pec deck": "Machine", "machine shoulder press": "Machine", "dumbbell shrug": "Dumbbell", "cable upright row": "Cable", "scaption raise": "Dumbbell", "dumbbell shoulder press": "Dumbbell", "arnold press": "Dumbbell", "upright row": "Barbell", "incline rear delt fly": "Dumbbell", "lean-away lateral raise": "Dumbbell", "landmine press": "Barbell", "bradford press": "Barbell", "plate front raise": "Dumbbell", "face pull high": "Cable", "cuban press": "Dumbbell", "overhead press": "Barbell", "push press": "Barbell", "military press": "Barbell", "handstand push-up": "Bodyweight", "z-press": "Barbell", "behind-the-neck press": "Barbell", "klokov press": "Barbell", "heavy barbell upright row": "Barbell", "heavy dumbbell seated press": "Dumbbell", "barbell push press heavy": "Barbell", "dumbbell curl": "Dumbbell", "hammer curl": "Dumbbell", "cable bicep curl": "Cable", "tricep pushdown": "Cable", "cable rope pushdown": "Cable", "bench dips": "Bodyweight", "cable overhead tricep extension": "Cable", "concentration curl": "Dumbbell", "wrist curl": "Barbell", "reverse wrist curl": "Barbell", "barbell curl": "Barbell", "ez-bar curl": "Barbell", "preacher curl": "Barbell", "incline dumbbell curl": "Dumbbell", "spider curl": "Barbell", "overhead tricep extension": "Dumbbell", "single-arm cable tricep pushdown": "Cable", "tricep kickback": "Dumbbell", "cable hammer curl": "Cable", "cross body hammer curl": "Dumbbell", "skull crushers": "Barbell", "close-grip bench press": "Barbell", "weighted dips": "Bodyweight", "ez-bar preacher curl heavy": "Barbell", "cheat barbell curl": "Barbell", "barbell drag curl": "Barbell", "jm press": "Barbell", "tate press": "Dumbbell", "floor skull crushers": "Barbell", "incline skull crushers": "Barbell", "plank": "Bodyweight", "side plank": "Bodyweight", "crunch": "Bodyweight", "dead bug": "Bodyweight", "bird dog": "Bodyweight", "lying leg raise": "Bodyweight", "kneeling cable crunch": "Cable", "heel touches": "Bodyweight", "hollow body hold": "Bodyweight", "cat-cow core hold": "Bodyweight", "russian twist": "Bodyweight", "bicycle crunch": "Bodyweight", "mountain climber": "Bodyweight", "captain's chair leg raise": "Machine", "reverse crunch": "Bodyweight", "ab wheel rollout": "Bodyweight", "cable woodchopper": "Cable", "side plank dip": "Bodyweight", "v-up": "Bodyweight", "flutter kicks": "Bodyweight", "hanging leg raise": "Bodyweight", "toes-to-bar": "Bodyweight", "dragon flag": "Bodyweight", "hanging windshield wipers": "Bodyweight", "barbell rollout": "Barbell", "weighted cable crunch": "Cable", "standing ab wheel": "Bodyweight", "l-sit hold": "Bodyweight", "weighted russian twist": "Dumbbell", "turkish get-up": "Dumbbell", "jumping jacks": "Bodyweight", "bodyweight squat": "Bodyweight", "step jacks": "Bodyweight", "low-impact high knees": "Bodyweight", "stationary bike sprint": "Machine", "shadow boxing": "Bodyweight", "butt kicks": "Bodyweight", "skater jumps": "Bodyweight", "mountain climbers light": "Bodyweight", "jump rope basic": "Bodyweight", "high knees": "Bodyweight", "kettlebell swing": "Dumbbell", "rowing machine sprint": "Machine", "battle ropes waves": "Bodyweight", "russian kettlebell clean": "Dumbbell", "medicine ball slam": "Bodyweight", "speed skaters": "Bodyweight", "squat jacks": "Bodyweight", "jump rope double unders": "Bodyweight", "lateral box shuffles": "Bodyweight", "burpees": "Bodyweight", "box jump": "Bodyweight", "barbell thruster": "Barbell", "man makers": "Dumbbell", "devil press": "Dumbbell", "assault bike max sprint": "Machine", "plyo push-up burpees": "Bodyweight", "heavy kettlebell snatch": "Dumbbell", "box jump overs": "Bodyweight", "weighted burpees": "Bodyweight"};

function assignExerciseMetadata(ex) {
  const name = (ex.name || "").toLowerCase().trim();
  const diff = ex.difficulty || exerciseDiffLookup[name] || "Intermediate";
  const equip = ex.equipment || exerciseEquipLookup[name] || "Standard";

  ex.difficulty = diff;
  ex.equipment = equip;
  return ex;
}

async function loadExercises() {
  try {
    const data = await api("/api/exercises");
    exercisesCache = Array.isArray(data) ? data.map(assignExerciseMetadata) : [];
  } catch (err) {
    exercisesCache = [];
    showToast(err.message, "error");
  }
  filterExercisesCombined(document.getElementById("exerciseSearchInput")?.value || "");
}

function renderExercises(list) {
  const container = document.getElementById("exercisesGridContainer");
  if (!container) return;

  if (!list || list.length === 0) {
    const emptyMsg = (currentApexLang === "ru") ? "Упражнения не найдены." : "No exercises found.";
    container.innerHTML = `<div style="grid-column: 1/-1; text-align: center; color: var(--text-gray); padding: 3rem;">${emptyMsg}</div>`;
    return;
  }

  const showEditBtn = canEditMedia();
  const isAdmin = !!(currentUser && currentUser.role === "Admin");
  const isTrainer = !!(currentUser && currentUser.role === "Trainer");
  const isRu = (currentApexLang === "ru");
  container.innerHTML = list.map(ex => {
    const diffColor = ex.difficulty === "Advanced" ? "var(--accent-gold)" : ex.difficulty === "Beginner" ? "var(--neon-lime)" : "var(--accent-cyan)";
    const descFallback = (currentApexLang === "ru") ? "Правильная биомеханика и мышечная координация." : "Proper biomechanics and muscular coordination.";
    const fallbackImg = "https://images.unsplash.com/photo-1571019614242-c5c5dee9f50b?q=80&w=600&auto=format&fit=crop";
    const safeImg = escapeHtml(sanitizeUrl(ex.imageUrl, fallbackImg));
    const safeName = escapeHtml(ex.name);
    const safeDesc = escapeHtml(ex.description || descFallback);
    const safeMuscle = escapeHtml(translateTerm(ex.muscleGroup || 'Full Body'));
    const safeDiff = escapeHtml(translateTerm(ex.difficulty || 'Intermediate'));
    const safeEquip = escapeHtml(translateTerm(ex.equipment || 'Standard'));
    const exId = Number(ex.id);
    let footerActionHtml = `<button class="btn btn-ghost btn-sm" onclick="event.stopPropagation(); openImmersiveWorkoutPlayerById(${exId})">${translateTerm('train_btn')}</button>`;
    if (isAdmin) {
      footerActionHtml = `
        <div style="display:flex; gap:0.35rem;" onclick="event.stopPropagation();">
          <button type="button" class="btn-mini" onclick="openEditExerciseModal(${exId})" title="${isRu ? 'Редактировать' : 'Edit'}">✏️</button>
          <button type="button" class="btn-mini danger" onclick="handleDeleteExercise(${exId})" title="${isRu ? 'Удалить' : 'Delete'}">🗑️</button>
        </div>
      `;
    } else if (isTrainer) {
      footerActionHtml = `<button type="button" class="btn-mini lime" onclick="event.stopPropagation(); openEditExerciseMediaModal(${exId})">📷 ${isRu ? 'Медиа' : 'Media'}</button>`;
    }
    return `
    <div class="exercise-card" onclick="openExerciseVideoModal(${exId})">
      <div class="exercise-thumb-wrap">
        <img src="${safeImg}" alt="${safeName}" loading="lazy">
        ${showEditBtn ? `
          <button type="button" class="exercise-edit-btn" title="${currentApexLang === 'ru' ? 'Изменить фото / видео' : 'Edit photo / video'}" onclick="event.stopPropagation(); openEditExerciseMediaModal(${exId})">
            <span>📷</span> <span>${currentApexLang === 'ru' ? 'Медиа' : 'Media'}</span>
          </button>
        ` : ''}
        <div class="exercise-play-badge">
          <div class="play-icon-circle">▶</div>
        </div>
      </div>
      <div class="exercise-card-body">
        <div>
          <div style="display: flex; gap: 0.4rem; margin-bottom: 0.4rem; flex-wrap: wrap;">
            <span class="badge badge-Active">${safeMuscle}</span>
            <span class="badge" style="color: ${diffColor}; border-color: rgba(255,255,255,0.15);">${safeDiff}</span>
            <span class="badge" style="color: var(--text-gray);">${safeEquip}</span>
          </div>
          <div class="exercise-title">${safeName}</div>
          <p style="font-size: 0.8rem; color: var(--text-gray); line-height: 1.4; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;">
            ${safeDesc}
          </p>
        </div>
        <div style="display: flex; justify-content: space-between; align-items: center; margin-top: 1rem; border-top: 1px solid var(--border-carbon); padding-top: 0.75rem;">
          <span style="font-family: var(--font-mono); font-size: 0.72rem; color: var(--neon-lime);">${translateTerm('watch_tech')}</span>
          ${footerActionHtml}
        </div>
      </div>
    </div>
  `;
  }).join('');
}

function handleExerciseSearch() {
  const q = document.getElementById("exerciseSearchInput")?.value || "";
  filterExercisesCombined(q);
}

function handleExerciseFilter() {
  const q = document.getElementById("exerciseSearchInput")?.value || "";
  filterExercisesCombined(q);
}

function filterExercisesCombined(query = "") {
  const muscle = (document.getElementById("exerciseMuscleFilter")?.value || "").trim().toLowerCase();
  const diff = (document.getElementById("exerciseDiffFilter")?.value || "").trim().toLowerCase();
  const q = query.trim().toLowerCase();

  const filtered = exercisesCache.filter(ex => {
    const exName = (ex.name || "").toLowerCase();
    const exDesc = (ex.description || "").toLowerCase();
    const exMuscle = (ex.muscleGroup || "").toLowerCase();
    const exDiff = (ex.difficulty || "").toLowerCase();

    const matchesQuery = !q || exName.includes(q) || exDesc.includes(q);
    const matchesMuscle = !muscle || exMuscle === muscle;
    const matchesDiff = !diff || exDiff === diff;

    return matchesQuery && matchesMuscle && matchesDiff;
  });

  renderExercises(filtered);
}

function getYouTubeEmbedUrl(url) {
  if (!url) return "https://www.youtube.com/embed/rT7DgCr-3pg?autoplay=1&rel=0";
  try {
    let videoId = "";
    if (url.includes("watch?v=")) {
      videoId = url.split("watch?v=")[1].split("&")[0];
    } else if (url.includes("youtu.be/")) {
      videoId = url.split("youtu.be/")[1].split("?")[0];
    } else if (url.includes("embed/")) {
      videoId = url.split("embed/")[1].split("?")[0];
    } else {
      videoId = url;
    }
    videoId = (videoId || "").trim();
    if (!/^[A-Za-z0-9_-]{6,20}$/.test(videoId)) {
      return "https://www.youtube.com/embed/rT7DgCr-3pg?autoplay=1&rel=0";
    }
    return `https://www.youtube.com/embed/${videoId}?autoplay=1&rel=0`;
  } catch {
    return "https://www.youtube.com/embed/rT7DgCr-3pg?autoplay=1&rel=0";
  }
}

let currentVideoModalExerciseId = null;

function openExerciseVideoModal(id) {
  currentVideoModalExerciseId = id;
  const ex = exercisesCache.find(e => e.id === id);
  if (!ex) return;

  const descInst = (currentApexLang === "ru") ? "Концентрируйтесь на правильной биомеханике, фазе растяжения и пиковом сокращении." : "Focus on proper biomechanics, eccentric control and peak contraction.";
  document.getElementById("videoModalTitle").textContent = (ex.name || "").toUpperCase();
  document.getElementById("videoModalInstructions").textContent = ex.description || descInst;
  
  const badgesContainer = document.getElementById("videoModalBadges");
  badgesContainer.innerHTML = `
    <span class="badge badge-Active">${escapeHtml(translateTerm(ex.muscleGroup || 'Full Body'))}</span>
    <span class="badge">${escapeHtml(translateTerm(ex.difficulty || 'Intermediate'))}</span>
    <span class="badge">${escapeHtml(translateTerm(ex.equipment || 'Standard'))}</span>
  `;

  const rawUrl = sanitizeUrl(ex.videoUrl, "https://www.youtube.com/watch?v=rT7DgCr-3pg");
  const directBtn = document.getElementById("videoModalDirectLink");
  if (directBtn) directBtn.href = rawUrl;

  const editMediaBtn = document.getElementById("videoModalEditMediaBtn");
  if (editMediaBtn) editMediaBtn.classList.toggle("hidden", !canEditMedia());

  const embedUrl = getYouTubeEmbedUrl(rawUrl);
  const iframe = document.getElementById("videoModalIframe");
  if (iframe) iframe.src = embedUrl;

  openModal("videoModal");
}

// COACHES SYSTEM
const coachDefaultPhotos = {
  "mike trainer": "/images/coaches/marcus.jpg",
  "alex johnson": "/images/coaches/alex.jpg",
  "marcus vance": "/images/coaches/marcus.jpg",
  "david thorne": "/images/coaches/david.jpg",
  "viktor stone": "/images/coaches/viktor.jpg",
  "daniel miller": "https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d?q=80&w=600&auto=format&fit=crop",
  "dmitry sokolov": "/images/coaches/dmitry.jpg"
};

function getCoachPhoto(c) {
  if (c.imageUrl && c.imageUrl.trim() && !c.imageUrl.includes("photo-1534528741775-53994a69daeb")) {
    return c.imageUrl;
  }
  const key = (c.name || "").toLowerCase().trim();
  return coachDefaultPhotos[key] || "https://images.unsplash.com/photo-1583454110551-21f2fa2afe61?q=80&w=600&auto=format&fit=crop";
}

async function loadCoaches() {
  try {
    const remote = await api("/api/trainers");
    trainersCache = Array.isArray(remote) ? remote : [];
  } catch (err) {
    trainersCache = [];
    console.warn("Could not load coaches:", err);
  }
  applyCoachFilter(activeCoachCategory);
  renderLandingCoaches();
}

function renderLandingCoaches() {
  const grid = document.getElementById("landingTrainersGrid");
  if (!grid) return;
  const isRu = (currentApexLang === "ru");
  const fallbackCoachPhoto = "https://images.unsplash.com/photo-1583454110551-21f2fa2afe61?q=80&w=600&auto=format&fit=crop";
  const list = trainersCache.slice(0, 4);
  if (list.length === 0) {
    grid.innerHTML = `<p style="grid-column:1/-1; text-align:center; color:var(--text-gray);">${isRu ? "Список тренеров пока пуст." : "No coaches listed yet."}</p>`;
    return;
  }
  const role = currentUser?.role || "Guest";
  const hideBookBtn = (role === "Admin" || role === "Trainer");

  grid.innerHTML = list.map(c => {
    const cId = Number(c.id);
    const safePhoto = escapeHtml(sanitizeUrl(getCoachPhoto(c), fallbackCoachPhoto));
    const safeName = escapeHtml(c.name);
    const safeSpec = escapeHtml(translateTerm(c.specialization) || (isRu ? "Силовой Тренер" : "Strength Coach"));
    const expYears = Number(c.experienceYears || 0);
    const expText = isRu ? `${expYears} лет стажа` : `${expYears} yrs exp`;
    const safeBio = escapeHtml(c.bio || (isRu ? "Персональные тренировки, постановка техники и прогрессия нагрузок." : "Personal coaching, biomechanics and progressive strength programming."));
    return `
      <div class="trainer-athlete-card reveal-on-scroll visible">
        <div class="trainer-portrait-wrap">
          <img src="${safePhoto}" alt="${safeName}" loading="lazy">
          <span class="trainer-badge-pill">${expText}</span>
        </div>
        <div class="trainer-info-body">
          <div>
            <h3 class="trainer-name">${safeName}</h3>
            <div class="trainer-specialty">${safeSpec}</div>
            <p class="trainer-bio">${safeBio}</p>
          </div>
          ${hideBookBtn ? "" : `
            <button type="button" class="btn btn-lime btn-block" onclick="openCoachBookingModalById(${cId})">
              📅 ${isRu ? "Записаться" : "Book Session"}
            </button>
          `}
        </div>
      </div>
    `;
  }).join("");
}

function renderCoaches(list) {
  const container = document.getElementById("coachesCardsContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const mode = getListViewMode("coaches");
  const role = currentUser?.role || "Guest";
  const isAdmin = role === "Admin";
  const isTrainer = role === "Trainer";

  if (!list || list.length === 0) {
    container.className = "coaches-cards-grid";
    const emptyMsg = isRu ? "Тренеры по выбранной категории не найдены." : "No coaches found for this category.";
    container.innerHTML = `<div style="grid-column: 1/-1; text-align: center; color: var(--text-gray); padding: 3rem;">${emptyMsg}</div>`;
    return;
  }

  const fallbackCoachPhoto = "https://images.unsplash.com/photo-1583454110551-21f2fa2afe61?q=80&w=600&auto=format&fit=crop";

  if (mode === "compact") {
    container.className = "compact-list";
    container.innerHTML = list.map(c => {
      const safePhoto = escapeHtml(sanitizeUrl(getCoachPhoto(c), fallbackCoachPhoto));
      const safeName = escapeHtml(c.name);
      const safeSpec = escapeHtml(translateTerm(c.specialization) || (isRu ? 'Силовой Тренер' : 'Strength Coach'));
      const expYears = Number(c.experienceYears || 0);
      const cId = Number(c.id);

      const isSelf = isTrainer && isOwnTrainerCard(c);

      let actionHtml = '';
      if (isAdmin) {
        actionHtml = `
          <button type="button" class="btn-mini" onclick="openEditTrainerModal(${cId})" title="${isRu ? 'Редактировать' : 'Edit'}">✏️ ${isRu ? 'Изменить' : 'Edit'}</button>
          <button type="button" class="btn-mini danger" onclick="handleDeleteTrainer(${cId})" title="${isRu ? 'В архив' : 'Archive'}">🗄️</button>
        `;
      } else if (isTrainer) {
        if (isSelf) {
          actionHtml = `
            <span class="badge badge-Active" style="font-size:0.75rem;">👤 ${isRu ? 'Ваш профиль' : 'Your Profile'}</span>
            <button type="button" class="btn-mini lime" onclick="navigateTo('trainer')">🏋️ ${isRu ? 'В кабинет' : 'Cabinet'}</button>
          `;
        } else {
          actionHtml = `<span style="font-size:0.78rem; color:var(--text-gray); padding:4px 8px;">🤝 ${isRu ? 'Коллега' : 'Colleague'}</span>`;
        }
      } else {
        actionHtml = `<button type="button" class="btn-mini lime" onclick="openCoachBookingModalById(${cId})">📅 ${isRu ? 'Записаться' : 'Book'}</button>`;
      }

      return `
        <div class="compact-row">
          <div class="compact-row-main">
            <img src="${safePhoto}" alt="${safeName}" style="width:42px; height:42px; border-radius:50%; object-fit:cover; border:1px solid var(--border-carbon); flex-shrink:0;">
            <div>
              <div style="font-weight:700; font-size:0.94rem;">${safeName}</div>
              <div style="font-size:0.76rem; color:var(--text-gray);">${safeSpec} • ${expYears} ${isRu ? 'лет опыта' : 'yrs exp'}</div>
            </div>
          </div>
          <div class="compact-row-actions">
            ${actionHtml}
          </div>
        </div>
      `;
    }).join('');
    return;
  }

  container.className = "coaches-cards-grid";
  container.innerHTML = list.map(c => {
    const safePhoto = escapeHtml(sanitizeUrl(getCoachPhoto(c), fallbackCoachPhoto));
    const safeName = escapeHtml(c.name);
    const safeSpec = escapeHtml(translateTerm(c.specialization) || (isRu ? 'Силовой Тренер' : 'Strength Coach'));
    const completed = Number(c.completedSessions || 0);
    const expYears = Number(c.experienceYears || 0);
    const safeBio = escapeHtml(c.bio || (isRu ? 'Сертифицированный мастер-тренер с глубоким пониманием биомеханики.' : 'Certified master coach with deep understanding of biomechanics.'));
    const cId = Number(c.id);

    const isSelf = isTrainer && isOwnTrainerCard(c);

    let actionHtml = '';
    if (isAdmin) {
      actionHtml = `
        <div style="display:flex; gap:0.45rem; width:100%;">
          <button type="button" class="btn btn-ghost btn-sm" style="flex:1;" onclick="openEditTrainerModal(${cId})">✏️ ${isRu ? 'Изменить' : 'Edit'}</button>
          <button type="button" class="btn btn-ghost btn-sm" style="color:#ff6b78; border-color:rgba(255,51,68,0.3);" onclick="handleDeleteTrainer(${cId})">🗄️ ${isRu ? 'В архив' : 'Archive'}</button>
        </div>
      `;
    } else if (isTrainer) {
      if (isSelf) {
        actionHtml = `
          <div style="display:flex; flex-direction:column; gap:0.45rem; width:100%;">
            <div style="background: rgba(220, 255, 0, 0.08); border: 1px dashed var(--accent-lime); border-radius: 8px; padding: 0.5rem; text-align: center;">
              <span style="color: var(--accent-lime); font-size: 0.78rem; font-weight: 700; letter-spacing: 0.05em;">👤 ${isRu ? 'ЭТО ВАШ ПРОФИЛЬ' : 'YOUR COACH PROFILE'}</span>
            </div>
            <button class="btn btn-outline-lime btn-block" onclick="navigateTo('trainer')">
              🏋️ ${isRu ? 'ПЕРЕЙТИ В КАБИНЕТ ТРЕНЕРА' : 'GO TO TRAINER CABINET'}
            </button>
          </div>
        `;
      } else {
        actionHtml = `
          <div style="text-align: center; padding: 0.6rem; color: var(--text-gray); font-size: 0.8rem; border-top: 1px solid var(--border-carbon); border-radius: 6px; background: rgba(255,255,255,0.02);">
            🤝 ${isRu ? 'Коллега по тренерскому штабу' : 'Colleague Coach'}
          </div>
        `;
      }
    } else {
      actionHtml = `
        <button class="btn btn-lime btn-block" onclick="openCoachBookingModalById(${cId})">
          ${isRu ? 'ЗАПИСАТЬСЯ НА ТРЕНИРОВКУ' : 'BOOK SESSION'}
        </button>
      `;
    }

    return `
    <div class="coach-card">
      <div class="coach-image-wrap">
        <img src="${safePhoto}" alt="${safeName}">
      </div>
      <div class="coach-card-info">
        <div>
          <div class="coach-name">${safeName}</div>
          <div class="coach-spec">${safeSpec}</div>
          <div class="coach-stats-row">
            <span>🔥 ${completed} ${isRu ? 'ПРОВЕДЕНО' : 'COMPLETED'}</span>
            <span>⏳ ${expYears} ${isRu ? 'ЛЕТ' : 'YRS'}</span>
          </div>
          <p style="font-size: 0.8rem; color: var(--text-gray); line-height: 1.4; margin-bottom: 1.2rem;">
            ${safeBio}
          </p>
        </div>
        <div style="display:flex; flex-direction:column; gap:0.5rem;">
          ${actionHtml}
        </div>
      </div>
    </div>
  `;
  }).join('');
}

function applyCoachFilter(category = "All") {
  activeCoachCategory = category || "All";
  if (activeCoachCategory === "All") {
    renderCoaches(trainersCache);
    return;
  }

  const categoryKeywords = {
    "Strength": ["strength", "power", "weightlifting", "силов"],
    "Weight Loss": ["weight loss", "weight", "nutrition", "cardio", "conditioning", "hyrox", "metabolic", "снижен", "похуд"],
    "Bodybuilding": ["bodybuilding", "hypertrophy", "physique", "бодибилд", "гипертроф"],
    "Cardio": ["cardio", "hyrox", "conditioning", "endurance", "crossfit", "кардио", "выносл"],
    "Beginner": ["beginner", "posture", "corrective", "habit", "начал"]
  };
  const keywords = categoryKeywords[activeCoachCategory] || [activeCoachCategory.toLowerCase()];

  const filtered = trainersCache.filter(c => {
    if (c.category && c.category === activeCoachCategory) return true;
    const text = `${c.specialization || ""} ${c.bio || ""}`.toLowerCase();
    return keywords.some(kw => text.includes(kw));
  });
  renderCoaches(filtered);
}

function filterCoaches(category, btnEl) {
  btnEl.closest(".filter-chips-row").querySelectorAll(".filter-chip-btn").forEach(b => b.classList.remove("active"));
  btnEl.classList.add("active");
  applyCoachFilter(category);
}

async function openCoachBookingModalById(id) {
  const isRu = (currentApexLang === "ru");
  if (!currentUser) {
    showToast(isRu ? "Войдите в аккаунт для записи к тренеру" : "Please sign in to book a coaching session", "info");
    navigateTo("auth");
    return;
  }
  if (currentUser.role === "Admin") {
    showToast(isRu ? "Администратор управляет расписанием и не записывается на тренировки" : "Admin manages schedules and cannot book personal sessions", "warning");
    return;
  }
  const coach = trainersCache.find(c => Number(c.id) === Number(id));
  if (!coach) {
    showToast(isRu ? "Тренер не найден" : "Coach not found", "error");
    return;
  }
  if (currentUser.role === "Trainer") {
    const isSelf = isOwnTrainerCard(coach);
    if (isSelf) {
      showToast(isRu ? "Вы являетесь тренером и не можете записаться к самому себе" : "You cannot book a session with yourself", "warning");
    } else {
      showToast(isRu ? "Запись на тренировки доступна только клиентам клуба" : "Session bookings are only available for club clients", "warning");
    }
    return;
  }
  await openCoachBookingModal(coach);
}

async function openCoachBookingModal(coachOrName) {
  const isRu = (currentApexLang === "ru");
  if (!currentUser) {
    showToast(isRu ? "Войдите в аккаунт для записи к тренеру" : "Please sign in to book a coaching session", "info");
    navigateTo("auth");
    return;
  }
  if (currentUser.role === "Admin") {
    showToast(isRu ? "Администратор управляет расписанием и не записывается на тренировки" : "Admin manages schedules and cannot book personal sessions", "warning");
    return;
  }

  const coach = (typeof coachOrName === "object" && coachOrName)
    ? coachOrName
    : trainersCache.find(c => c.name === coachOrName) || { id: 0, name: String(coachOrName || "Coach"), specialization: "" };

  if (currentUser.role === "Trainer") {
    const isSelf = isOwnTrainerCard(coach);
    if (isSelf) {
      showToast(isRu ? "Вы являетесь тренером и не можете записаться к самому себе" : "You cannot book a session with yourself", "warning");
    } else {
      showToast(isRu ? "Запись на тренировки доступна только клиентам клуба" : "Session bookings are only available for club clients", "warning");
    }
    return;
  }

  const idInput = document.getElementById("bookingTrainerIdInput");
  if (idInput) idInput.value = coach.id || "";
  document.getElementById("bookingCoachName").textContent = coach.name || "Coach";
  const specEl = document.getElementById("bookingCoachSpec");
  if (specEl) specEl.textContent = translateTerm(coach.specialization || "");

  const notesEl = document.getElementById("bookNotesInput");
  if (notesEl) notesEl.value = "";

  const today = getTodayIsoLocal(0);
  const dateInput = document.getElementById("bookDateInput");
  if (dateInput) {
    dateInput.min = today;
    dateInput.value = today;
  }

  openModal("coachBookingModal");
  await loadOccupiedBookingSlots();
}

async function handleConfirmBooking(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  if (!currentUser) {
    showToast(isRu ? "Необходима авторизация" : "Authentication required", "error");
    navigateTo("auth");
    return;
  }
  if (currentUser.role === "Admin") {
    showToast(isRu ? "Администратор не может записываться на персональные тренировки" : "Admins cannot book personal training sessions", "error");
    return;
  }
  if (currentUser.role === "Trainer") {
    showToast(isRu ? "Тренеры не могут создавать персональные записи" : "Coaches cannot book personal sessions", "error");
    return;
  }

  const trainerId = Number(document.getElementById("bookingTrainerIdInput")?.value || 0);
  const name = document.getElementById("bookingCoachName").textContent;
  const sessionDate = document.getElementById("bookDateInput").value;
  const timeSlot = document.getElementById("bookTimeInput").value;
  const sessionType = document.getElementById("bookTypeInput").value;
  const notes = document.getElementById("bookNotesInput")?.value.trim() || "";
  const btn = document.getElementById("bookSubmitBtn");

  if (!trainerId) {
    showToast(isRu ? "Выберите тренера из каталога" : "Please choose a trainer", "error");
    return;
  }

  if (btn) btn.disabled = true;
  try {
    await api("/api/bookings", "POST", { trainerId, sessionDate, timeSlot, sessionType, notes });
    closeModal("coachBookingModal");
    showToast(isRu
      ? `✓ Запись к тренеру ${name} создана на ${sessionDate} в ${timeSlot}!`
      : `✓ Booking with ${name} created for ${sessionDate} at ${timeSlot}!`, "success");
    await loadClientBookings();
    if (currentActiveView === "trainer") await loadTrainerWorkspace();
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось создать запись" : "Booking failed"), "error");
    await loadOccupiedBookingSlots();
  } finally {
    if (btn) btn.disabled = false;
  }
}

const exerciseNameRuMap = {
  "bench press": "Жим штанги лёжа",
  "barbell squat": "Приседания со штангой",
  "pull-up": "Подтягивания",
  "overhead press": "Армейский жим стоя",
  "incline dumbbell press": "Наклонный жим гантелей",
  "romanian deadlift": "Румынская тяга",
  "lat pulldown": "Тяга верхнего блока",
  "lateral raise": "Махи гантелями в стороны",
  "chest dips": "Отжимания на брусьях",
  "push-up": "Отжимания от пола",
  "deadlift": "Становая тяга",
  "dumbbell curl": "Сгибания на бицепс",
  "barbell curl": "Подъем штанги на бицепс",
  "tricep pushdown": "Разгибания на трицепс в блоке",
  "leg press": "Жим ногами",
  "leg extension": "Разгибания ног в тренажере",
  "lying leg curl": "Сгибания ног лежа",
  "seated cable row": "Горизонтальная тяга блока"
};

function translateExerciseName(name) {
  if (!name) return "";
  if (currentApexLang !== "ru") return name;
  return exerciseNameRuMap[name.toLowerCase().trim()] || name;
}

// IMMERSIVE WORKOUT PLAYER CONTROLLER
const DEFAULT_PLAYER_SETS = 3;
const DEFAULT_PLAYER_REPS = 10;
let playerTotalSets = DEFAULT_PLAYER_SETS;
let playerPlanStep = null;

/** The plan containing the exercise (the pinned dashboard plan wins) and the exercise position in it. */
function findPlanForExercise(exerciseId) {
  const pinnedFirst = [...workoutPlansCache].sort((a, b) =>
    Number(Number(b.id) === Number(selectedDashboardPlanId)) - Number(Number(a.id) === Number(selectedDashboardPlanId)));
  for (const plan of pinnedFirst) {
    const index = (plan.exercises || []).findIndex(item => Number(item.exerciseId) === Number(exerciseId));
    if (index >= 0) return { plan, index };
  }
  return { plan: null, index: -1 };
}

function openImmersiveWorkoutPlayerById(id) {
  const ex = exercisesCache.find(e => Number(e.id) === Number(id));
  openImmersiveWorkoutPlayer(ex ? ex.name : "");
}

function openImmersiveWorkoutPlayer(exerciseName = "") {
  const ex = exercisesCache.find(e => e.name.toLowerCase() === exerciseName.toLowerCase()) || exercisesCache[0];
  if (!ex) {
    navigateTo("exercises");
    return;
  }
  const isRu = (currentApexLang === "ru");
  const { plan, index } = findPlanForExercise(ex.id);
  const item = plan ? plan.exercises[index] : null;

  activePlayerExercise = ex.name;
  playerPlanStep = plan ? { planId: Number(plan.id), index } : null;
  playerTotalSets = Math.max(1, Number(item?.sets) || DEFAULT_PLAYER_SETS);
  playerReps = Math.max(1, Number(item?.repetitions) || DEFAULT_PLAYER_REPS);
  playerCurrentSet = 1;
  playerWeight = 0;

  document.getElementById("playerExTitle").textContent = translateExerciseName(ex.name).toUpperCase();
  document.getElementById("playerExCounter").textContent = plan
    ? (isRu ? `Упражнение ${index + 1} из ${plan.exercises.length}` : `Exercise ${index + 1} of ${plan.exercises.length}`)
    : (isRu ? "ТРЕНАЖЁР УПРАЖНЕНИЯ" : "EXERCISE PLAYER");
  document.getElementById("playerWeightVal").textContent = playerWeight;
  document.getElementById("playerRepsVal").textContent = playerReps;
  document.getElementById("playerWeightUnit").textContent = isRu ? "КГ" : "KG";
  document.getElementById("playerRepsUnit").textContent = isRu ? "ПОВТ" : "REPS";
  document.getElementById("playerCompleteSetText").textContent = isRu ? "✓ ЗАВЕРШИТЬ ПОДХОД" : "✓ COMPLETE SET";
  document.getElementById("playerExMuscle").textContent = translateTerm(ex.muscleGroup || "").toUpperCase();
  document.getElementById("playerExImage").src = sanitizeUrl(ex.imageUrl, "https://images.unsplash.com/photo-1571019614242-c5c5dee9f50b?q=80&w=800&auto=format&fit=crop");
  document.getElementById("playerExImage").alt = ex.name;
  document.getElementById("playerExBiomech").textContent = ex.description || "";
  updatePlayerTargetSummary();
  updateSetProgress();

  if (playerStopwatchInterval) clearInterval(playerStopwatchInterval);
  playerElapsedSeconds = 0;
  const stopwatchEl = document.getElementById("playerStopwatch");
  stopwatchEl.textContent = "00:00";
  playerStopwatchInterval = setInterval(() => {
    playerElapsedSeconds++;
    const mm = Math.floor(playerElapsedSeconds / 60).toString().padStart(2, "0");
    const ss = (playerElapsedSeconds % 60).toString().padStart(2, "0");
    stopwatchEl.textContent = `${mm}:${ss}`;
  }, 1000);

  document.getElementById("workoutPlayerModal").classList.remove("hidden");
}

function closeImmersiveWorkoutPlayer() {
  document.getElementById("workoutPlayerModal").classList.add("hidden");
  if (restTimerInterval) {
    clearInterval(restTimerInterval);
    restTimerInterval = null;
  }
  if (playerStopwatchInterval) {
    clearInterval(playerStopwatchInterval);
    playerStopwatchInterval = null;
  }
}

function updatePlayerTargetSummary() {
  const isRu = (currentApexLang === "ru");
  const weight = playerWeight > 0 ? (isRu ? ` • Вес: ${playerWeight} кг` : ` • Weight: ${playerWeight} kg`) : "";
  document.getElementById("playerExTarget").textContent = isRu
    ? `Подходы: ${playerTotalSets} × ${playerReps} повт.${weight}`
    : `${playerTotalSets} sets × ${playerReps} reps${weight}`;
}

function adjustPlayerWeight(delta) {
  playerWeight = Math.max(0, playerWeight + delta);
  document.getElementById("playerWeightVal").textContent = playerWeight;
  updatePlayerTargetSummary();
}

function adjustPlayerReps(delta) {
  playerReps = Math.max(1, playerReps + delta);
  document.getElementById("playerRepsVal").textContent = playerReps;
  updatePlayerTargetSummary();
}

let isCompletingSet = false;

function handleCompletePlayerSet() {
  if (isCompletingSet) return;
  isCompletingSet = true;
  setTimeout(() => { isCompletingSet = false; }, 500);

  const btn = document.getElementById("playerCompleteSetBtn");
  btn.classList.add("pulse-anim");
  setTimeout(() => btn.classList.remove("pulse-anim"), 400);

  const isRu = (currentApexLang === "ru");
  showToast(isRu ? `✓ Подход ${playerCurrentSet} из ${playerTotalSets} выполнен` : `✓ Set ${playerCurrentSet} of ${playerTotalSets} done`, "success");

  if (playerCurrentSet < playerTotalSets) {
    playerCurrentSet++;
    updateSetProgress();
    startRestCountdown(60);
    return;
  }

  updateSetProgress(true);
  const plan = playerPlanStep && workoutPlansCache.find(p => Number(p.id) === playerPlanStep.planId);
  const next = plan?.exercises?.[playerPlanStep.index + 1];
  setTimeout(() => {
    closeImmersiveWorkoutPlayer();
    if (next) {
      selectedDashboardPlanId = Number(plan.id);
      openImmersiveWorkoutPlayerById(next.exerciseId);
    } else {
      unlockDailyWorkoutCompletion();
    }
  }, 800);
}

function updateSetProgress(finished = false) {
  const isRu = (currentApexLang === "ru");
  const done = finished ? playerTotalSets : playerCurrentSet - 1;
  const label = document.getElementById("playerSetLabel");
  label.removeAttribute("data-i18n");
  label.textContent = `${isRu ? "ПОДХОД" : "SET"} ${playerCurrentSet} / ${playerTotalSets}`;
  document.getElementById("playerSetDots").innerHTML = Array.from({ length: playerTotalSets }, (_, i) => {
    const mark = i < done ? "✓" : i === done ? "●" : "○";
    return `<span class="badge ${i <= done ? "badge-Active" : ""}">${mark}</span>`;
  }).join("");
}

function startRestCountdown(seconds) {
  const box = document.getElementById("playerRestTimerBox");
  const disp = document.getElementById("restTimerDisplay");
  box.classList.remove("hidden");

  let remaining = seconds;
  if (restTimerInterval) clearInterval(restTimerInterval);

  restTimerInterval = setInterval(() => {
    remaining--;
    const m = Math.floor(remaining / 60).toString().padStart(2, "0");
    const s = (remaining % 60).toString().padStart(2, "0");
    disp.textContent = `${m}:${s}`;

    if (remaining <= 0) {
      clearInterval(restTimerInterval);
      box.classList.add("hidden");
      showToast(currentApexLang === "ru" ? "Время отдыха истекло! Начинайте следующий подход." : "Rest interval finished! Begin your next set.", "info");
    }
  }, 1000);
}

function skipRestTimer() {
  if (restTimerInterval) clearInterval(restTimerInterval);
  document.getElementById("playerRestTimerBox").classList.add("hidden");
}

function showAchievementDetail(title, desc) {
  showToast(`🏆 ${title}: ${desc}`, "info");
}

// PROGRESS CHARTS METRIC SWITCHER (REAL ACTIVITY TELEMETRY)
let activeProgressChartMetric = "workouts";
const chartMetricLabels = {
  workouts: { labelRu: "ТРЕНИРОВКИ", labelEn: "WORKOUTS" },
  visits: { labelRu: "ВИЗИТЫ В КЛУБ", labelEn: "CLUB VISITS" }
};

function switchChartMetric(metric, btn) {
  activeProgressChartMetric = metric || "workouts";
  btn.closest(".chart-toggle-group").querySelectorAll(".chart-toggle-btn").forEach(b => b.classList.remove("active"));
  btn.classList.add("active");

  if (typeof renderRealProgressChart === "function") {
    renderRealProgressChart(activeProgressChartMetric);
  }

  const ds = chartMetricLabels[activeProgressChartMetric] || chartMetricLabels.workouts;
  const isRu = (currentApexLang === "ru");
  const label = isRu ? ds.labelRu : ds.labelEn;
  showToast(isRu ? `График переключен на: ${label}` : `Chart switched to: ${label}`, "info");
}

// MODAL HELPERS
function openModal(id) {
  const m = document.getElementById(id);
  if (m) m.classList.remove("hidden");
}

function closeModal(id) {
  const m = document.getElementById(id);
  if (m) m.classList.add("hidden");
  if (id === "gatePassModal") stopGatePassTimer();
  if (id === "videoModal") {
    const iframe = document.getElementById("videoModalIframe");
    if (iframe) iframe.src = "";
  }
}

function toggleProfileDropdown(e) {
  if (e) e.stopPropagation();
  const dd = document.getElementById("profileDropdown");
  const wrap = document.getElementById("navUserCapsuleWrap");
  const btn = document.getElementById("userProfileTriggerBtn");
  if (dd) {
    const isOpen = dd.classList.toggle("open");
    if (wrap) wrap.classList.toggle("open", isOpen);
    if (btn) btn.setAttribute("aria-expanded", isOpen ? "true" : "false");
  }
}

function closeProfileDropdown() {
  const dd = document.getElementById("profileDropdown");
  const wrap = document.getElementById("navUserCapsuleWrap");
  const btn = document.getElementById("userProfileTriggerBtn");
  if (dd) dd.classList.remove("open");
  if (wrap) wrap.classList.remove("open");
  if (btn) btn.setAttribute("aria-expanded", "false");
}

window.addEventListener("click", () => {
  closeProfileDropdown();
});

document.addEventListener("keydown", (e) => {
  if (e.key !== "Escape") return;
  const player = document.getElementById("workoutPlayerModal");
  if (player && !player.classList.contains("hidden")) {
    closeImmersiveWorkoutPlayer();
    return;
  }
  document.querySelectorAll(".modal:not(.hidden)").forEach(m => {
    if (m.id) closeModal(m.id);
  });
});

// ADMIN CREATION & EDIT HANDLERS
async function populateTrainerUserSelect(selectedUserId = null, currentTrainerId = null) {
  const sel = document.getElementById("newTrainerUserId");
  if (!sel) return;
  const isRu = (currentApexLang === "ru");
  if (adminUsersCache.length === 0) {
    try {
      const users = await api("/api/users");
      if (Array.isArray(users)) adminUsersCache = users;
    } catch {}
  }
  const trainerUsers = adminUsersCache.filter(u => u.role === "Trainer");
  const linkedOtherUserIds = new Set(
    trainersCache
      .filter(t => t.userId && (!currentTrainerId || Number(t.id) !== Number(currentTrainerId)))
      .map(t => Number(t.userId))
  );

  sel.innerHTML = `<option value="">${isRu ? "— Без привязки —" : "— Unlinked —"}</option>` +
    trainerUsers.map(u => {
      const uid = Number(u.id);
      const takenByOther = linkedOtherUserIds.has(uid);
      const label = `${escapeHtml(u.name)} (${escapeHtml(u.email)})${takenByOther ? (isRu ? " — занят" : " — linked") : ""}`;
      return `<option value="${uid}" ${takenByOther ? "disabled" : ""}>${label}</option>`;
    }).join("");

  sel.value = selectedUserId ? String(selectedUserId) : "";
}

async function openAddTrainerModal() {
  if (!currentUser || currentUser.role !== "Admin") return;
  const isRu = (currentApexLang === "ru");
  document.querySelector("#trainerModal form")?.reset();
  const idEl = document.getElementById("editTrainerId");
  if (idEl) idEl.value = "";
  const expEl = document.getElementById("newTrainerExp");
  if (expEl) expEl.value = 5;
  const titleEl = document.getElementById("trainerModalTitle");
  if (titleEl) titleEl.textContent = isRu ? "ДОБАВИТЬ ТРЕНЕРА" : "ADD COACH";
  await populateTrainerUserSelect(null, null);
  openModal("trainerModal");
}

async function openEditTrainerModal(id) {
  if (!currentUser || currentUser.role !== "Admin") return;
  const coach = [...adminTrainerList, ...trainersCache].find(c => Number(c.id) === Number(id));
  if (!coach) return;
  const isRu = (currentApexLang === "ru");
  document.getElementById("editTrainerId").value = coach.id;
  document.getElementById("newTrainerName").value = coach.name || "";
  document.getElementById("newTrainerSpec").value = coach.specialization || "";
  document.getElementById("newTrainerExp").value = coach.experienceYears ?? 5;
  document.getElementById("newTrainerImageUrl").value = coach.imageUrl || "";
  document.getElementById("newTrainerBio").value = coach.bio || "";
  const titleEl = document.getElementById("trainerModalTitle");
  if (titleEl) titleEl.textContent = isRu ? "РЕДАКТИРОВАТЬ ТРЕНЕРА" : "EDIT COACH";
  await populateTrainerUserSelect(coach.userId || null, coach.id);
  openModal("trainerModal");
}

function openAddExerciseModal() {
  if (!currentUser || currentUser.role !== "Admin") return;
  const isRu = (currentApexLang === "ru");
  document.querySelector("#exerciseModal form")?.reset();
  const idEl = document.getElementById("editExerciseFormId");
  if (idEl) idEl.value = "";
  const titleEl = document.getElementById("exerciseModalTitle");
  if (titleEl) titleEl.textContent = isRu ? "ДОБАВИТЬ УПРАЖНЕНИЕ" : "ADD EXERCISE";
  openModal("exerciseModal");
}

function openEditExerciseModal(id) {
  if (!currentUser || currentUser.role !== "Admin") return;
  const ex = exercisesCache.find(e => Number(e.id) === Number(id));
  if (!ex) return;
  const isRu = (currentApexLang === "ru");
  document.getElementById("editExerciseFormId").value = ex.id;
  document.getElementById("newExName").value = ex.name || "";
  document.getElementById("newExMuscle").value = ex.muscleGroup || "Chest";
  document.getElementById("newExImageUrl").value = ex.imageUrl || "";
  document.getElementById("newExVideoUrl").value = ex.videoUrl || "";
  document.getElementById("newExDesc").value = ex.description || "";
  const titleEl = document.getElementById("exerciseModalTitle");
  if (titleEl) titleEl.textContent = isRu ? "РЕДАКТИРОВАТЬ УПРАЖНЕНИЕ" : "EDIT EXERCISE";
  openModal("exerciseModal");
}
let userActiveMembership = null;
let userMembershipsCache = [];

function openBuyMembershipModal(type = "Quarterly") {
  const isRu = (currentApexLang === "ru");
  if (!currentUser) {
    showToast(isRu ? "Войдите в аккаунт или зарегистрируйтесь для выбора тарифа" : "Please log in or register to choose a tariff", "info");
    navigateTo("auth");
    return;
  }
  if (currentUser.role !== "User") {
    showToast(isRu ? "Абонементы предназначены только для клиентов клуба." : "Memberships are for club clients only.", "warning");
    return;
  }
  const sel = document.getElementById("newMemType");
  const active = tariffsCache.filter(t => t.isActive);
  if (!sel || active.length === 0) {
    showToast(isRu ? "Тарифы временно недоступны. Попробуйте позже." : "Tariffs are temporarily unavailable.", "error");
    loadTariffs();
    return;
  }
  sel.innerHTML = active.map(t => `<option value="${escapeHtml(t.type)}">${escapeHtml(t.name)} — ${escapeHtml(formatMoney(t.price))} / ${formatDuration(t.durationMonths)}</option>`).join("");
  sel.value = active.some(t => t.type === type) ? type : active[0].type;
  const startEl = document.getElementById("newMemStartDate");
  if (startEl) startEl.value = getTodayIsoLocal(0);
  openModal("membershipModal");
  Promise.all([loadUserMembership(), loadWallet()]).then(() => updateMembershipDates());
  updateMembershipDates();
}

/** Shows when the purchase would start and end; the server computes the real dates. */
function updateMembershipDates() {
  const tariff = findTariff(document.getElementById("newMemType")?.value);
  const startEl = document.getElementById("newMemStartDate");
  const endEl = document.getElementById("newMemEndDate");
  const noteEl = document.getElementById("memScheduleNote");
  if (!tariff || !startEl || !endEl) return;
  const isRu = (currentApexLang === "ru");

  const last = userMembershipsCache
    .filter(m => (m.status === "Active" || m.status === "Frozen") && new Date(m.endDate) > new Date())
    .sort((a, b) => new Date(b.endDate) - new Date(a.endDate))[0];
  const today = getTodayIsoLocal(0);
  let note = "";
  startEl.disabled = !!last;
  startEl.min = today;
  if (last) {
    const extends_ = last.type === tariff.type;
    startEl.value = toLocalIsoDate(new Date(extends_ ? last.startDate : last.endDate));
    note = extends_
      ? (isRu ? `Продление: срок текущего абонемента увеличится на ${formatDuration(tariff.durationMonths)}.` : `Renewal: your current pass is extended by ${formatDuration(tariff.durationMonths)}.`)
      : (isRu ? `Новый тариф начнётся ${formatDate(last.endDate)}, после текущего. Оплаченное время не сгорает.` : `The new tariff starts on ${formatDate(last.endDate)}, after the current one.`);
  } else if (!startEl.value || startEl.value < today) {
    startEl.value = today;
  }

  const end = new Date(last ? last.endDate : startEl.value);
  end.setMonth(end.getMonth() + tariff.durationMonths);
  endEl.value = toLocalIsoDate(end);
  if (noteEl) noteEl.textContent = note;
  updateMembershipSummaryBox();
}

function updateMembershipSummaryBox() {
  const tariff = findTariff(document.getElementById("newMemType")?.value);
  if (!tariff) return;
  const isRu = (currentApexLang === "ru");
  const balance = Number(userWallet.balance || 0);
  const rest = balance - tariff.price;
  const set = (id, text) => {
    const el = document.getElementById(id);
    if (el) el.textContent = text;
  };
  set("memSummaryTierName", `${tariff.name} — ${formatDuration(tariff.durationMonths)}`);
  set("memSummaryPerks", clubPerks().slice(0, 3).join(" • "));
  set("memSummaryPrice", formatMoney(tariff.price));
  set("memWalletCurrentBal", formatMoney(balance));
  set("memWalletDeductVal", formatMoney(-tariff.price));
  set("memWalletRemainingVal", formatMoney(rest));
  const remaining = document.getElementById("memWalletRemainingVal");
  if (remaining) remaining.style.color = rest < 0 ? "#ff5252" : "#ffffff";
  document.getElementById("memWalletLowAlert")?.classList.toggle("hidden", rest >= 0);

  const submit = document.getElementById("memSubmitBtn");
  if (submit) {
    submit.disabled = rest < 0;
    submit.style.opacity = rest < 0 ? "0.6" : "1";
    submit.textContent = rest < 0
      ? (isRu ? "НЕДОСТАТОЧНО СРЕДСТВ" : "INSUFFICIENT BALANCE")
      : (isRu ? "ОПЛАТИТЬ ИЗ КОШЕЛЬКА" : "PAY FROM WALLET");
  }
}

async function handleCreateMembership(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const type = document.getElementById("newMemType").value;
  const startEl = document.getElementById("newMemStartDate");
  const startDate = !startEl.disabled && startEl.value > getTodayIsoLocal(0) ? startEl.value : null;

  await withBusyButton("memSubmitBtn", async () => {
    const created = await api("/api/memberships", "POST", { type, startDate });
    showToast(created.isUpcoming
      ? (isRu ? `Оплачено. Абонемент начнётся ${formatDate(created.startDate)}.` : `Paid. The pass starts on ${formatDate(created.startDate)}.`)
      : (isRu ? `Оплачено. Абонемент действует до ${formatDate(created.endDate)}.` : `Paid. The pass is valid until ${formatDate(created.endDate)}.`), "success");
    closeModal("membershipModal");
    await Promise.all([loadWallet(), loadUserMembership()]);
    navigateTo("membership");
  });
  updateMembershipSummaryBox();
}

async function loadUserMembership() {
  if (!currentUser || currentUser.role !== "User") return;
  try {
    const list = await api("/api/memberships");
    userMembershipsCache = Array.isArray(list) ? list : [];
    userActiveMembership = userMembershipsCache
      .filter(m => (m.status === "Active" || m.status === "Frozen") && !m.isUpcoming)
      .sort((a, b) => new Date(b.endDate) - new Date(a.endDate))[0] || null;
    renderUserPassCard(userActiveMembership);
    updateClientRealMetrics();
  } catch (err) {
    console.warn("Failed to load user membership:", err);
  }
}

function renderUserPassCard(m) {
  const el = id => document.getElementById(id);
  const badgeEl = el("userPassBadge");
  const tierEl = el("userPassTierName");
  const daysEl = el("userPassDaysLeft");
  const fillEl = el("userPassValidityFill");
  const expEl = el("userPassExpiresDate");
  const idEl = el("userPassId");
  const freezeBtn = el("userPassFreezeBtn");
  const nextEl = el("userPassUpcoming");
  const isRu = (currentApexLang === "ru");

  const upcoming = userMembershipsCache.filter(x => x.isUpcoming && x.status === "Active")
    .sort((a, b) => new Date(a.startDate) - new Date(b.startDate))[0];
  if (nextEl) {
    nextEl.textContent = upcoming
      ? (isRu ? `Следующий: ${tariffName(upcoming.type)} с ${formatDate(upcoming.startDate)}` : `Next: ${tariffName(upcoming.type)} from ${formatDate(upcoming.startDate)}`)
      : "";
  }

  [badgeEl, tierEl, daysEl].forEach(node => node?.removeAttribute("data-i18n"));
  if (!m) {
    if (badgeEl) {
      badgeEl.textContent = isRu ? "НЕТ АКТИВНОГО" : "NO ACTIVE PASS";
      badgeEl.className = "badge badge-Denied";
    }
    if (tierEl) tierEl.textContent = isRu ? "БЕЗ АБОНЕМЕНТА" : "NO ACTIVE PASS";
    if (daysEl) daysEl.textContent = isRu ? "0 ДНЕЙ ОСТАЛОСЬ" : "0 DAYS LEFT";
    if (fillEl) fillEl.style.width = "0%";
    if (expEl) expEl.textContent = "—";
    if (idEl) idEl.textContent = "—";
    if (freezeBtn) freezeBtn.style.display = "none";
    return;
  }

  const isFrozen = m.status === "Frozen";
  const start = new Date(m.startDate);
  const end = new Date(m.endDate);
  const daysLeft = Math.max(0, Math.ceil((end - Date.now()) / 86400000));
  const total = Math.max(1, end - start);
  const remainingPct = Math.min(100, Math.max(0, Math.round(((end - Date.now()) / total) * 100)));

  if (badgeEl) {
    badgeEl.textContent = isFrozen ? (isRu ? "❄️ ЗАМОРОЖЕН" : "❄️ FROZEN") : (isRu ? "АКТИВНЫЙ ПРОПУСК" : "VALID PASS");
    badgeEl.className = isFrozen ? "badge badge-Frozen" : "badge badge-Active";
  }
  if (tierEl) {
    tierEl.textContent = tariffName(m.type);
    tierEl.className = isFrozen ? "pass-tier-name text-cyan" : "pass-tier-name text-lime";
  }
  if (daysEl) daysEl.textContent = isRu ? `ОСТАЛОСЬ ДНЕЙ: ${daysLeft}` : `DAYS LEFT: ${daysLeft}`;
  if (fillEl) {
    fillEl.style.width = `${remainingPct}%`;
    fillEl.style.background = isFrozen ? "var(--accent-cyan)" : "var(--neon-lime)";
  }
  if (expEl) expEl.textContent = formatDate(end);
  if (idEl) idEl.textContent = `#APX-${m.id}`;
  if (freezeBtn) {
    const used = !isFrozen && (m.freezeCount || 0) >= 1;
    freezeBtn.removeAttribute("data-i18n");
    freezeBtn.style.display = "inline-flex";
    freezeBtn.disabled = used;
    freezeBtn.style.opacity = used ? "0.55" : "1";
    freezeBtn.className = isFrozen ? "btn btn-cyan btn-sm" : "btn btn-ghost btn-sm";
    freezeBtn.textContent = isFrozen ? (isRu ? "РАЗМОРОЗИТЬ" : "UNFREEZE")
      : used ? (isRu ? "ЗАМОРОЗКА ИСПОЛЬЗОВАНА" : "FREEZE USED")
      : (isRu ? "ЗАМОРОЗИТЬ" : "FREEZE");
  }
}

function handleRenewCurrentPass() {
  const type = (userActiveMembership && userActiveMembership.type) || "Quarterly";
  openBuyMembershipModal(type);
}

async function handleToggleFreezePass() {
  const isRu = (currentApexLang === "ru");
  if (!userActiveMembership) {
    showToast(isRu ? "Нет активного абонемента" : "No active pass", "error");
    return;
  }
  const freezing = userActiveMembership.status !== "Frozen";
  await withBusyButton("userPassFreezeBtn", async () => {
    const updated = await api(`/api/memberships/${userActiveMembership.id}/${freezing ? "freeze" : "unfreeze"}`, "POST");
    await loadUserMembership();
    showToast(freezing
      ? (isRu ? `Абонемент заморожен (до ${clubInfo.freezeDays} дней). Окончание: ${formatDate(updated.endDate)}.` : `Pass frozen (up to ${clubInfo.freezeDays} days). Expires ${formatDate(updated.endDate)}.`)
      : (isRu ? `Абонемент разморожен. Окончание: ${formatDate(updated.endDate)}.` : `Pass unfrozen. Expires ${formatDate(updated.endDate)}.`), "success");
  });
  renderUserPassCard(userActiveMembership);
}

function handleFreezeCurrentPass() {
  handleToggleFreezePass();
}

function handleShowPassDetails() {
  const isRu = (currentApexLang === "ru");
  const m = userActiveMembership;
  if (!m) {
    showToast(isRu ? "Нет активного абонемента" : "No active pass", "error");
    return;
  }
  const isFrozen = m.status === "Frozen";
  const daysLeft = Math.max(0, Math.ceil((new Date(m.endDate) - Date.now()) / 86400000));
  const set = (id, text) => {
    const el = document.getElementById(id);
    if (el) {
      el.removeAttribute("data-i18n");
      el.textContent = text;
    }
  };
  set("passModalStatus", isFrozen ? (isRu ? "❄️ ЗАМОРОЖЕН" : "❄️ FROZEN") : (isRu ? "АКТИВНЫЙ ПРОПУСК" : "VALID PASS"));
  const statusEl = document.getElementById("passModalStatus");
  if (statusEl) statusEl.className = isFrozen ? "badge badge-Frozen" : "badge badge-Active";
  set("passModalTierName", tariffName(m.type));
  set("passModalId", `#APX-${m.id}`);
  set("passModalDaysLeft", String(daysLeft));
  set("passModalDates", `${formatDate(m.startDate)} — ${formatDate(m.endDate)}`);
  const perksEl = document.getElementById("passModalPerksList");
  if (perksEl) {
    perksEl.innerHTML = clubPerks().map(p => `<li style="display:flex; gap:0.6rem;"><span style="color:var(--neon-lime); font-weight:bold;">✓</span> <span>${escapeHtml(p)}</span></li>`).join("");
  }
  openModal("passDetailsModal");
}

async function handleSaveTrainer(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const editId = document.getElementById("editTrainerId")?.value || "";
  const name = document.getElementById("newTrainerName").value.trim();
  const specialization = document.getElementById("newTrainerSpec").value.trim();
  const experienceYears = parseInt(document.getElementById("newTrainerExp")?.value || "5", 10);
  const bio = document.getElementById("newTrainerBio").value.trim();
  const imageUrl = document.getElementById("newTrainerImageUrl")?.value.trim() || "";
  const rawUid = document.getElementById("newTrainerUserId")?.value || "";
  const userId = rawUid ? parseInt(rawUid, 10) : null;

  if (isNaN(experienceYears) || experienceYears < 0 || experienceYears > 80) {
    showToast(isRu ? "Стаж должен быть от 0 до 80 лет" : "Experience must be between 0 and 80 years", "error");
    return;
  }

  try {
    if (editId) {
      await api(`/api/trainers/${editId}`, "PUT", { name, specialization, experienceYears, bio, imageUrl, userId });
      showToast(isRu ? "Данные тренера обновлены!" : "Coach updated successfully!", "success");
    } else {
      await api("/api/trainers", "POST", { name, specialization, experienceYears, bio, imageUrl, userId });
      showToast(isRu ? "Тренер успешно добавлен!" : "Coach added successfully!", "success");
    }
    e.target.reset();
    closeModal("trainerModal");
    await loadCoaches();
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Ошибка сохранения тренера" : "Error saving coach"), "error");
  }
}

async function handleDeleteTrainer(id) {
  const isRu = (currentApexLang === "ru");
  if (!confirm(isRu ? "Перенести тренера в архив? История тренировок сохранится." : "Archive this coach? Session history is kept.")) return;
  try {
    const res = await api(`/api/trainers/${id}`, "DELETE");
    showToast(res?.message || (isRu ? "Тренер в архиве" : "Coach archived"), "success");
    await loadCoaches();
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message, "error");
  }
}

async function handleSaveExercise(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const editId = document.getElementById("editExerciseFormId")?.value || "";
  const name = document.getElementById("newExName").value.trim();
  const muscleGroup = document.getElementById("newExMuscle").value;
  const description = document.getElementById("newExDesc").value.trim() || (isRu ? "Правильная биомеханика и мышечная координация." : "Proper biomechanics and muscular coordination.");
  const imageUrl = document.getElementById("newExImageUrl")?.value.trim() || "";
  const videoUrl = document.getElementById("newExVideoUrl")?.value.trim() || "";

  try {
    if (editId) {
      await api(`/api/exercises/${editId}`, "PUT", { name, muscleGroup, description, imageUrl, videoUrl });
      showToast(isRu ? "Упражнение обновлено!" : "Exercise updated successfully!", "success");
    } else {
      await api("/api/exercises", "POST", { name, muscleGroup, description, imageUrl, videoUrl });
      showToast(isRu ? "Упражнение добавлено!" : "Exercise added successfully!", "success");
    }
    e.target.reset();
    closeModal("exerciseModal");
    await loadExercises();
    if (currentActiveView === "admin") renderAdminCatalog();
    if (currentActiveView === "trainer") renderTrainerMediaList();
  } catch (err) {
    showToast(err.message || (isRu ? "Ошибка сохранения упражнения" : "Failed to save exercise"), "error");
  }
}

async function handleDeleteExercise(id) {
  const isRu = (currentApexLang === "ru");
  if (!confirm(isRu ? "Удалить это упражнение?" : "Delete this exercise?")) return;
  try {
    await api(`/api/exercises/${id}`, "DELETE");
    showToast(isRu ? "Упражнение удалено" : "Exercise deleted", "success");
    await loadExercises();
    if (currentActiveView === "admin") renderAdminCatalog();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось удалить упражнение" : "Failed to delete exercise"), "error");
  }
}

async function handleExFileUpload(event, targetInputId) {
  const file = event.target.files?.[0];
  if (!file) return;
  const isRu = (currentApexLang === "ru");
  const allowedTypes = ["image/jpeg", "image/png", "image/webp", "image/gif"];
  if (!allowedTypes.includes(file.type)) {
    showToast(isRu ? "Разрешены только изображения JPG, PNG, WebP или GIF." : "Only JPG, PNG, WebP, or GIF images are allowed.", "error");
    event.target.value = "";
    return;
  }
  if (file.size > 2 * 1024 * 1024) {
    showToast(isRu ? "Размер изображения не должен превышать 2 МБ." : "Image size must not exceed 2 MB.", "error");
    event.target.value = "";
    return;
  }

  const fd = new FormData();
  fd.append("file", file);
  showToast(isRu ? "Загрузка изображения на сервер..." : "Uploading image to server...", "info");

  try {
    const data = await api("/api/media/upload", "POST", fd);
    if (!data?.url) {
      throw new Error(isRu ? "Сервер не вернул адрес файла" : "The server did not return a file URL");
    }
    const input = document.getElementById(targetInputId);
    if (input) {
      input.value = data.url;
      if (targetInputId === "editExImageUrl") {
        previewEditExImage(data.url);
      } else if (targetInputId === "trOwnPhotoInput" && typeof previewTrainerOwnPhoto === "function") {
        previewTrainerOwnPhoto(data.url);
      }
    }
    showToast(isRu ? "Изображение загружено!" : "Image uploaded!", "success");
  } catch (err) {
    showToast(err.message || (isRu ? "Ошибка загрузки изображения" : "Image upload failed"), "error");
  } finally {
    event.target.value = "";
  }
}

function previewEditExImage(url) {
  const img = document.getElementById("editExImagePreview");
  const ph = document.getElementById("editExImagePreviewPlaceholder");
  const safe = sanitizeUrl(url, "");
  if (safe) {
    img.src = safe;
    img.style.display = "block";
    if (ph) ph.style.display = "none";
  } else {
    img.src = "";
    img.style.display = "none";
    if (ph) ph.style.display = "block";
  }
}

function openEditExerciseMediaModal(id) {
  if (!canEditMedia()) {
    showToast(currentApexLang === "ru" ? "Только тренер или администратор может изменять медиа" : "Only coaches or admins can edit media", "error");
    return;
  }
  const ex = exercisesCache.find(e => e.id === id);
  if (!ex) return;
  document.getElementById("editExId").value = ex.id;
  document.getElementById("editExerciseMediaSubtitle").textContent = ex.name.toUpperCase();
  const imgInput = document.getElementById("editExImageUrl");
  const videoInput = document.getElementById("editExVideoUrl");
  if (imgInput) imgInput.value = ex.imageUrl || "";
  if (videoInput) videoInput.value = ex.videoUrl || "";
  previewEditExImage(ex.imageUrl || "");
  openModal("editExerciseMediaModal");
}

async function handleSaveExerciseMedia(e) {
  e.preventDefault();
  const id = parseInt(document.getElementById("editExId").value, 10);
  const imageUrl = document.getElementById("editExImageUrl").value.trim();
  const videoUrl = document.getElementById("editExVideoUrl").value.trim();

  try {
    const updated = await api(`/api/exercises/${id}/media`, "PUT", { imageUrl, videoUrl });

    // Update in-memory cache from server response
    const target = exercisesCache.find(x => Number(x.id) === Number(id));
    if (target) {
      target.imageUrl = (updated && typeof updated.imageUrl === "string") ? updated.imageUrl : target.imageUrl;
      target.videoUrl = (updated && typeof updated.videoUrl === "string") ? updated.videoUrl : target.videoUrl;
    }

    showToast(currentApexLang === "ru" ? "Медиа успешно обновлено!" : "Media updated successfully!", "success");
    closeModal("editExerciseMediaModal");

    // If video modal is currently open for this exercise, refresh its video & direct link
    if (Number(currentVideoModalExerciseId) === Number(id)) {
      const finalVideoUrl = target?.videoUrl || videoUrl;
      const directBtn = document.getElementById("videoModalDirectLink");
      if (directBtn) directBtn.href = sanitizeUrl(finalVideoUrl, "https://www.youtube.com/watch?v=rT7DgCr-3pg");
      const iframe = document.getElementById("videoModalIframe");
      if (iframe) iframe.src = getYouTubeEmbedUrl(finalVideoUrl);
    }

    // Re-render exercise cards & workspace media views
    const q = document.getElementById("exerciseSearchInput")?.value || "";
    filterExercisesCombined(q);
    if (currentActiveView === "trainer" && typeof renderTrainerMediaList === "function") renderTrainerMediaList();
    if (currentActiveView === "admin" && typeof renderAdminCatalog === "function") renderAdminCatalog();
  } catch (err) {
    showToast(err.message || (currentApexLang === "ru" ? "Ошибка сохранения медиа" : "Failed to update media"), "error");
  }
}

// ==========================================
// APEX DIGITAL WALLET CLIENT CONTROLLER
// ==========================================
let userWallet = { balance: 0, transactions: [] };

async function loadWallet() {
  if (!currentUser) return;
  try {
    const data = await api("/api/wallet");
    if (data && typeof data.balance !== "undefined") {
      userWallet = data;
      updateWalletUI();
    }
  } catch (err) {
    console.warn("Could not fetch wallet:", err);
  }
}

function updateWalletUI() {
  const formatted = formatMoney(userWallet.balance);
  ["navWalletBalance", "profileWalletBalance", "memWalletCurrentBal"].forEach(id => {
    const el = document.getElementById(id);
    if (el) el.textContent = formatted;
  });
  renderWalletTransactions(userWallet.transactions || []);
  updateMembershipSummaryBox();
}

function renderWalletTransactions(txs) {
  const listEl = document.getElementById("walletTransactionsList");
  if (!listEl) return;

  const isRu = (currentApexLang === "ru");

  if (!txs || txs.length === 0) {
    listEl.innerHTML = `
      <div style="padding: 1.5rem; text-align: center; color: var(--text-gray); font-size: 0.82rem;">
        ${isRu ? "Операций пока нет. Пополнить кошелёк можно на ресепшене клуба." : "No transactions yet. Top up at the club reception."}
      </div>
    `;
    return;
  }

  // Sort newest first
  const sorted = [...txs].sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt));

  listEl.innerHTML = sorted.map(tx => {
    const isIncome = (tx.amount >= 0);
    const icon = isIncome ? "↓" : "↑";
    const sign = isIncome ? "+" : "-";
    const absAmount = formatMoney(Math.abs(Number(tx.amount)));
    const dateObj = new Date(tx.createdAt);
    const dateFormatted = dateObj.toLocaleDateString(isRu ? "ru-RU" : "en-US", {
      day: "2-digit",
      month: "short",
      hour: "2-digit",
      minute: "2-digit"
    });

    const desc = tx.description || "";

    return `
      <div class="wallet-tx-item">
        <div class="wallet-tx-meta">
          <div class="wallet-tx-icon ${isIncome ? 'income' : 'expense'}">${icon}</div>
          <div>
            <div class="wallet-tx-desc">${escapeHtml(desc)}</div>
            <div class="wallet-tx-time">${dateFormatted} • <span style="text-transform: uppercase;">${escapeHtml(tx.type)}</span></div>
          </div>
        </div>
        <div class="wallet-tx-amount ${isIncome ? 'income' : 'expense'}">
          ${sign}${escapeHtml(absAmount)}
        </div>
      </div>
    `;
  }).join("");
}

// ==========================================================
// UNIFIED WORKSPACE STATE: VIEW MODES, BOOKINGS, PLANS, TRAINER, ADMIN
// ==========================================================
const KEY_VIEW_MODES = "apex_view_modes";
const VIEW_SWITCH_IDS = {
  clientBookings: "clientBookingViewSwitch",
  coaches: "coachesViewSwitch",
  plans: "plansViewSwitch",
  trainerBookings: "trBookingViewSwitch",
  trainerPlans: "trPlansViewSwitch",
  trainerMedia: "trMediaViewSwitch",
  adminBookings: "admBookingViewSwitch",
  adminMemberships: "admMemViewSwitch",
  adminTrainers: "admTrainerViewSwitch",
  adminCatalog: "admCatalogViewSwitch",
  adminUsers: "admUsersViewSwitch"
};

let viewModes = (() => {
  try {
    const raw = localStorage.getItem(KEY_VIEW_MODES);
    return raw ? JSON.parse(raw) : {};
  } catch {
    return {};
  }
})();

let clientBookingsCache = [];
let clientCheckInsCache = [];
let trainerBookingsCache = [];
let adminBookingsCache = [];
let workoutPlansCache = [];
let adminMembershipsCache = [];
let adminUsersCache = [];
let adminInvitesCache = [];
let adminCheckInsCache = [];
let selectedDashboardPlanId = (() => {
  try { return Number(localStorage.getItem("apex_active_plan_id") || 0) || null; } catch { return null; }
})();

let clientBookingStatusFilter = "all";
let trainerBookingState = { status: "all", date: "all" };
let trainerMediaFilter = "all";
let trainerMediaLimit = 40;
let trainerActiveTab = "bookings";
let adminBookingState = { status: "all", date: "all" };
let adminMemStatusFilter = "all";
let adminCatalogSub = "exercises";
let adminCatalogLimit = 40;
let adminUserRoleFilter = "all";
let adminCheckInStatusFilter = "all";
let adminActiveTab = "bookings";

function getListViewMode(scope) {
  return viewModes[scope] === "compact" ? "compact" : "cards";
}

function setListViewMode(scope, mode, btnEl) {
  viewModes[scope] = mode === "compact" ? "compact" : "cards";
  try {
    localStorage.setItem(KEY_VIEW_MODES, JSON.stringify(viewModes));
  } catch {}

  const parent = btnEl ? btnEl.closest(".view-mode-switch") : document.getElementById(VIEW_SWITCH_IDS[scope]);
  if (parent) {
    parent.querySelectorAll(".view-mode-btn").forEach(b => {
      b.classList.toggle("active", b.dataset.mode === viewModes[scope]);
    });
  }

  if (scope === "clientBookings") renderClientBookings();
  if (scope === "coaches") applyCoachFilter(activeCoachCategory);
  if (scope === "plans") renderWorkoutPlansList();
  if (scope === "trainerBookings") renderTrainerBookings();
  if (scope === "trainerPlans") renderTrainerPlans();
  if (scope === "trainerMedia") renderTrainerMediaList();
  if (scope === "adminBookings") renderAdminBookings();
  if (scope === "adminMemberships") renderAdminMemberships();
  if (scope === "adminTrainers") renderAdminTrainers();
  if (scope === "adminCatalog") renderAdminCatalog();
  if (scope === "adminUsers") renderAdminUsers();
}

function restoreListViewSwitches() {
  for (const [scope, elId] of Object.entries(VIEW_SWITCH_IDS)) {
    const el = document.getElementById(elId);
    if (!el) continue;
    const mode = getListViewMode(scope);
    el.querySelectorAll(".view-mode-btn").forEach(b => {
      b.classList.toggle("active", b.dataset.mode === mode);
    });
  }
}

// FORMATTERS
function formatBookingStatusLabel(status) {
  const isRu = (currentApexLang === "ru");
  const labels = {
    Pending: isRu ? "⏳ Ожидает" : "⏳ Pending",
    Confirmed: isRu ? "✓ Подтверждена" : "✓ Confirmed",
    Completed: isRu ? "★ Завершена" : "★ Completed",
    Cancelled: isRu ? "✕ Отменена" : "✕ Cancelled",
    NoShow: isRu ? "∅ Не явился" : "∅ No show"
  };
  return labels[status] || status || "";
}

function formatSessionTypeLabel(type) {
  const isRu = (currentApexLang === "ru");
  if (type === "1on1") return isRu ? "1-on-1 Персональная" : "1-on-1 Personal";
  if (type === "Biomech") return isRu ? "Биомеханика и техника" : "Biomechanics & Form";
  if (type === "Nutrition") return isRu ? "Протокол питания" : "Nutrition Protocol";
  return type || "1-on-1";
}

function formatShortDate(dateStr) {
  if (!dateStr) return "";
  const isRu = (currentApexLang === "ru");
  try {
    const parts = dateStr.split("-");
    if (parts.length === 3) {
      const d = new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2]));
      return d.toLocaleDateString(isRu ? "ru-RU" : "en-US", { day: "2-digit", month: "short" }).toUpperCase();
    }
  } catch {}
  return dateStr;
}

// SHARED BOOKING RENDERERS (CARDS + COMPACT)
function renderBookingActionsHtml(b, roleMode, isCompact = false) {
  const isRu = (currentApexLang === "ru");
  const bId = Number(b.id);
  const active = b.status === "Pending" || b.status === "Confirmed";
  const button = (cls, onclick, icon, ru, en) =>
    `<button type="button" class="btn-mini ${cls}" onclick="${onclick}" title="${isRu ? ru : en}">${icon}${isCompact ? "" : ` ${isRu ? ru : en}`}</button>`;
  const reschedule = () => button("cyan", `openRescheduleBookingModal(${bId})`, "📅", "Перенести", "Reschedule");
  const cancel = () => button("danger", `updateBookingStatus(${bId}, 'Cancelled')`, "✕", "Отменить", "Cancel");
  const buttons = [];

  if (roleMode === "client") {
    if (active && b.canClientChange) {
      buttons.push(reschedule(), cancel());
    } else if (active && !b.hasStarted) {
      buttons.push(`<span style="font-size:0.72rem; color:var(--text-gray);">${isRu ? `Изменения закрыты за ${clubInfo.cancellationCutoffHours} ч до начала` : `Locked ${clubInfo.cancellationCutoffHours}h before start`}</span>`);
    }
    return buttons.join("");
  }

  if (b.status === "Pending" && !b.hasStarted) {
    buttons.push(button("lime", `updateBookingStatus(${bId}, 'Confirmed')`, "✓", "Подтвердить", "Confirm"));
  }
  if (b.status === "Confirmed" && b.hasStarted) {
    buttons.push(button("cyan", `updateBookingStatus(${bId}, 'Completed')`, "★", "Завершить", "Complete"));
    buttons.push(button("", `updateBookingStatus(${bId}, 'NoShow')`, "∅", "Не явился", "No show"));
  }
  if (active) {
    if (!b.hasStarted) buttons.push(reschedule());
    buttons.push(cancel());
  }
  if (roleMode === "admin") {
    buttons.push(`<button type="button" class="btn-mini danger" title="${isRu ? "Удалить запись" : "Delete booking"}" onclick="deleteBooking(${bId})">🗑️</button>`);
  }
  return buttons.join("");
}

function renderBookingCard(b, roleMode) {
  const isRu = (currentApexLang === "ru");
  const clientName = escapeHtml(b.userName || "Клиент");
  const clientInitial = escapeHtml((b.userName || "C").charAt(0).toUpperCase());
  const clientEmail = escapeHtml(b.userEmail || "");
  const trainerName = escapeHtml(b.trainerName || "");
  const safeDate = escapeHtml(formatShortDate(b.sessionDate));
  const safeTime = escapeHtml(b.timeSlot);
  const safeType = escapeHtml(formatSessionTypeLabel(b.sessionType));
  const statusCls = escapeHtml(b.status);
  const notesHtml = b.notes
    ? `<div class="booking-notes-box">💬 ${escapeHtml(b.notes)}</div>`
    : "";
  const actions = renderBookingActionsHtml(b, roleMode, false);

  return `
    <div class="booking-card status-${statusCls}">
      <div style="display: flex; align-items: flex-start; justify-content: space-between; gap: 0.6rem;">
        <div style="display: flex; align-items: center; gap: 0.65rem; min-width: 0;">
          <div class="client-mini-avatar">${roleMode === 'client' ? '🏋️' : clientInitial}</div>
          <div style="min-width: 0;">
            <div style="font-weight: 800; font-size: 0.96rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
              ${roleMode === 'client' ? trainerName : clientName}
            </div>
            <div style="font-size: 0.74rem; color: var(--text-gray); white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
              ${roleMode === 'client' ? escapeHtml(b.trainerSpecialization || '') : clientEmail}
            </div>
          </div>
        </div>
        <span class="booking-status-pill ${statusCls}">${escapeHtml(formatBookingStatusLabel(b.status))}</span>
      </div>

      <div class="booking-datetime-banner">
        <span style="color: var(--neon-lime);">📅 ${safeDate} • ${safeTime}</span>
        <span style="font-size: 0.72rem; color: var(--accent-cyan); font-weight: 600;">${safeType}</span>
      </div>

      ${roleMode === 'admin' ? `
        <div style="font-size: 0.78rem; color: var(--text-gray);">
          ${isRu ? 'Тренер:' : 'Coach:'} <strong style="color:#fff;">${trainerName}</strong>
        </div>
      ` : ''}

      ${notesHtml}

      ${actions ? `
        <div style="display: flex; gap: 0.45rem; flex-wrap: wrap; justify-content: flex-end; padding-top: 0.45rem; border-top: 1px solid var(--border-carbon);">
          ${actions}
        </div>
      ` : ''}
    </div>
  `;
}

function renderBookingCompactRow(b, roleMode) {
  const clientName = escapeHtml(b.userName || "Клиент");
  const clientInitial = escapeHtml((b.userName || "C").charAt(0).toUpperCase());
  const trainerName = escapeHtml(b.trainerName || "");
  const safeDate = escapeHtml(formatShortDate(b.sessionDate));
  const safeTime = escapeHtml(b.timeSlot);
  const safeType = escapeHtml(formatSessionTypeLabel(b.sessionType));
  const statusCls = escapeHtml(b.status);
  const actions = renderBookingActionsHtml(b, roleMode, true);
  const notesBadge = b.notes ? `<span style="font-size:0.74rem; color:var(--text-gray);" title="${escapeHtml(b.notes)}">💬 ${escapeHtml(b.notes.slice(0, 36))}${b.notes.length > 36 ? '...' : ''}</span>` : "";

  return `
    <div class="compact-row status-${statusCls}">
      <div class="compact-row-main">
        <div class="client-mini-avatar" style="width:30px; height:30px; font-size:0.8rem;">${roleMode === 'client' ? '🏋️' : clientInitial}</div>
        <strong style="font-size:0.88rem; min-width:120px;">${roleMode === 'client' ? trainerName : clientName}</strong>
        <span style="font-family:var(--font-mono); font-size:0.78rem; color:var(--neon-lime); font-weight:700;">📅 ${safeDate} ${safeTime}</span>
        <span class="badge" style="font-size:0.68rem;">${safeType}</span>
        ${roleMode === 'admin' ? `<span style="font-size:0.76rem; color:var(--text-gray);">→ ${trainerName}</span>` : ''}
        ${notesBadge}
      </div>
      <div class="compact-row-actions">
        <span class="booking-status-pill ${statusCls}">${escapeHtml(formatBookingStatusLabel(b.status))}</span>
        ${actions}
      </div>
    </div>
  `;
}

function renderBookingsList(containerId, items, viewMode, roleMode) {
  const container = document.getElementById(containerId);
  if (!container) return;
  const isRu = (currentApexLang === "ru");

  if (!items || items.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem; background:var(--bg-surface); border:1px dashed var(--border-carbon); border-radius:var(--radius-md); font-size:0.86rem;">${isRu ? 'Записей по выбранным фильтрам пока нет.' : 'No bookings match the current filters.'}</div>`;
    return;
  }

  if (viewMode === "compact") {
    container.className = "compact-list";
    container.innerHTML = items.map(b => renderBookingCompactRow(b, roleMode)).join("");
  } else {
    container.className = "cards-grid-responsive";
    container.innerHTML = items.map(b => renderBookingCard(b, roleMode)).join("");
  }
}

async function updateBookingStatus(id, newStatus) {
  if (newStatus === "Cancelled" && (currentUser?.role === "Trainer" || currentUser?.role === "Admin")) {
    document.getElementById("cancelBookingId").value = String(id);
    document.getElementById("cancelBookingReason").value = "";
    openModal("cancelBookingModal");
    return;
  }
  await submitBookingStatus(id, { status: newStatus });
}

async function submitBookingStatus(id, payload) {
  const isRu = (currentApexLang === "ru");
  try {
    await api(`/api/bookings/${id}/status`, "PATCH", payload);
    showToast(`${isRu ? "Статус записи обновлён" : "Booking status updated"}: ${formatBookingStatusLabel(payload.status)}`, "success");
    if (currentUser?.role === "User") await loadClientBookings();
    if (currentActiveView === "trainer") await loadTrainerWorkspace();
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message, "error");
  }
}

/** Staff cancellation with an optional reason shown to the client. */
async function handleStaffCancelBooking(e) {
  e.preventDefault();
  const id = Number(document.getElementById("cancelBookingId").value);
  const reason = document.getElementById("cancelBookingReason").value.trim() || null;
  closeModal("cancelBookingModal");
  await submitBookingStatus(id, { status: "Cancelled", reason });
}

async function deleteBooking(id) {
  const isRu = (currentApexLang === "ru");
  if (!confirm(isRu ? "Удалить эту запись из базы?" : "Delete this booking?")) return;
  try {
    await api(`/api/bookings/${id}`, "DELETE");
    showToast(isRu ? "Запись удалена" : "Booking deleted", "success");
    if (currentActiveView === "admin") await loadAdminWorkspace();
    if (currentActiveView === "trainer") await loadTrainerWorkspace();
    if (currentUser?.role === "User") await loadClientBookings();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось удалить запись" : "Failed to delete booking"), "error");
  }
}

// CLIENT BOOKINGS CONTROLLER
async function loadClientBookings() {
  if (!currentUser || currentUser.role !== "User") return;
  try {
    const list = await api("/api/bookings");
    clientBookingsCache = Array.isArray(list) ? list : [];
    renderDashboardBookings();
    renderClientBookings();
    updateClientRealMetrics();
  } catch (err) {
    console.warn("Could not load bookings:", err);
  }
}

function setClientBookingFilter(status, btnEl) {
  clientBookingStatusFilter = status;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  renderClientBookings();
}

function renderClientBookings() {
  const panel = document.getElementById("clientBookingsPanel");
  if (!panel || !currentUser || currentUser.role !== "User") return;

  const q = (document.getElementById("clientBookingSearch")?.value || "").trim().toLowerCase();
  const filtered = clientBookingsCache.filter(b => {
    if (clientBookingStatusFilter !== "all" && b.status !== clientBookingStatusFilter) return false;
    if (!q) return true;
    return `${b.trainerName || ""} ${b.sessionDate || ""} ${b.timeSlot || ""} ${b.notes || ""}`.toLowerCase().includes(q);
  });

  renderBookingsList("clientBookingsContainer", filtered, getListViewMode("clientBookings"), "client");
}

function renderDashboardBookings() {
  const container = document.getElementById("dashBookingsList");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const activeOrRecent = clientBookingsCache.filter(b => b.status !== "Cancelled").slice(0, 3);
  if (activeOrRecent.length === 0) {
    container.innerHTML = `<div style="color:var(--text-gray); font-size:0.84rem; padding:0.75rem 0;">${isRu ? 'У вас пока нет активных записей к тренеру. Нажмите «+ ЗАПИСАТЬСЯ», чтобы выбрать удобное время.' : 'No upcoming coach bookings yet. Click "+ BOOK COACH" to reserve a slot.'}</div>`;
    return;
  }
  container.innerHTML = activeOrRecent.map(b => renderBookingCompactRow(b, "client")).join("");
}

// RESCHEDULE BOOKING (CLIENT / TRAINER / ADMIN)
async function openRescheduleBookingModal(id) {
  const b = [...clientBookingsCache, ...trainerBookingsCache, ...adminBookingsCache]
    .find(x => Number(x.id) === Number(id));
  if (!b) return;
  const todayIso = getTodayIsoLocal(0);
  document.getElementById("rescheduleBookingIdInput").value = b.id;
  document.getElementById("rescheduleTrainerIdInput").value = b.trainerId;
  document.getElementById("rescheduleCoachName").textContent =
    `${b.trainerName || "Coach"}${currentUser?.role !== "User" && b.userName ? ` • ${b.userName}` : ""}`;
  const dateEl = document.getElementById("rescheduleDateInput");
  if (dateEl) dateEl.value = (b.sessionDate && b.sessionDate >= todayIso) ? b.sessionDate : todayIso;
  const notesEl = document.getElementById("rescheduleNotesInput");
  if (notesEl) notesEl.value = b.notes || "";
  await loadRescheduleOccupiedSlots(b.timeSlot);
  openModal("rescheduleBookingModal");
}

async function handleRescheduleBookingSubmit(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const id = Number(document.getElementById("rescheduleBookingIdInput")?.value || 0);
  const sessionDate = document.getElementById("rescheduleDateInput")?.value || "";
  const timeSlot = document.getElementById("rescheduleTimeInput")?.value || "";
  const notes = document.getElementById("rescheduleNotesInput")?.value?.trim() || null;
  const btn = document.getElementById("rescheduleSubmitBtn");
  if (!id || !sessionDate || !timeSlot) return;
  if (btn) btn.disabled = true;

  try {
    await api(`/api/bookings/${id}/reschedule`, "PATCH", { sessionDate, timeSlot, notes });
    const msg = currentUser?.role === "User"
      ? (isRu ? "Запись перенесена! Если она была подтверждена, тренер получит новый запрос." : "Booking rescheduled! Trainer will review the updated time.")
      : (isRu ? "Время записи обновлено!" : "Booking time updated!");
    showToast(msg, "success");
    closeModal("rescheduleBookingModal");
    if (currentUser?.role === "User") await loadClientBookings();
    if (currentActiveView === "trainer") await loadTrainerWorkspace();
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось перенести запись" : "Failed to reschedule booking"), "error");
    await loadRescheduleOccupiedSlots();
  } finally {
    if (btn) btn.disabled = false;
  }
}

// CLIENT REAL METRICS, STREAK, ACHIEVEMENTS & DASHBOARD PLAN
function toLocalIsoDate(d) {
  const yr = d.getFullYear();
  const mo = String(d.getMonth() + 1).padStart(2, "0");
  const dy = String(d.getDate()).padStart(2, "0");
  return `${yr}-${mo}-${dy}`;
}

async function loadClientCheckIns() {
  if (!currentUser || currentUser.role !== "User") return [];
  try {
    const list = await api("/api/check-ins");
    clientCheckInsCache = Array.isArray(list) ? list : [];
  } catch {
    clientCheckInsCache = [];
  }
  renderClientStreakFromCheckIns();
  updateClientRealMetrics();
  return clientCheckInsCache;
}

function getActiveActivityDatesSet(checkIns = clientCheckInsCache) {
  const set = new Set();
  if (Array.isArray(checkIns)) {
    checkIns.forEach(c => {
      if (c && c.status === "Granted" && c.checkInTime) {
        const dt = new Date(c.checkInTime);
        if (!isNaN(dt.getTime())) set.add(toLocalIsoDate(dt));
      }
    });
  }
  getCompletedWorkoutDates().forEach(d => set.add(d));
  return set;
}

function computeStreakDays(checkIns = clientCheckInsCache) {
  const activeSet = getActiveActivityDatesSet(checkIns);
  if (activeSet.size === 0) return 0;

  let cursor = new Date();
  const todayIso = toLocalIsoDate(cursor);
  if (!activeSet.has(todayIso)) {
    cursor.setDate(cursor.getDate() - 1);
    if (!activeSet.has(toLocalIsoDate(cursor))) return 0;
  }

  let streak = 0;
  for (let i = 0; i < 365; i++) {
    const iso = toLocalIsoDate(cursor);
    if (!activeSet.has(iso)) break;
    streak++;
    cursor.setDate(cursor.getDate() - 1);
  }
  return streak;
}

function renderClientStreakFromCheckIns() {
  const row = document.getElementById("dashWeekStreakRow");
  if (!row) return;
  const isRu = (currentApexLang === "ru");
  const dayLabels = isRu ? ["ПН", "ВТ", "СР", "ЧТ", "ПТ", "СБ", "ВС"] : ["MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"];
  const activeSet = getActiveActivityDatesSet(clientCheckInsCache);

  const now = new Date();
  const todayIso = toLocalIsoDate(now);
  const dayOfWeekMon0 = (now.getDay() + 6) % 7;
  const monday = new Date(now);
  monday.setDate(now.getDate() - dayOfWeekMon0);

  row.innerHTML = dayLabels.map((lbl, idx) => {
    const d = new Date(monday);
    d.setDate(monday.getDate() + idx);
    const iso = toLocalIsoDate(d);
    const isDone = activeSet.has(iso);
    const isToday = iso === todayIso;
    const cls = ["week-day-pill", isDone ? "completed" : "", isToday ? "today" : ""].filter(Boolean).join(" ");
    return `
      <div class="${cls}" title="${iso}">
        <span>${lbl}</span>
        <strong>${isDone ? "✓" : d.getDate()}</strong>
      </div>
    `;
  }).join("");
}

function updateClientRealMetrics() {
  if (!currentUser || currentUser.role !== "User") return;
  const isRu = (currentApexLang === "ru");
  const visits = Array.isArray(clientCheckInsCache) ? clientCheckInsCache.filter(c => c.status === "Granted").length : 0;
  const validBookings = Array.isArray(clientBookingsCache) ? clientBookingsCache.filter(b => b.status !== "Cancelled").length : 0;
  const completedBookings = Array.isArray(clientBookingsCache) ? clientBookingsCache.filter(b => b.status === "Completed").length : 0;
  const workoutDates = getCompletedWorkoutDates();
  const workouts = workoutDates.length;
  const streak = computeStreakDays(clientCheckInsCache);
  const hasActivePass = !!(userActiveMembership && userActiveMembership.status === "Active");

  const heroSub = document.getElementById("progHeroSubtitle");
  if (heroSub) {
    heroSub.textContent = isRu
      ? `Ваши реальные показатели: ${visits} входов СКУД • ${workouts} завершённых тренировок • ${validBookings} записей`
      : `Live telemetry: ${visits} ACS visits • ${workouts} completed workouts • ${validBookings} coach bookings`;
  }
  const heroStreak = document.getElementById("progHeroStreakText");
  if (heroStreak) {
    heroStreak.textContent = `${streak} ${isRu ? "ДНЕЙ СЕРИЯ" : "DAYS STREAK"}`;
  }

  const vEl = document.getElementById("progKpiVisits");
  const vSub = document.getElementById("progKpiVisitsSub");
  if (vEl) vEl.textContent = String(visits);
  if (vSub) vSub.textContent = isRu ? (visits > 0 ? "Подтверждённых входов СКУД" : "Получите пропуск на ресепшене") : (visits > 0 ? "Confirmed ACS check-ins" : "Get a gate pass at reception");

  const bEl = document.getElementById("progKpiBookings");
  const bSub = document.getElementById("progKpiBookingsSub");
  if (bEl) bEl.textContent = String(validBookings);
  if (bSub) bSub.textContent = isRu ? `Завершено с тренером: ${completedBookings}` : `Completed sessions: ${completedBookings}`;

  const wEl = document.getElementById("progKpiWorkouts");
  const wSub = document.getElementById("progKpiWorkoutsSub");
  if (wEl) wEl.textContent = String(workouts);
  if (wSub) wSub.textContent = isRu ? "Завершённых дней плана" : "Workout days completed";

  const pEl = document.getElementById("progKpiPass");
  const pSub = document.getElementById("progKpiPassSub");
  if (pEl) pEl.textContent = userActiveMembership ? (userActiveMembership.type || "Pass") : (isRu ? "Нет" : "None");
  if (pSub) {
    if (userActiveMembership) {
      const endStr = userActiveMembership.endDate ? formatShortDate(String(userActiveMembership.endDate).slice(0, 10)) : "";
      pSub.textContent = `${userActiveMembership.status}${endStr ? ` • ${isRu ? "до" : "until"} ${endStr}` : ""}`;
    } else {
      pSub.textContent = isRu ? "Оформите абонемент" : "Purchase a pass";
    }
  }

  const sEl = document.getElementById("progKpiStreak");
  const sSub = document.getElementById("progKpiStreakSub");
  if (sEl) sEl.textContent = String(streak);
  if (sSub) sSub.textContent = isRu ? "СКУД + выполненные планы" : "ACS + completed plans";

  const achGrid = document.getElementById("achievementsGrid");
  if (achGrid) {
    const achievements = [
      {
        icon: "🚪",
        title: isRu ? "Первый шаг" : "First Gate Scan",
        desc: isRu ? "Пройдите хотя бы 1 вход через СКУД клуба" : "Complete at least 1 club ACS check-in",
        unlocked: visits >= 1
      },
      {
        icon: "🎟️",
        title: isRu ? "Член клуба APEX" : "Active Club Member",
        desc: isRu ? "Активный клубный абонемент" : "Hold an active club membership",
        unlocked: hasActivePass
      },
      {
        icon: "📅",
        title: isRu ? "Старт с наставником" : "Booked a Coach",
        desc: isRu ? "Создайте первую запись к тренеру" : "Reserve your first coach session",
        unlocked: validBookings >= 1
      },
      {
        icon: "🤝",
        title: isRu ? "Первая сессия" : "Session Complete",
        desc: isRu ? "Завершите 1 персональную тренировку с тренером" : "Complete 1 coached training session",
        unlocked: completedBookings >= 1
      },
      {
        icon: "🏋️",
        title: isRu ? "План выполнен" : "Plan Finisher",
        desc: isRu ? "Завершите дневную тренировку в плеере" : "Complete a daily workout plan",
        unlocked: workouts >= 1
      },
      {
        icon: "🔥",
        title: isRu ? "Ритм 3 дня" : "3-Day Momentum",
        desc: isRu ? "Тренируйтесь или посещайте зал 3 дня подряд" : "Maintain a 3-day active streak",
        unlocked: streak >= 3
      },
      {
        icon: "⚡",
        title: isRu ? "Железная неделя" : "7-Day Iron Streak",
        desc: isRu ? "Серия активности 7 дней подряд" : "Maintain a 7-day active streak",
        unlocked: streak >= 7
      },
      {
        icon: "👑",
        title: isRu ? "Элита APEX VIP" : "APEX VIP Elite",
        desc: isRu ? "Годовой VIP-абонемент клуба" : "Activate a Yearly VIP membership",
        unlocked: !!(userActiveMembership && userActiveMembership.type === "Yearly" && userActiveMembership.status !== "Expired")
      }
    ];

    achGrid.innerHTML = achievements.map(a => `
      <div class="achievement-badge-card ${a.unlocked ? "unlocked" : "locked"}">
        <div class="badge-icon-box">${a.icon}</div>
        <div>
          <div style="display:flex; align-items:center; gap:0.5rem; margin-bottom:0.25rem;">
            <strong style="font-size:0.98rem;">${escapeHtml(a.title)}</strong>
            <span class="badge ${a.unlocked ? "badge-Active" : ""}" style="font-size:0.62rem;">
              ${a.unlocked ? (isRu ? "ОТКРЫТО ✓" : "UNLOCKED ✓") : (isRu ? "ЗАКРЫТО" : "LOCKED")}
            </span>
          </div>
          <p style="font-size:0.78rem; color:var(--text-gray); line-height:1.4;">${escapeHtml(a.desc)}</p>
        </div>
      </div>
    `).join("");
  }

  const profSub = document.getElementById("profileLevelSub");
  if (profSub) {
    profSub.textContent = isRu
      ? `ВИЗИТОВ: ${visits} • ТРЕНИРОВОК: ${completedBookings + workouts}`
      : `VISITS: ${visits} • WORKOUTS: ${completedBookings + workouts}`;
  }

  renderRealProgressChart(activeProgressChartMetric);
  renderUserPrCards();
}

function renderRealProgressChart(metric = activeProgressChartMetric) {
  const svg = document.getElementById("progressChartSvg");
  const linePath = document.getElementById("chartLinePath");
  const areaPath = document.getElementById("chartAreaPath");
  const w4Lbl = document.getElementById("chartWeek4Label");
  if (!svg || !linePath || !areaPath) return;

  const isRu = (currentApexLang === "ru");
  const now = new Date();
  now.setHours(0, 0, 0, 0);

  // 5 points across rolling 7-day windows: idx 0 = -34..-28d ... idx 4 = -6..0d (This week)
  const bucketForIso = (iso) => {
    if (!iso || typeof iso !== "string") return -1;
    const parts = iso.slice(0, 10).split("-");
    if (parts.length !== 3) return -1;
    const dt = new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2]));
    if (isNaN(dt.getTime())) return -1;
    const diffDays = Math.floor((now - dt) / 86400000);
    if (diffDays < 0 || diffDays > 34) return -1;
    return 4 - Math.floor(diffDays / 7);
  };

  const vCounts = [0, 0, 0, 0, 0];
  const wCounts = [0, 0, 0, 0, 0];
  const bCounts = [0, 0, 0, 0, 0];

  (clientCheckInsCache || []).forEach(c => {
    if (c && c.status === "Granted" && c.checkInTime) {
      const idx = bucketForIso(toLocalIsoDate(new Date(c.checkInTime)));
      if (idx >= 0) vCounts[idx]++;
    }
  });
  getCompletedWorkoutDates().forEach(iso => {
    const idx = bucketForIso(iso);
    if (idx >= 0) wCounts[idx]++;
  });
  (clientBookingsCache || []).forEach(b => {
    if (b && b.status === "Completed" && b.sessionDate) {
      const idx = bucketForIso(b.sessionDate);
      if (idx >= 0) bCounts[idx]++;
    }
  });

  const vals = [0, 1, 2, 3, 4].map(i => metric === "visits" ? vCounts[i] : wCounts[i] + bCounts[i]);

  const maxVal = Math.max(...vals, 1);
  const allZero = vals.every(v => v === 0);
  const xs = [60, 250, 450, 650, 760];
  const ys = vals.map(v => allZero ? 215 : Math.round(215 - (v / maxVal) * 165));

  let d = `M ${xs[0]},${ys[0]}`;
  for (let i = 1; i < xs.length; i++) {
    const mx = Math.round((xs[i - 1] + xs[i]) / 2);
    d += ` C ${mx},${ys[i - 1]} ${mx},${ys[i]} ${xs[i]},${ys[i]}`;
  }
  linePath.setAttribute("d", d);
  areaPath.setAttribute("d", `${d} L ${xs[xs.length - 1]},220 L ${xs[0]},220 Z`);

  const circles = svg.querySelectorAll("circle");
  ys.forEach((y, i) => {
    if (circles[i]) {
      circles[i].setAttribute("cx", String(xs[i]));
      circles[i].setAttribute("cy", String(y));
    }
  });

  if (w4Lbl) {
    const cur = vals[4];
    w4Lbl.textContent = `${isRu ? "ЭТА НЕДЕЛЯ" : "THIS WEEK"}: ${cur}`;
  }
}

function renderUserPrCards() {
  const prs = getUserPrs();
  const isRu = (currentApexLang === "ru");
  const map = [
    ["bench", "prBenchVal", "prBenchSub"],
    ["squat", "prSquatVal", "prSquatSub"],
    ["deadlift", "prDeadliftVal", "prDeadliftSub"]
  ];
  map.forEach(([key, valId, subId]) => {
    const vEl = document.getElementById(valId);
    const sEl = document.getElementById(subId);
    const val = prs[key];
    if (vEl) vEl.textContent = (typeof val === "number" && val > 0) ? String(val) : "—";
    if (sEl) {
      sEl.textContent = (typeof val === "number" && val > 0)
        ? (isRu ? "Личный рекорд • изменить ✏️" : "Personal record • edit ✏️")
        : (isRu ? "Нажмите, чтобы указать ✏️" : "Click to set ✏️");
    }
  });
}

function setClientDashboardPlan(planId) {
  const idNum = Number(planId);
  if (!idNum) return;
  selectedDashboardPlanId = idNum;
  try {
    localStorage.setItem("apex_active_plan_id", String(idNum));
  } catch {}
  renderDashboardWorkoutPlan();
  const isRu = (currentApexLang === "ru");
  showToast(isRu ? "Программа закреплена на главном экране!" : "Program pinned to your dashboard!", "success");
}

function renderDashboardWorkoutPlan() {
  const titleEl = document.getElementById("dashWorkoutTitle");
  const chipsEl = document.getElementById("dashWorkoutChips");
  const movContainer = document.getElementById("dashMovementsContainer");
  const fillEl = document.getElementById("dashCompletionFill");
  const pctEl = document.getElementById("dashCompletionPct");
  const startBtn = document.getElementById("dashStartWorkoutBtn");
  if (!titleEl || !movContainer) return;

  const isRu = (currentApexLang === "ru");
  titleEl.removeAttribute("data-i18n");

  const wp = (Array.isArray(workoutPlansCache) && workoutPlansCache.length > 0)
    ? (workoutPlansCache.find(p => Number(p.id) === Number(selectedDashboardPlanId)) || workoutPlansCache[0])
    : null;

  const todayDone = getCompletedWorkoutDates().includes(getTodayIsoLocal(0));
  if (fillEl) fillEl.style.width = todayDone ? "100%" : "0%";
  if (pctEl) pctEl.textContent = todayDone ? (isRu ? "100% (ВЫПОЛНЕНО)" : "100% (DONE)") : "0%";

  if (!wp) {
    titleEl.textContent = isRu ? "Программа не выбрана" : "No Plan Selected";
    if (chipsEl) {
      chipsEl.innerHTML = `<span class="workout-chip">📋 ${isRu ? "Выберите программу тренера или откройте каталог" : "Pick a coach plan or browse exercises"}</span>`;
    }
    movContainer.innerHTML = `
      <div style="color:var(--text-gray); font-size:0.86rem; padding:1rem 0;">
        ${isRu ? "Пока нет доступных программ тренировок. Вы можете открыть каталог упражнений и запустить любую тренировку." : "No trainer workout plans loaded yet. Open the exercise library to start training."}
      </div>
    `;
    if (startBtn) startBtn.dataset.planId = "";
    return;
  }

  selectedDashboardPlanId = Number(wp.id);
  const exList = Array.isArray(wp.exercises) ? wp.exercises : [];
  titleEl.textContent = wp.name || (isRu ? "План тренировки" : "Training Plan");
  if (startBtn) startBtn.dataset.planId = String(wp.id);

  if (chipsEl) {
    chipsEl.innerHTML = `
      <span class="workout-chip">🏋️ ${escapeHtml(wp.trainerName || (isRu ? "Тренер APEX" : "APEX Coach"))}</span>
      <span class="workout-chip">⚡ ${exList.length} ${isRu ? "упр." : "exercises"}</span>
      <span class="workout-chip">${todayDone ? (isRu ? "✅ Сегодня выполнено" : "✅ Done Today") : (isRu ? "⏱️ Готово к старту" : "⏱️ Ready")}</span>
    `;
  }

  if (exList.length === 0) {
    movContainer.innerHTML = `<div style="color:var(--text-gray); font-size:0.85rem; padding:0.75rem 0;">${isRu ? "В этой программе пока нет упражнений." : "No exercises attached to this plan yet."}</div>`;
    return;
  }

  movContainer.innerHTML = exList.map((ex, idx) => {
    const exId = Number(ex.exerciseId);
    return `
      <div class="movement-row-item" style="cursor:pointer;" onclick="openImmersiveWorkoutPlayerById(${exId})">
        <div>
          <div class="movement-name">${idx + 1}. ${escapeHtml(ex.exerciseName)}</div>
          <div class="movement-sub">${escapeHtml(wp.name)} • ▶ ${isRu ? "Запустить плеер" : "Start player"}</div>
        </div>
        <span class="movement-badge-reps">${Number(ex.sets)} × ${Number(ex.repetitions)} ${todayDone ? "✓" : ""}</span>
      </div>
    `;
  }).join("");
}

function startDashboardActiveWorkout() {
  const wp = (Array.isArray(workoutPlansCache) && workoutPlansCache.length > 0)
    ? (workoutPlansCache.find(p => Number(p.id) === Number(selectedDashboardPlanId)) || workoutPlansCache[0])
    : null;
  const firstExId = wp?.exercises?.[0]?.exerciseId || exercisesCache?.[0]?.id;
  if (firstExId) {
    openImmersiveWorkoutPlayerById(Number(firstExId));
  } else {
    navigateTo("exercises");
  }
}

// AUTH PROFILE SELF-UPDATE (PUT /api/auth/me)
// WORKOUT PLANS CONTROLLER (Shared by Client / Trainer / Admin)
async function loadWorkoutPlansCache() {
  if (!currentUser) return [];
  try {
    const list = await api("/api/workout-plans");
    workoutPlansCache = Array.isArray(list) ? list : [];
  } catch {
    workoutPlansCache = [];
  }
  return workoutPlansCache;
}

async function loadWorkoutPlansView() {
  if (trainersCache.length === 0) await loadCoaches();
  if (exercisesCache.length === 0) await loadExercises();
  await loadWorkoutPlansCache();

  const canCreate = currentUser && (currentUser.role === "Trainer" || currentUser.role === "Admin");
  const addBtn = document.getElementById("addPlanViewBtn");
  if (addBtn) addBtn.classList.toggle("hidden", !canCreate);

  const trFilter = document.getElementById("plansTrainerFilter");
  if (trFilter) {
    const prev = trFilter.value;
    const isRu = (currentApexLang === "ru");
    trFilter.innerHTML = `<option value="">${isRu ? 'Все тренеры' : 'All Trainers'}</option>` +
      trainersCache.map(t => `<option value="${Number(t.id)}">${escapeHtml(t.name)}</option>`).join("");
    if (prev) trFilter.value = prev;
  }

  renderWorkoutPlansList();
}

function renderWorkoutPlanItem(wp, viewMode) {
  const isRu = (currentApexLang === "ru");
  const wpId = Number(wp.id);
  const exList = Array.isArray(wp.exercises) ? wp.exercises : [];

  const canEditThis = !!currentUser && currentUser.role !== "User" && canManagePlan(wp);

  const isClientUser = currentUser && currentUser.role === "User";
  const isPinnedDash = isClientUser && Number(selectedDashboardPlanId) === wpId;

  if (viewMode === "compact") {
    return `
      <div class="compact-row">
        <div class="compact-row-main">
          <strong style="font-size:0.94rem; color:var(--neon-lime);">📋 ${escapeHtml(wp.name)}</strong>
          <span style="font-size:0.78rem; color:var(--text-gray);">🏋️ ${escapeHtml(wp.trainerName || '')}</span>
          <span class="badge" style="font-size:0.7rem;">${exList.length} ${isRu ? 'упр.' : 'ex.'}</span>
          <span style="font-size:0.76rem; color:var(--text-gray);">${escapeHtml((wp.description || '').slice(0, 60))}</span>
        </div>
        <div class="compact-row-actions">
          ${isClientUser ? `<button type="button" class="btn-mini ${isPinnedDash ? 'lime' : 'cyan'}" onclick="setClientDashboardPlan(${wpId})">📌 ${isPinnedDash ? (isRu ? 'Активна' : 'Active') : (isRu ? 'На главный' : 'Set Active')}</button>` : ''}
          ${(!currentUser || currentUser.role === "User") && exList[0] ? `<button type="button" class="btn-mini lime" onclick="openImmersiveWorkoutPlayerById(${Number(exList[0].exerciseId)})">▶ ${isRu ? 'Начать' : 'Start'}</button>` : ''}
          ${canEditThis ? `
            <button type="button" class="btn-mini cyan" onclick="openPlanAssignModal(${wpId})" title="${isRu ? 'Назначить клиентам' : 'Assign to clients'}">👥</button>
            <button type="button" class="btn-mini" onclick="openEditWorkoutPlanModal(${wpId})">✏️</button>
            <button type="button" class="btn-mini danger" onclick="handleDeleteWorkoutPlan(${wpId})">🗑️</button>
          ` : ''}
        </div>
      </div>
    `;
  }

  const exHtml = exList.map(ex => {
    const exId = Number(ex.exerciseId);
    return `
      <div class="plan-ex-pill" onclick="openExerciseVideoModal(${exId})">
        <span>▶ <strong>${escapeHtml(ex.exerciseName)}</strong></span>
        <span style="font-family:var(--font-mono); color:var(--neon-lime); font-size:0.75rem;">${Number(ex.sets)} × ${Number(ex.repetitions)}</span>
      </div>
    `;
  }).join("");

  return `
    <div class="booking-card status-Confirmed">
      <div>
        <div style="display:flex; justify-content:space-between; align-items:flex-start; gap:0.5rem;">
          <h3 style="font-size:1.18rem; color:#fff;">${escapeHtml(wp.name)}</h3>
          <span class="badge badge-Active">${exList.length} ${isRu ? 'УПР.' : 'EX.'}</span>
        </div>
        <div style="font-size:0.78rem; color:var(--neon-lime); margin-top:0.2rem;">🏋️ ${escapeHtml(wp.trainerName || '')}</div>
        <p style="font-size:0.8rem; color:var(--text-gray); margin:0.55rem 0 0.75rem 0; line-height:1.4;">${escapeHtml(wp.description)}</p>
        <div style="display:flex; flex-direction:column; gap:0.35rem;">${exHtml}</div>
      </div>
      ${(canEditThis || isClientUser) ? `
        <div style="display:flex; gap:0.45rem; flex-wrap:wrap; justify-content:flex-end; border-top:1px solid var(--border-carbon); padding-top:0.6rem;">
          ${isClientUser ? `<button type="button" class="btn-mini ${isPinnedDash ? 'lime' : 'cyan'}" onclick="setClientDashboardPlan(${wpId})">📌 ${isPinnedDash ? (isRu ? 'На главном экране' : 'Pinned Active') : (isRu ? 'На главный экран' : 'Set Active Plan')}</button>` : ''}
          ${isClientUser && exList[0] ? `<button type="button" class="btn-mini lime" onclick="openImmersiveWorkoutPlayerById(${Number(exList[0].exerciseId)})">▶ ${isRu ? 'Начать' : 'Start'}</button>` : ''}
          ${canEditThis ? `
            <button type="button" class="btn-mini cyan" onclick="openPlanAssignModal(${wpId})">👥 ${isRu ? 'Клиенты' : 'Clients'}</button>
            <button type="button" class="btn-mini" onclick="openEditWorkoutPlanModal(${wpId})">✏️ ${isRu ? 'Изменить' : 'Edit'}</button>
            <button type="button" class="btn-mini danger" onclick="handleDeleteWorkoutPlan(${wpId})">🗑️ ${isRu ? 'Удалить' : 'Delete'}</button>
          ` : ''}
        </div>
      ` : ''}
    </div>
  `;
}

function renderWorkoutPlansList() {
  const container = document.getElementById("workoutPlansContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const q = (document.getElementById("plansSearchInput")?.value || "").trim().toLowerCase();
  const trainerFilter = document.getElementById("plansTrainerFilter")?.value || "";
  const mode = getListViewMode("plans");

  const filtered = workoutPlansCache.filter(wp => {
    if (trainerFilter && String(wp.trainerId) !== String(trainerFilter)) return false;
    if (!q) return true;
    const exText = (wp.exercises || []).map(x => x.exerciseName).join(" ").toLowerCase();
    return `${wp.name} ${wp.description} ${wp.trainerName} ${exText}`.toLowerCase().includes(q);
  });

  if (filtered.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem; background:var(--bg-surface); border:1px dashed var(--border-carbon); border-radius:var(--radius-md);">${isRu ? 'Программы тренировок не найдены.' : 'No workout plans found.'}</div>`;
    return;
  }

  container.className = mode === "compact" ? "compact-list" : "cards-grid-responsive";
  container.innerHTML = filtered.map(wp => renderWorkoutPlanItem(wp, mode)).join("");
}

async function ensurePlanModalLookups() {
  if (trainersCache.length === 0) await loadCoaches();
  if (exercisesCache.length === 0) await loadExercises();
}

function populateWorkoutPlanTrainerSelect(selectedTrainerId = null) {
  const sel = document.getElementById("wpTrainerSelect");
  if (!sel) return;
  sel.innerHTML = trainersCache.map(t => `<option value="${Number(t.id)}">${escapeHtml(t.name)}</option>`).join("");
  const preferred = selectedTrainerId || getLinkedTrainerForCurrentUser()?.id;
  if (preferred) sel.value = String(preferred);
  sel.disabled = currentUser?.role === "Trainer";
}

function addWorkoutPlanExerciseRow(exerciseId = null, sets = 3, reps = 10) {
  const container = document.getElementById("wpExercisesRowsContainer");
  if (!container) return;
  const row = document.createElement("div");
  row.className = "wp-form-row";
  const options = exercisesCache.map(e => `<option value="${Number(e.id)}" ${Number(e.id) === Number(exerciseId) ? 'selected' : ''}>${escapeHtml(e.name)} (${escapeHtml(translateTerm(e.muscleGroup))})</option>`).join("");
  row.innerHTML = `
    <select class="filter-select wp-row-ex">${options}</select>
    <input type="number" class="auth-input wp-row-sets" min="1" max="100" value="${Number(sets || 3)}" style="padding:0.5rem;" required>
    <input type="number" class="auth-input wp-row-reps" min="1" max="1000" value="${Number(reps || 10)}" style="padding:0.5rem;" required>
    <button type="button" class="btn-mini danger" style="height:36px; justify-content:center;" onclick="this.parentElement.remove()">✕</button>
  `;
  container.appendChild(row);
}

async function openAddWorkoutPlanModal() {
  if (!currentUser || (currentUser.role !== "Trainer" && currentUser.role !== "Admin")) return;
  await ensurePlanModalLookups();
  const isRu = (currentApexLang === "ru");
  document.getElementById("editWpId").value = "";
  document.getElementById("wpNameInput").value = "";
  document.getElementById("wpDescInput").value = "";
  document.getElementById("wpModalTitle").textContent = isRu ? "СОЗДАТЬ ПРОГРАММУ ТРЕНИРОВОК" : "CREATE WORKOUT PLAN";
  populateWorkoutPlanTrainerSelect();
  document.getElementById("wpExercisesRowsContainer").innerHTML = "";
  addWorkoutPlanExerciseRow();
  openModal("workoutPlanModal");
}

async function openEditWorkoutPlanModal(id) {
  if (!currentUser || (currentUser.role !== "Trainer" && currentUser.role !== "Admin")) return;
  await ensurePlanModalLookups();
  const wp = workoutPlansCache.find(p => Number(p.id) === Number(id));
  if (!wp) return;
  const isRu = (currentApexLang === "ru");
  document.getElementById("editWpId").value = wp.id;
  document.getElementById("wpNameInput").value = wp.name || "";
  document.getElementById("wpDescInput").value = wp.description || "";
  document.getElementById("wpModalTitle").textContent = isRu ? "РЕДАКТИРОВАТЬ ПРОГРАММУ" : "EDIT WORKOUT PLAN";
  populateWorkoutPlanTrainerSelect(wp.trainerId);
  const trSel = document.getElementById("wpTrainerSelect");
  if (trSel) trSel.disabled = true;

  const rowsBox = document.getElementById("wpExercisesRowsContainer");
  rowsBox.innerHTML = "";
  (wp.exercises || []).forEach(ex => addWorkoutPlanExerciseRow(ex.exerciseId, ex.sets, ex.repetitions));
  if (!wp.exercises || wp.exercises.length === 0) addWorkoutPlanExerciseRow();
  openModal("workoutPlanModal");
}

async function handleSaveWorkoutPlan(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const editId = document.getElementById("editWpId").value;
  const name = document.getElementById("wpNameInput").value.trim();
  const description = document.getElementById("wpDescInput").value.trim();
  const trainerId = parseInt(document.getElementById("wpTrainerSelect").value, 10);

  const rows = document.querySelectorAll("#wpExercisesRowsContainer .wp-form-row");
  if (rows.length === 0) {
    showToast(isRu ? "Добавьте хотя бы одно упражнение в программу" : "Add at least one exercise", "error");
    return;
  }

  const exercises = [];
  const seenEx = new Set();
  for (const r of rows) {
    const exerciseId = parseInt(r.querySelector(".wp-row-ex").value, 10);
    const sets = parseInt(r.querySelector(".wp-row-sets").value, 10);
    const repetitions = parseInt(r.querySelector(".wp-row-reps").value, 10);
    if (seenEx.has(exerciseId)) {
      showToast(isRu ? "Нельзя добавить одно упражнение дважды в одну программу" : "Duplicate exercises are not allowed in one plan", "error");
      return;
    }
    seenEx.add(exerciseId);
    exercises.push({ exerciseId, sets, repetitions });
  }

  try {
    if (editId) {
      await api(`/api/workout-plans/${editId}`, "PUT", { name, description, exercises });
      showToast(isRu ? "Программа тренировок обновлена!" : "Workout plan updated!", "success");
    } else {
      await api("/api/workout-plans", "POST", { name, description, trainerId, exercises });
      showToast(isRu ? "Программа тренировок создана!" : "Workout plan created!", "success");
    }
    closeModal("workoutPlanModal");
    await loadWorkoutPlansCache();
    renderWorkoutPlansList();
    if (currentActiveView === "trainer") {
      const kpiEl = document.getElementById("trKpiPlans");
      if (kpiEl) kpiEl.textContent = filterPlansForCurrentTrainer(workoutPlansCache).length;
      renderTrainerPlans();
    }
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Ошибка сохранения программы" : "Failed to save workout plan"), "error");
  }
}

async function handleDeleteWorkoutPlan(id) {
  const isRu = (currentApexLang === "ru");
  if (!confirm(isRu ? "Удалить эту программу тренировок?" : "Delete this workout plan?")) return;
  try {
    await api(`/api/workout-plans/${id}`, "DELETE");
    showToast(isRu ? "Программа удалена" : "Workout plan deleted", "success");
    await loadWorkoutPlansCache();
    renderWorkoutPlansList();
    if (currentActiveView === "trainer") {
      const kpiEl = document.getElementById("trKpiPlans");
      if (kpiEl) kpiEl.textContent = filterPlansForCurrentTrainer(workoutPlansCache).length;
      renderTrainerPlans();
    }
    if (currentActiveView === "admin") await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось удалить программу" : "Failed to delete workout plan"), "error");
  }
}

// ==========================================================
// TRAINER CABINET CONTROLLER
// ==========================================================
function getLinkedTrainerForCurrentUser() {
  if (!currentUser || currentUser.role !== "Trainer") return null;
  return trainersCache.find(isOwnTrainerCard) || null;
}

function filterPlansForCurrentTrainer(plans) {
  const linked = getLinkedTrainerForCurrentUser();
  return linked ? (plans || []).filter(wp => Number(wp.trainerId) === Number(linked.id)) : [];
}

async function loadTrainerWorkspace() {
  if (!currentUser || currentUser.role !== "Trainer") return;
  await loadCoaches();
  if (exercisesCache.length === 0) await loadExercises();

  const [plansRes, allBookingsRes] = await Promise.allSettled([
    loadWorkoutPlansCache(),
    api("/api/bookings")
  ]);

  await loadTrainerBookings();

  const allMyBookings = (allBookingsRes.status === "fulfilled" && Array.isArray(allBookingsRes.value))
    ? allBookingsRes.value
    : trainerBookingsCache;
  const allPlans = plansRes.status === "fulfilled" && Array.isArray(plansRes.value)
    ? plansRes.value
    : workoutPlansCache;
  const myPlans = filterPlansForCurrentTrainer(allPlans);
  const todayIso = getTodayIsoLocal(0);

  document.getElementById("trKpiTotal").textContent = allMyBookings.length;
  document.getElementById("trKpiPending").textContent = allMyBookings.filter(b => b.status === "Pending").length;
  document.getElementById("trKpiToday").textContent = allMyBookings.filter(b => b.sessionDate === todayIso && b.status !== "Cancelled").length;
  document.getElementById("trKpiPlans").textContent = myPlans.length;
  const compEl = document.getElementById("trKpiCompleted");
  if (compEl) compEl.textContent = allMyBookings.filter(b => b.status === "Completed").length;

  populateTrainerOwnProfileForm();
  syncTrainerTabHighlight(trainerActiveTab);
  renderTrainerActiveTab();
}

function syncTrainerTabHighlight(tab) {
  document.querySelectorAll("#trainerTabsBar .workspace-tab-btn").forEach(b => {
    b.classList.toggle("active", b.dataset.tab === tab);
  });
  document.querySelectorAll(".trainer-tab-pane").forEach(p => {
    p.classList.toggle("hidden", p.id !== `trainerTab-${tab}`);
  });
  ["bookings", "plans", "clients", "media", "profile"].forEach(t => {
    document.getElementById(`nav-tr-${t}`)?.classList.toggle("active", t === tab);
    document.getElementById(`dock-tr-${t}`)?.classList.toggle("active", t === tab);
  });
}

function switchTrainerTab(tab, btnEl) {
  trainerActiveTab = tab;
  syncTrainerTabHighlight(tab);
  document.querySelectorAll(".trainer-tab-pane").forEach(p => p.classList.add("hidden"));
  document.getElementById(`trainerTab-${tab}`)?.classList.remove("hidden");
  renderTrainerActiveTab();
}

function switchTrainerTabByName(tab) {
  trainerActiveTab = tab;
  if (currentActiveView !== "trainer") {
    navigateTo("trainer");
    return;
  }
  const btn = document.querySelector(`#trainerTabsBar .workspace-tab-btn[data-tab="${tab}"]`);
  switchTrainerTab(tab, btn);
}

function renderTrainerActiveTab() {
  if (trainerActiveTab === "bookings") renderTrainerBookings();
  if (trainerActiveTab === "plans") renderTrainerPlans();
  if (trainerActiveTab === "media") renderTrainerMediaList();
  if (trainerActiveTab === "clients") loadTrainerClients();
  if (trainerActiveTab === "profile") populateTrainerOwnProfileForm();
}

function previewTrainerOwnPhoto(url) {
  const img = document.getElementById("trOwnPhotoPreview");
  if (!img) return;
  const safe = sanitizeUrl(url, "");
  if (safe) {
    img.src = safe;
    img.style.display = "block";
  } else {
    img.src = "";
    img.style.display = "none";
  }
}

function populateTrainerOwnProfileForm() {
  const me = getLinkedTrainerForCurrentUser();
  const specEl = document.getElementById("trOwnSpecInput");
  const expEl = document.getElementById("trOwnExpInput");
  const photoEl = document.getElementById("trOwnPhotoInput");
  const bioEl = document.getElementById("trOwnBioInput");
  const saveBtn = document.getElementById("trOwnProfileSaveBtn");
  if (!specEl || !expEl || !photoEl || !bioEl) return;

  if (!me) {
    if (saveBtn) saveBtn.disabled = true;
    previewTrainerOwnPhoto("");
    return;
  }
  if (saveBtn) saveBtn.disabled = false;
  specEl.value = me.specialization || "";
  expEl.value = me.experienceYears ?? 5;
  photoEl.value = me.imageUrl || "";
  bioEl.value = me.bio || "";
  previewTrainerOwnPhoto(me.imageUrl || "");
}

async function handleSaveTrainerOwnProfile(e) {
  e.preventDefault();
  if (!currentUser || currentUser.role !== "Trainer") return;
  const isRu = (currentApexLang === "ru");
  const specialization = document.getElementById("trOwnSpecInput")?.value.trim();
  const experienceYears = parseInt(document.getElementById("trOwnExpInput")?.value || "5", 10);
  const imageUrl = document.getElementById("trOwnPhotoInput")?.value.trim() || null;
  const bio = document.getElementById("trOwnBioInput")?.value.trim() || null;
  const btn = document.getElementById("trOwnProfileSaveBtn");

  if (!specialization) {
    showToast(isRu ? "Укажите специализацию." : "Specialization is required.", "error");
    return;
  }

  if (btn) btn.disabled = true;
  try {
    await api("/api/trainers/me", "PUT", { specialization, experienceYears, bio, imageUrl });
    await loadCoaches();
    populateTrainerOwnProfileForm();
    showToast(isRu ? "Профиль тренера обновлён!" : "Trainer profile updated!", "success");
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось обновить профиль тренера" : "Failed to update trainer profile"), "error");
  } finally {
    if (btn) btn.disabled = false;
  }
}

function setTrainerBookingFilter(kind, value, btnEl) {
  trainerBookingState[kind] = value;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  if (kind === "date") {
    const dInput = document.getElementById("trBookingDateInput");
    if (dInput) dInput.value = "";
  }
  loadTrainerBookings();
}

function onTrainerDateInputChange() {
  const val = document.getElementById("trBookingDateInput")?.value || "";
  if (val) {
    trainerBookingState.date = val;
    document.querySelectorAll("#trBookingDateChips .compact-chip").forEach(c => c.classList.remove("active"));
  } else {
    trainerBookingState.date = "all";
    document.querySelector('#trBookingDateChips .compact-chip[data-date="all"]')?.classList.add("active");
  }
  loadTrainerBookings();
}

async function loadTrainerBookings() {
  const params = new URLSearchParams();
  if (trainerBookingState.status !== "all") params.set("status", trainerBookingState.status);
  if (trainerBookingState.date !== "all") {
    const dVal = trainerBookingState.date === "today"
      ? getTodayIsoLocal(0)
      : trainerBookingState.date === "tomorrow"
        ? getTodayIsoLocal(1)
        : trainerBookingState.date;
    params.set("date", dVal);
  }
  const q = document.getElementById("trBookingSearch")?.value?.trim();
  if (q) params.set("search", q);

  try {
    const qs = params.toString();
    const list = await api(qs ? `/api/bookings?${qs}` : "/api/bookings");
    trainerBookingsCache = Array.isArray(list) ? list : [];
  } catch {
    trainerBookingsCache = [];
  }
  renderTrainerBookings();
}

function renderTrainerBookings() {
  renderBookingsList("trainerBookingsContainer", trainerBookingsCache, getListViewMode("trainerBookings"), "trainer");
}

function renderTrainerPlans() {
  const container = document.getElementById("trainerPlansContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const q = (document.getElementById("trPlanSearch")?.value || "").trim().toLowerCase();
  const mode = getListViewMode("trainerPlans");
  const myPlans = filterPlansForCurrentTrainer(workoutPlansCache);
  const filtered = myPlans.filter(wp => !q || `${wp.name} ${wp.description} ${wp.trainerName}`.toLowerCase().includes(q));

  if (filtered.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem; background:var(--bg-surface); border:1px dashed var(--border-carbon); border-radius:var(--radius-md);">${isRu ? 'У вас пока нет собственных программ тренировок.' : 'No workout plans found for your profile.'}</div>`;
    return;
  }

  container.className = mode === "compact" ? "compact-list" : "cards-grid-responsive";
  container.innerHTML = filtered.map(wp => renderWorkoutPlanItem(wp, mode)).join("");
}

function setTrainerMediaFilter(filter, btnEl) {
  trainerMediaFilter = filter;
  trainerMediaLimit = 40;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  renderTrainerMediaList();
}

function renderTrainerMediaList() {
  const container = document.getElementById("trainerMediaContainer");
  const pagEl = document.getElementById("trainerMediaPagination");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const q = (document.getElementById("trMediaSearch")?.value || "").trim().toLowerCase();
  const mode = getListViewMode("trainerMedia");

  const filtered = exercisesCache.filter(ex => {
    if (trainerMediaFilter === "no-video" && ex.videoUrl && ex.videoUrl.trim()) return false;
    if (trainerMediaFilter === "no-image" && ex.imageUrl && ex.imageUrl.trim()) return false;
    if (!q) return true;
    return `${ex.name} ${ex.muscleGroup}`.toLowerCase().includes(q);
  });

  if (filtered.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem;">${isRu ? 'Упражнения не найдены.' : 'No exercises found.'}</div>`;
    if (pagEl) pagEl.innerHTML = "";
    return;
  }

  const shown = filtered.slice(0, trainerMediaLimit);
  const fallbackImg = "https://images.unsplash.com/photo-1571019614242-c5c5dee9f50b?q=80&w=600&auto=format&fit=crop";
  if (mode === "compact") {
    container.className = "compact-list";
    container.innerHTML = shown.map(ex => {
      const exId = Number(ex.id);
      const hasImg = !!(ex.imageUrl && ex.imageUrl.trim());
      const hasVid = !!(ex.videoUrl && ex.videoUrl.trim());
      return `
        <div class="compact-row">
          <div class="compact-row-main">
            <strong>${escapeHtml(ex.name)}</strong>
            <span class="badge">${escapeHtml(translateTerm(ex.muscleGroup))}</span>
            <span class="badge" style="color:${hasImg ? 'var(--neon-lime)' : '#ff6b78'};">${hasImg ? (isRu ? '📷 Фото OK' : '📷 Photo OK') : (isRu ? 'Нет фото' : 'No Photo')}</span>
            <span class="badge" style="color:${hasVid ? 'var(--accent-cyan)' : 'var(--accent-gold)'};">${hasVid ? (isRu ? '▶ Видео OK' : '▶ Video OK') : (isRu ? 'Нет видео' : 'No Video')}</span>
          </div>
          <div class="compact-row-actions">
            <button type="button" class="btn-mini lime" onclick="openEditExerciseMediaModal(${exId})">📷 ${isRu ? 'Медиа' : 'Media'}</button>
          </div>
        </div>
      `;
    }).join("");
  } else {
    container.className = "cards-grid-responsive";
    container.innerHTML = shown.map(ex => {
      const exId = Number(ex.id);
      const safeImg = escapeHtml(sanitizeUrl(ex.imageUrl, fallbackImg));
      return `
        <div class="booking-card">
          <div style="display:flex; align-items:center; gap:0.75rem;">
            <img src="${safeImg}" alt="${escapeHtml(ex.name)}" style="width:54px; height:54px; border-radius:10px; object-fit:cover; border:1px solid var(--border-carbon);">
            <div style="min-width:0; flex:1;">
              <div style="font-weight:800; font-size:0.95rem; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">${escapeHtml(ex.name)}</div>
              <div style="font-size:0.74rem; color:var(--text-gray);">${escapeHtml(translateTerm(ex.muscleGroup))}</div>
            </div>
          </div>
          <div style="display:flex; gap:0.4rem; justify-content:space-between; align-items:center;">
            <span style="font-size:0.72rem; color:var(--text-gray);">${ex.videoUrl ? '▶ YouTube OK' : '⚠️ No Video'}</span>
            <button type="button" class="btn-mini lime" onclick="openEditExerciseMediaModal(${exId})">📷 ${isRu ? 'Изменить медиа' : 'Edit Media'}</button>
          </div>
        </div>
      `;
    }).join("");
  }

  if (pagEl) {
    const remaining = filtered.length - shown.length;
    pagEl.innerHTML = `
      <div style="font-size:0.78rem; color:var(--text-gray); margin-bottom:0.55rem;">
        ${isRu ? `Показано ${shown.length} из ${filtered.length}` : `Showing ${shown.length} of ${filtered.length}`}
      </div>
      ${remaining > 0 ? `<button type="button" class="btn btn-ghost btn-sm" onclick="trainerMediaLimit += 40; renderTrainerMediaList();">${isRu ? `Показать ещё (+${Math.min(40, remaining)})` : `Load more (+${Math.min(40, remaining)})`}</button>` : ""}
    `;
  }
}

// ==========================================================
// ADMIN CONTROL PANEL CONTROLLER
// ==========================================================
async function loadAdminWorkspace() {
  if (!currentUser || currentUser.role !== "Admin") return;
  const [sumRes, memRes, trRes, wpRes, usrRes, ciRes, invRes] = await Promise.allSettled([
    api("/api/analytics/summary"),
    api("/api/memberships?pageSize=500"),
    api("/api/trainers?includeArchived=true"),
    loadWorkoutPlansCache(),
    api("/api/users?pageSize=500"),
    api("/api/check-ins"),
    api("/api/users/invites")
  ]);

  if (memRes.status === "fulfilled" && Array.isArray(memRes.value)) adminMembershipsCache = memRes.value;
  if (trRes.status === "fulfilled" && Array.isArray(trRes.value)) {
    adminTrainerList = trRes.value;
    trainersCache = trRes.value.filter(t => !t.isArchived);
  }
  if (usrRes.status === "fulfilled" && Array.isArray(usrRes.value)) adminUsersCache = usrRes.value;
  if (ciRes.status === "fulfilled" && Array.isArray(ciRes.value)) adminCheckInsCache = ciRes.value;
  if (invRes.status === "fulfilled" && Array.isArray(invRes.value)) adminInvitesCache = invRes.value;

  const sum = sumRes.status === "fulfilled" ? sumRes.value : null;
  if (sum) {
    document.getElementById("admKpiMembers").textContent = sum.totalMembers ?? 0;
    document.getElementById("admKpiActiveMem").textContent = sum.activeMemberships ?? 0;
    document.getElementById("admKpiExpiredMem").textContent = sum.expiredMemberships ?? 0;
    document.getElementById("admKpiBookings").textContent = `${sum.totalBookings ?? 0} (${sum.pendingBookings ?? 0})`;
    document.getElementById("admKpiCheckIns").textContent = sum.todayCheckIns ?? 0;
    const revEl = document.getElementById("admKpiRevenue");
    if (revEl) revEl.textContent = formatMoney(sum.totalRevenue);
    const topEl = document.getElementById("admKpiTopTrainer");
    if (topEl) {
      topEl.textContent = sum.topTrainerName
        ? `${sum.topTrainerName}${sum.topTrainerBookingsCount ? ` (${sum.topTrainerBookingsCount})` : ""}`
        : "—";
    }
  }

  const trFilter = document.getElementById("admBookingTrainerFilter");
  if (trFilter) {
    const prev = trFilter.value;
    const isRu = (currentApexLang === "ru");
    trFilter.innerHTML = `<option value="">${isRu ? 'Все тренеры' : 'All Trainers'}</option>` +
      trainersCache.map(t => `<option value="${Number(t.id)}">${escapeHtml(t.name)}</option>`).join("");
    if (prev) trFilter.value = prev;
  }

  const ciUserSel = document.getElementById("admCheckInUserSelect");
  if (ciUserSel) {
    const clientUsers = adminUsersCache.filter(u => u.role === "User" && u.isRegistrationCompleted !== false);
    ciUserSel.innerHTML = clientUsers.length > 0
      ? `<option value="">—</option>` + clientUsers.map(u => `<option value="${Number(u.id)}">${escapeHtml(u.name)} (${escapeHtml(u.email)})</option>`).join("")
      : `<option value="">${currentApexLang === "ru" ? "Нет клиентов" : "No clients"}</option>`;
  }

  await Promise.all([loadAdminBookings(), loadAdminUserList(1)]);
  updateAdminUsersTabBadge();
  syncAdminTabHighlight(adminActiveTab);
  renderAdminActiveTab();
}

function updateAdminUsersTabBadge() {
  const badge = document.getElementById("admTabUsersBadge");
  if (!badge) return;
  const pendingCount = (adminUsersCache || []).filter(u => u.trainerApprovalStatus === "Pending").length;
  badge.textContent = pendingCount > 0 ? `(${pendingCount})` : "";
}

function syncAdminTabHighlight(tab) {
  document.querySelectorAll("#adminTabsBar .workspace-tab-btn").forEach(b => {
    b.classList.toggle("active", b.dataset.tab === tab);
  });
  document.querySelectorAll(".admin-tab-pane").forEach(p => {
    p.classList.toggle("hidden", p.id !== `adminTab-${tab}`);
  });
  ["bookings", "memberships", "trainers", "catalog", "users", "finance"].forEach(t => {
    document.getElementById(`nav-adm-${t}`)?.classList.toggle("active", t === tab);
    document.getElementById(`dock-adm-${t}`)?.classList.toggle("active", t === tab);
  });
}

function switchAdminTab(tab, btnEl) {
  adminActiveTab = tab;
  syncAdminTabHighlight(tab);
  document.querySelectorAll(".admin-tab-pane").forEach(p => p.classList.add("hidden"));
  document.getElementById(`adminTab-${tab}`)?.classList.remove("hidden");
  renderAdminActiveTab();
}

function switchAdminTabByName(tab) {
  adminActiveTab = tab;
  if (currentActiveView !== "admin") {
    navigateTo("admin");
    return;
  }
  const btn = document.querySelector(`#adminTabsBar .workspace-tab-btn[data-tab="${tab}"]`);
  switchAdminTab(tab, btn);
}

function renderAdminActiveTab() {
  if (adminActiveTab === "bookings") renderAdminBookings();
  if (adminActiveTab === "memberships") renderAdminMemberships();
  if (adminActiveTab === "trainers") renderAdminTrainers();
  if (adminActiveTab === "catalog") renderAdminCatalog();
  if (adminActiveTab === "finance") loadAdminFinance();
  if (adminActiveTab === "users") {
    renderAdminTrainerRequests();
    renderAdminUsers();
    renderAdminInvites();
    renderAdminCheckIns();
  }
}

function setAdminBookingFilter(kind, value, btnEl) {
  adminBookingState[kind] = value;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  if (kind === "date") {
    const dInput = document.getElementById("admBookingDateInput");
    if (dInput) dInput.value = "";
  }
  loadAdminBookings();
}

function onAdminDateInputChange() {
  const val = document.getElementById("admBookingDateInput")?.value || "";
  if (val) {
    adminBookingState.date = val;
    document.querySelectorAll("#admBookingDateChips .compact-chip").forEach(c => c.classList.remove("active"));
  } else {
    adminBookingState.date = "all";
    document.querySelector('#admBookingDateChips .compact-chip[data-date="all"]')?.classList.add("active");
  }
  loadAdminBookings();
}

async function loadAdminBookings() {
  const params = new URLSearchParams();
  const tid = document.getElementById("admBookingTrainerFilter")?.value;
  if (tid) params.set("trainerId", tid);
  if (adminBookingState.status !== "all") params.set("status", adminBookingState.status);
  if (adminBookingState.date !== "all") {
    const dVal = adminBookingState.date === "today"
      ? getTodayIsoLocal(0)
      : adminBookingState.date === "tomorrow"
        ? getTodayIsoLocal(1)
        : adminBookingState.date;
    params.set("date", dVal);
  }
  const q = document.getElementById("admBookingSearch")?.value?.trim();
  if (q) params.set("search", q);

  try {
    const list = await api(`/api/bookings?${params.toString()}`);
    adminBookingsCache = Array.isArray(list) ? list : [];
  } catch {
    adminBookingsCache = [];
  }
  renderAdminBookings();
}

function renderAdminBookings() {
  renderBookingsList("adminBookingsContainer", adminBookingsCache, getListViewMode("adminBookings"), "admin");
}

async function openAdminCreateBookingModal() {
  if (!currentUser || currentUser.role !== "Admin") return;
  const isRu = (currentApexLang === "ru");
  if (adminUsersCache.length === 0) {
    try { adminUsersCache = await api("/api/users") || []; } catch {}
  }
  if (trainersCache.length === 0) {
    await loadCoaches();
  }

  const uSel = document.getElementById("admCreateBookUserSelect");
  const tSel = document.getElementById("admCreateBookTrainerSelect");
  const dEl = document.getElementById("admCreateBookDateInput");
  const nEl = document.getElementById("admCreateBookNotesInput");

  if (uSel) {
    const clientUsers = adminUsersCache.filter(u => u.role === "User" && u.isRegistrationCompleted !== false);
    uSel.innerHTML = clientUsers.length > 0
      ? clientUsers.map(u => `<option value="${Number(u.id)}">${escapeHtml(u.name)} (${escapeHtml(u.email)})</option>`).join("")
      : `<option value="">${isRu ? "Нет клиентов" : "No clients"}</option>`;
  }
  if (tSel) {
    tSel.innerHTML = trainersCache.map(t => `<option value="${Number(t.id)}">${escapeHtml(t.name)} — ${escapeHtml(translateTerm(t.specialization))}</option>`).join("");
  }
  const todayIso = getTodayIsoLocal(0);
  if (dEl) {
    dEl.min = todayIso;
    dEl.value = todayIso;
  }
  if (nEl) nEl.value = "";

  await loadAdminBookingOccupiedSlots();
  openModal("adminCreateBookingModal");
}

async function handleAdminCreateBooking(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const userId = parseInt(document.getElementById("admCreateBookUserSelect")?.value || "0", 10);
  const trainerId = parseInt(document.getElementById("admCreateBookTrainerSelect")?.value || "0", 10);
  const sessionDate = document.getElementById("admCreateBookDateInput")?.value || "";
  const timeSlot = document.getElementById("admCreateBookTimeSelect")?.value || "";
  const sessionType = document.getElementById("admCreateBookTypeSelect")?.value || "1on1";
  const notes = document.getElementById("admCreateBookNotesInput")?.value?.trim() || null;
  const btn = document.getElementById("admCreateBookSubmitBtn");

  if (!userId || !trainerId || !sessionDate || !timeSlot) {
    showToast(isRu ? "Заполните клиента, тренера, дату и время" : "Select client, trainer, date and time", "error");
    return;
  }
  if (btn) btn.disabled = true;

  try {
    await api("/api/bookings", "POST", { userId, trainerId, sessionDate, timeSlot, sessionType, notes });
    showToast(isRu ? "Запись для клиента создана с ресепшена!" : "Client booking created from reception!", "success");
    closeModal("adminCreateBookingModal");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось создать запись" : "Failed to create booking"), "error");
    await loadAdminBookingOccupiedSlots();
  } finally {
    if (btn) btn.disabled = false;
  }
}

// ADMIN MEMBERSHIPS
function setAdminMemFilter(status, btnEl) {
  adminMemStatusFilter = status;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  renderAdminMemberships();
}

function renderAdminMemberships() {
  const container = document.getElementById("adminMembershipsContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const q = (document.getElementById("admMemSearch")?.value || "").trim().toLowerCase();
  const mode = getListViewMode("adminMemberships");

  const filtered = adminMembershipsCache.filter(m => {
    if (adminMemStatusFilter !== "all" && m.status !== adminMemStatusFilter) return false;
    if (!q) return true;
    return `${m.userName || ""} ${m.userEmail || ""} ${m.type || ""}`.toLowerCase().includes(q);
  });

  if (filtered.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem;">${isRu ? 'Абонементы не найдены.' : 'No memberships found.'}</div>`;
    return;
  }

  const locale = isRu ? "ru-RU" : "en-US";
  if (mode === "compact") {
    container.className = "compact-list";
    container.innerHTML = filtered.map(m => {
      const mId = Number(m.id);
      const endStr = new Date(m.endDate).toLocaleDateString(locale);
      const canFreeze = m.status === "Active" && (m.freezeCount || 0) < 1;
      const isFrozen = m.status === "Frozen";
      return `
        <div class="compact-row">
          <div class="compact-row-main">
            <strong>${escapeHtml(m.userName || ('User #' + m.userId))}</strong>
            <span style="font-size:0.75rem; color:var(--text-gray);">${escapeHtml(m.userEmail)}</span>
            <span class="badge badge-${escapeHtml(m.status)}">${escapeHtml(m.status)}</span>
            <span style="font-family:var(--font-mono); font-size:0.76rem; color:var(--neon-lime);">${escapeHtml(m.type)}</span>
            <span style="font-size:0.74rem; color:var(--text-gray);">→ ${endStr}</span>
          </div>
          <div class="compact-row-actions">
            ${m.status !== "Cancelled" ? `<button type="button" class="btn-mini" onclick="openAdminEditMembershipModal(${mId})">✏️</button>` : ""}
            ${isFrozen ? `<button type="button" class="btn-mini cyan" onclick="adminToggleFreezeMembership(${mId}, true)">☀️</button>` : ''}
            ${canFreeze ? `<button type="button" class="btn-mini cyan" onclick="adminToggleFreezeMembership(${mId}, false)">❄️</button>` : ''}
            ${m.status === "Active" || m.status === "Frozen" ? `<button type="button" class="btn-mini danger" onclick="adminDeleteMembership(${mId})">✕ ${isRu ? "Отменить" : "Cancel"}</button>` : ""}
          </div>
        </div>
      `;
    }).join("");
    return;
  }

  container.className = "cards-grid-responsive";
  container.innerHTML = filtered.map(m => {
    const mId = Number(m.id);
    const startStr = new Date(m.startDate).toLocaleDateString(locale);
    const endStr = new Date(m.endDate).toLocaleDateString(locale);
    const canFreeze = m.status === "Active" && (m.freezeCount || 0) < 1;
    const isFrozen = m.status === "Frozen";
    return `
      <div class="booking-card status-${m.status === 'Active' ? 'Confirmed' : m.status === 'Frozen' ? 'Completed' : m.status === 'Expired' ? 'Pending' : 'Cancelled'}">
        <div style="display:flex; justify-content:space-between; align-items:flex-start; gap:0.5rem;">
          <div>
            <div style="font-weight:800; font-size:0.96rem;">${escapeHtml(m.userName || ('User #' + m.userId))}</div>
            <div style="font-size:0.74rem; color:var(--text-gray);">${escapeHtml(m.userEmail)}</div>
          </div>
          <span class="badge badge-${escapeHtml(m.status)}">${escapeHtml(m.status)}</span>
        </div>
        <div class="booking-datetime-banner">
          <span style="color:var(--neon-lime);">${escapeHtml(m.type)}</span>
          <span style="font-size:0.74rem; color:var(--text-gray);">${startStr} — ${endStr}</span>
        </div>
        <div style="display:flex; justify-content:space-between; align-items:center; gap:0.5rem;">
          <span style="font-size:0.72rem; color:var(--text-gray);">${isRu ? 'Заморозок:' : 'Freezes:'} ${Number(m.freezeCount || 0)}/1</span>
          <div style="display:flex; gap:0.35rem;">
            ${m.status !== 'Cancelled' ? `<button type="button" class="btn-mini" onclick="openAdminEditMembershipModal(${mId})">✏️ ${isRu ? 'Изм.' : 'Edit'}</button>` : ''}
            ${isFrozen ? `<button type="button" class="btn-mini cyan" onclick="adminToggleFreezeMembership(${mId}, true)">☀️</button>` : ''}
            ${canFreeze ? `<button type="button" class="btn-mini cyan" onclick="adminToggleFreezeMembership(${mId}, false)">❄️</button>` : ''}
            ${m.status === "Active" || m.status === "Frozen" ? `<button type="button" class="btn-mini danger" onclick="adminDeleteMembership(${mId})">✕ ${isRu ? "Отменить" : "Cancel"}</button>` : ""}
          </div>
        </div>
      </div>
    `;
  }).join("");
}

function openAdminEditMembershipModal(id) {
  const m = adminMembershipsCache.find(x => Number(x.id) === Number(id));
  if (!m) return;
  document.getElementById("admEditMemId").value = m.id;
  document.getElementById("admEditMemClientInfo").textContent = `${m.userName || ''} (${m.userEmail || ''})`;
  document.getElementById("admEditMemType").value = m.type;
  document.getElementById("admEditMemStatus").value = m.status;
  document.getElementById("admEditMemStart").value = new Date(m.startDate).toISOString().split("T")[0];
  document.getElementById("admEditMemEnd").value = new Date(m.endDate).toISOString().split("T")[0];
  openModal("adminEditMembershipModal");
}

async function handleAdminUpdateMembership(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const id = document.getElementById("admEditMemId").value;
  const type = document.getElementById("admEditMemType").value;
  const status = document.getElementById("admEditMemStatus").value;
  const startDate = document.getElementById("admEditMemStart").value;
  const endDate = document.getElementById("admEditMemEnd").value;

  try {
    await api(`/api/memberships/${id}`, "PUT", { type, status, startDate, endDate });
    showToast(isRu ? "Абонемент обновлён!" : "Membership updated!", "success");
    closeModal("adminEditMembershipModal");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Ошибка обновления абонемента" : "Update failed"), "error");
  }
}

async function adminToggleFreezeMembership(id, isFrozen) {
  const isRu = (currentApexLang === "ru");
  try {
    await api(`/api/memberships/${id}/${isFrozen ? "unfreeze" : "freeze"}`, "POST");
    showToast(isRu ? (isFrozen ? "Абонемент разморожен" : "Абонемент заморожен") : (isFrozen ? "Unfrozen" : "Frozen"), "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Ошибка заморозки" : "Freeze toggle failed"), "error");
  }
}

async function adminDeleteMembership(id) {
  const isRu = (currentApexLang === "ru");
  if (!confirm(isRu ? "Отменить абонемент? Неиспользованная часть вернётся на кошелёк клиента." : "Cancel this membership? The unused part is refunded to the client's wallet.")) return;
  try {
    const res = await api(`/api/memberships/${id}`, "DELETE");
    showToast(res?.message || (isRu ? "Абонемент отменён" : "Membership cancelled"), "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message, "error");
  }
}

async function openAdminGrantMembershipModal() {
  if (adminUsersCache.length === 0) {
    try { adminUsersCache = await api("/api/users") || []; } catch {}
  }
  const sel = document.getElementById("admGrantMemUserSelect");
  if (sel) {
    const clientUsers = adminUsersCache.filter(u => u.role === "User" && u.isRegistrationCompleted !== false);
    sel.innerHTML = clientUsers.length > 0
      ? clientUsers.map(u => `<option value="${Number(u.id)}">${escapeHtml(u.name)} — ${escapeHtml(formatMoney(u.balance))} (${escapeHtml(u.email)})</option>`).join("")
      : `<option value="">${currentApexLang === "ru" ? "Нет доступных клиентов" : "No clients available"}</option>`;
  }
  openModal("adminGrantMembershipModal");
}

async function handleAdminGrantMembership(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const userId = parseInt(document.getElementById("admGrantMemUserSelect").value, 10);
  const type = document.getElementById("admGrantMemType").value;
  const payAtReception = (document.getElementById("admGrantPayMode")?.value === "reception");
  try {
    await api("/api/memberships", "POST", { userId, type, payAtReception });
    showToast(isRu ? "Абонемент успешно оформлен клиенту!" : "Membership granted!", "success");
    closeModal("adminGrantMembershipModal");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось выдать абонемент" : "Failed to grant membership"), "error");
  }
}

// ADMIN TRAINERS
function trainerArchiveButton(coach) {
  const isRu = (currentApexLang === "ru");
  return coach.isArchived
    ? `<button type="button" class="btn-mini lime" onclick="handleRestoreTrainer(${Number(coach.id)})">↩ ${isRu ? "Восстановить" : "Restore"}</button>`
    : `<button type="button" class="btn-mini danger" onclick="handleDeleteTrainer(${Number(coach.id)})">🗄️ ${isRu ? "В архив" : "Archive"}</button>`;
}

function renderAdminTrainers() {
  const container = document.getElementById("adminTrainersContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const q = (document.getElementById("admTrainerSearch")?.value || "").trim().toLowerCase();
  const mode = getListViewMode("adminTrainers");
  const filtered = adminTrainerList.filter(t => !q || `${t.name} ${t.specialization} ${t.bio || ""}`.toLowerCase().includes(q));

  if (filtered.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem;">${isRu ? 'Тренеры не найдены.' : 'No coaches found.'}</div>`;
    return;
  }

  const fallbackCoachPhoto = "https://images.unsplash.com/photo-1583454110551-21f2fa2afe61?q=80&w=600&auto=format&fit=crop";
  if (mode === "compact") {
    container.className = "compact-list";
    container.innerHTML = filtered.map(c => {
      const cId = Number(c.id);
      const safePhoto = escapeHtml(sanitizeUrl(getCoachPhoto(c), fallbackCoachPhoto));
      const linkBadge = c.userId
        ? `<span class="badge badge-Active" style="font-size:0.66rem;">🔗 ${isRu ? 'Аккаунт привязан' : 'Linked'}</span>`
        : `<span class="badge" style="font-size:0.66rem; color:var(--accent-gold);">⚠️ ${isRu ? 'Без входа' : 'No login'}</span>`;
      return `
        <div class="compact-row">
          <div class="compact-row-main">
            <img src="${safePhoto}" alt="${escapeHtml(c.name)}" style="width:38px; height:38px; border-radius:50%; object-fit:cover;">
            <div>
              <strong>${escapeHtml(c.name)}</strong> ${linkBadge}
              <div style="font-size:0.74rem; color:var(--text-gray);">${escapeHtml(c.specialization)} • ${Number(c.experienceYears || 0)} ${isRu ? 'лет' : 'yrs'}</div>
            </div>
          </div>
          <div class="compact-row-actions">
            <button type="button" class="btn-mini" onclick="openEditTrainerModal(${cId})">✏️ ${isRu ? 'Изменить' : 'Edit'}</button>
            ${trainerArchiveButton(c)}
          </div>
        </div>
      `;
    }).join("");
    return;
  }

  container.className = "cards-grid-responsive";
  container.innerHTML = filtered.map(c => {
    const cId = Number(c.id);
    const safePhoto = escapeHtml(sanitizeUrl(getCoachPhoto(c), fallbackCoachPhoto));
    const linkBadge = c.userId
      ? `<span class="badge badge-Active" style="font-size:0.66rem;">🔗 ${isRu ? 'Аккаунт привязан' : 'Account Linked'}</span>`
      : `<span class="badge" style="font-size:0.66rem; color:var(--accent-gold);">⚠️ ${isRu ? 'Без входа' : 'No Login'}</span>`;
    return `
      <div class="booking-card status-Confirmed">
        <div style="display:flex; gap:0.85rem; align-items:center;">
          <img src="${safePhoto}" alt="${escapeHtml(c.name)}" style="width:56px; height:56px; border-radius:12px; object-fit:cover; border:1px solid var(--border-carbon);">
          <div style="min-width:0; flex:1;">
            <div style="display:flex; justify-content:space-between; align-items:center; gap:0.4rem; flex-wrap:wrap;">
              <div style="font-weight:800; font-size:1rem;">${escapeHtml(c.name)}</div>
              ${linkBadge}
            </div>
            <div style="font-size:0.76rem; color:var(--neon-lime);">${escapeHtml(c.specialization)}</div>
            <div style="font-size:0.72rem; color:var(--text-gray);">⏳ ${Number(c.experienceYears || 0)} ${isRu ? 'лет стажа' : 'yrs exp'} • ${Number(c.completedSessions || 0)} ${isRu ? 'проведено' : 'completed'}${c.isArchived ? ` • 🗄️ ${isRu ? 'В АРХИВЕ' : 'ARCHIVED'}` : ''}</div>
          </div>
        </div>
        ${c.bio ? `<p style="font-size:0.78rem; color:var(--text-gray); line-height:1.4;">${escapeHtml(c.bio)}</p>` : ''}
        <div style="display:flex; gap:0.45rem; justify-content:flex-end; border-top:1px solid var(--border-carbon); padding-top:0.55rem;">
          <button type="button" class="btn-mini" onclick="openEditTrainerModal(${cId})">✏️ ${isRu ? 'Изменить' : 'Edit'}</button>
          ${trainerArchiveButton(c)}
        </div>
      </div>
    `;
  }).join("");
}

// ADMIN CATALOG (EXERCISES + PLANS)
function setAdminCatalogSub(sub, btnEl) {
  adminCatalogSub = sub;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  const muscleFilter = document.getElementById("admCatalogMuscleFilter");
  adminCatalogLimit = 40;
  if (muscleFilter) muscleFilter.classList.toggle("hidden", sub !== "exercises");
  const addBtn = document.getElementById("admCatalogAddBtn");
  const isRu = (currentApexLang === "ru");
  if (addBtn) {
    addBtn.textContent = sub === "exercises"
      ? (isRu ? "+ ДОБАВИТЬ УПРАЖНЕНИЕ" : "+ ADD EXERCISE")
      : (isRu ? "+ СОЗДАТЬ ПРОГРАММУ" : "+ CREATE PLAN");
  }
  renderAdminCatalog();
}

function handleAdminCatalogAdd() {
  if (adminCatalogSub === "plans") openAddWorkoutPlanModal();
  else openAddExerciseModal();
}

function renderAdminCatalog() {
  const container = document.getElementById("adminCatalogContainer");
  const pagEl = document.getElementById("adminCatalogPagination");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const q = (document.getElementById("admCatalogSearch")?.value || "").trim().toLowerCase();
  const mode = getListViewMode("adminCatalog");

  if (adminCatalogSub === "plans") {
    if (pagEl) pagEl.innerHTML = "";
    const filteredPlans = workoutPlansCache.filter(wp => !q || `${wp.name} ${wp.description} ${wp.trainerName}`.toLowerCase().includes(q));
    if (filteredPlans.length === 0) {
      container.className = "compact-list";
      container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem;">${isRu ? 'Программы не найдены.' : 'No plans found.'}</div>`;
      return;
    }
    container.className = mode === "compact" ? "compact-list" : "cards-grid-responsive";
    container.innerHTML = filteredPlans.map(wp => renderWorkoutPlanItem(wp, mode)).join("");
    return;
  }

  const muscle = (document.getElementById("admCatalogMuscleFilter")?.value || "").toLowerCase();
  const filteredEx = exercisesCache.filter(ex => {
    if (muscle && (ex.muscleGroup || "").toLowerCase() !== muscle) return false;
    if (!q) return true;
    return `${ex.name} ${ex.description} ${ex.muscleGroup}`.toLowerCase().includes(q);
  });

  if (filteredEx.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem;">${isRu ? 'Упражнения не найдены.' : 'No exercises found.'}</div>`;
    if (pagEl) pagEl.innerHTML = "";
    return;
  }

  const shownEx = filteredEx.slice(0, adminCatalogLimit);
  const fallbackImg = "https://images.unsplash.com/photo-1571019614242-c5c5dee9f50b?q=80&w=600&auto=format&fit=crop";
  if (mode === "compact") {
    container.className = "compact-list";
    container.innerHTML = shownEx.map(ex => {
      const exId = Number(ex.id);
      return `
        <div class="compact-row">
          <div class="compact-row-main">
            <strong>${escapeHtml(ex.name)}</strong>
            <span class="badge">${escapeHtml(translateTerm(ex.muscleGroup))}</span>
            <span style="font-size:0.74rem; color:var(--text-gray);">${escapeHtml(translateTerm(ex.equipment))}</span>
          </div>
          <div class="compact-row-actions">
            <button type="button" class="btn-mini lime" onclick="openEditExerciseMediaModal(${exId})">📷</button>
            <button type="button" class="btn-mini" onclick="openEditExerciseModal(${exId})">✏️</button>
            <button type="button" class="btn-mini danger" onclick="handleDeleteExercise(${exId})">🗑️</button>
          </div>
        </div>
      `;
    }).join("");
  } else {
    container.className = "cards-grid-responsive";
    container.innerHTML = shownEx.map(ex => {
      const exId = Number(ex.id);
      const safeImg = escapeHtml(sanitizeUrl(ex.imageUrl, fallbackImg));
      return `
        <div class="booking-card">
          <div style="display:flex; gap:0.75rem; align-items:center;">
            <img src="${safeImg}" alt="${escapeHtml(ex.name)}" style="width:52px; height:52px; border-radius:10px; object-fit:cover; border:1px solid var(--border-carbon);">
            <div style="min-width:0; flex:1;">
              <div style="font-weight:800; font-size:0.95rem; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">${escapeHtml(ex.name)}</div>
              <div style="font-size:0.74rem; color:var(--neon-lime);">${escapeHtml(translateTerm(ex.muscleGroup))} • ${escapeHtml(translateTerm(ex.equipment))}</div>
            </div>
          </div>
          <div style="display:flex; gap:0.4rem; justify-content:flex-end; border-top:1px solid var(--border-carbon); padding-top:0.5rem;">
            <button type="button" class="btn-mini lime" onclick="openEditExerciseMediaModal(${exId})">📷 ${isRu ? 'Медиа' : 'Media'}</button>
            <button type="button" class="btn-mini" onclick="openEditExerciseModal(${exId})">✏️</button>
            <button type="button" class="btn-mini danger" onclick="handleDeleteExercise(${exId})">🗑️</button>
          </div>
        </div>
      `;
    }).join("");
  }

  if (pagEl) {
    const remaining = filteredEx.length - shownEx.length;
    pagEl.innerHTML = `
      <div style="font-size:0.78rem; color:var(--text-gray); margin-bottom:0.55rem;">
        ${isRu ? `Показано ${shownEx.length} из ${filteredEx.length}` : `Showing ${shownEx.length} of ${filteredEx.length}`}
      </div>
      ${remaining > 0 ? `<button type="button" class="btn btn-ghost btn-sm" onclick="adminCatalogLimit += 40; renderAdminCatalog();">${isRu ? `Показать ещё (+${Math.min(40, remaining)})` : `Load more (+${Math.min(40, remaining)})`}</button>` : ""}
    `;
  }
}

// ADMIN USERS & CHECK-INS (СКУД)
function userModerationButtons(user) {
  const isRu = (currentApexLang === "ru");
  const id = Number(user.id);
  return `
    <button type="button" class="btn-mini ${user.isBlocked ? "lime" : ""}" onclick="adminSetBlocked(${id}, ${!user.isBlocked})">${user.isBlocked ? (isRu ? "🔓 Разблокировать" : "🔓 Unblock") : (isRu ? "🔒 Блок" : "🔒 Block")}</button>
    <button type="button" class="btn-mini danger" onclick="adminDeleteUser(${id})" aria-label="${isRu ? "Удалить аккаунт" : "Delete account"}" title="${isRu ? "Удалить аккаунт" : "Delete account"}">🗑️</button>`;
}

function renderAdminUsers() {
  const container = document.getElementById("adminUsersContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const mode = getListViewMode("adminUsers");
  const filtered = adminUserList.items;
  const more = document.getElementById("adminUsersPagination");
  if (more) {
    const rest = adminUserList.total - filtered.length;
    more.innerHTML = rest > 0
      ? `<button type="button" class="btn btn-ghost btn-sm" onclick="loadAdminUserList(${adminUserList.page + 1})">${isRu ? `Показать ещё (осталось ${rest})` : `Load more (${rest} left)`}</button>`
      : "";
  }

  if (filtered.length === 0) {
    container.className = "compact-list";
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:2rem;">${isRu ? 'Пользователи не найдены.' : 'No users found.'}</div>`;
    return;
  }

  if (mode === "compact") {
    container.className = "compact-list";
    container.innerHTML = filtered.map(u => {
      const uId = Number(u.id);
      const isSelfAdmin = !!(currentUser && Number(u.id) === Number(currentUser.id));
      const isClientUser = u.role === "User";
      const topUpBtn = isClientUser
        ? `<button type="button" class="btn-mini cyan" onclick="openAdminTopUpUserModal(${uId})">💳 +${isRu ? 'Баланс' : 'TopUp'}</button>`
        : "";
      const roleControls = isSelfAdmin
        ? `<span class="badge badge-Active">🛡️ ${isRu ? 'Вы (Текущий админ)' : 'You (Current Admin)'}</span>`
        : `
            ${topUpBtn}
            ${userModerationButtons(u)}
            <select id="userRoleSelect-${uId}" class="filter-select" style="padding:0.25rem 0.5rem; font-size:0.74rem; width:auto;">
              <option value="User" ${u.role === "User" ? "selected" : ""}>User</option>
              <option value="Trainer" ${u.role === "Trainer" ? "selected" : ""}>Trainer</option>
              <option value="Admin" ${u.role === "Admin" ? "selected" : ""}>Admin</option>
            </select>
            <button type="button" class="btn-mini lime" onclick="adminUpdateUserRole(${uId})">${isRu ? 'Роль ✓' : 'Save ✓'}</button>
          `;
      const metaBadge = isClientUser
        ? `<span style="font-family:var(--font-mono); font-size:0.76rem; color:var(--neon-lime);">${escapeHtml(formatMoney(u.balance))}</span>
           ${u.activeMembershipType ? `<span class="badge badge-Active">${escapeHtml(u.activeMembershipType)}</span>` : ''}`
        : `<span style="font-size:0.74rem; color:var(--text-gray);">${u.role === 'Admin' ? (isRu ? 'Служебный доступ администратора' : 'Admin staff access') : (isRu ? 'Штатный тренер клуба' : 'Club coaching staff')}</span>`;
      return `
        <div class="compact-row">
          <div class="compact-row-main">
            <div class="client-mini-avatar" style="width:30px; height:30px; font-size:0.8rem;">${escapeHtml((u.name || "U").charAt(0).toUpperCase())}</div>
            <strong>${escapeHtml(u.name)}</strong>
            <span style="font-size:0.75rem; color:var(--text-gray);">${escapeHtml(u.email)}</span>
            ${u.phoneNumber ? `<span style="font-size:0.73rem; font-family:var(--font-mono); color:var(--accent-cyan);">📱 ${escapeHtml(u.phoneNumber)}</span>` : ""}
            <span class="badge badge-${escapeHtml(u.role)}">${escapeHtml(u.role)}</span>
            ${u.isBlocked ? `<span class="badge badge-Denied">${isRu ? "ЗАБЛОКИРОВАН" : "BLOCKED"}</span>` : ""}
            ${u.isRegistrationCompleted === false ? `<span class="badge" style="color:var(--accent-gold); border-color:rgba(245,176,65,0.4);">⏳ ${isRu ? 'Ожидает код' : 'Pending'}</span>` : ""}
            ${metaBadge}
          </div>
          <div class="compact-row-actions">
            ${roleControls}
          </div>
        </div>
      `;
    }).join("");
    return;
  }

  container.className = "cards-grid-responsive";
  container.innerHTML = filtered.map(u => {
    const uId = Number(u.id);
    const isSelfAdmin = !!(currentUser && Number(u.id) === Number(currentUser.id));
    const isClientUser = u.role === "User";
    const phoneStr = u.phoneNumber ? ` • 📱 ${escapeHtml(u.phoneNumber)}` : "";
    const bannerHtml = isClientUser
      ? `<div class="booking-datetime-banner">
           <span style="color:var(--neon-lime);">💳 ${escapeHtml(formatMoney(u.balance))}</span>
           <span style="font-size:0.74rem; color:var(--text-gray);">${u.activeMembershipType ? `${escapeHtml(u.activeMembershipType)} (${escapeHtml(u.activeMembershipStatus)})` : (isRu ? 'Нет абонемента' : 'No pass')} • 📅 ${Number(u.bookingsCount || 0)}</span>
         </div>`
      : `<div class="booking-datetime-banner">
           <span style="color:var(--accent-cyan);">${u.role === 'Admin' ? `🛡️ ${isRu ? 'Служебный доступ администратора' : 'Admin staff access'}` : `🏋️ ${isRu ? 'Штатный тренер клуба' : 'Club coaching staff'}`}</span>
         </div>`;
    const topUpBtn = isClientUser
      ? `<button type="button" class="btn-mini cyan" onclick="openAdminTopUpUserModal(${uId})">💳 +${isRu ? 'Баланс' : 'TopUp'}</button>`
      : "";
    const footerHtml = isSelfAdmin
      ? `<div style="display:flex; justify-content:flex-end; border-top:1px solid var(--border-carbon); padding-top:0.55rem;">
           <span class="badge badge-Active">🛡️ ${isRu ? 'Вы (Текущий админ)' : 'You (Current Admin)'}</span>
         </div>`
      : `<div style="display:flex; gap:0.4rem; flex-wrap:wrap; align-items:center; justify-content:space-between; border-top:1px solid var(--border-carbon); padding-top:0.55rem;">
           ${topUpBtn}
           ${userModerationButtons(u)}
           <div style="display:flex; gap:0.35rem; align-items:center; margin-left:auto;">
             <select id="userRoleSelect-${uId}" class="filter-select" style="padding:0.3rem 0.6rem; font-size:0.78rem; max-width:120px;">
               <option value="User" ${u.role === "User" ? "selected" : ""}>User</option>
               <option value="Trainer" ${u.role === "Trainer" ? "selected" : ""}>Trainer</option>
               <option value="Admin" ${u.role === "Admin" ? "selected" : ""}>Admin</option>
             </select>
             <button type="button" class="btn-mini lime" onclick="adminUpdateUserRole(${uId})">${isRu ? 'Сохранить' : 'Save'}</button>
           </div>
         </div>`;
    return `
      <div class="booking-card status-${u.role === 'Admin' ? 'Confirmed' : u.role === 'Trainer' ? 'Completed' : 'Pending'}">
        <div style="display:flex; justify-content:space-between; align-items:flex-start; gap:0.5rem;">
          <div style="display:flex; gap:0.65rem; align-items:center; min-width:0;">
            <div class="client-mini-avatar" style="flex-shrink:0;">${escapeHtml((u.name || "U").charAt(0).toUpperCase())}</div>
            <div style="min-width:0;">
              <div style="font-weight:800; font-size:0.96rem;">${escapeHtml(u.name)}</div>
              <div style="font-size:0.74rem; color:var(--text-gray); overflow-wrap:anywhere;">${escapeHtml(u.email)}${phoneStr}</div>
            </div>
          </div>
          <div style="display:flex; flex-direction:column; align-items:flex-end; gap:0.28rem; flex-shrink:0;">
            <span class="badge badge-${escapeHtml(u.role)}">${escapeHtml(u.role)}</span>
            ${u.isBlocked ? `<span class="badge badge-Denied">${isRu ? "ЗАБЛОКИРОВАН" : "BLOCKED"}</span>` : ""}
            ${u.isRegistrationCompleted === false ? `<span class="badge" style="color:var(--accent-gold); border-color:rgba(245,176,65,0.4);">⏳ ${isRu ? 'Ожидает код' : 'Pending'}</span>` : ""}
          </div>
        </div>
        ${bannerHtml}
        ${footerHtml}
      </div>
    `;
  }).join("");
}

function renderAdminTrainerRequests() {
  const section = document.getElementById("adminTrainerRequestsSection");
  const container = document.getElementById("adminTrainerRequestsContainer");
  if (!section || !container) return;
  const isRu = (currentApexLang === "ru");
  const pending = (adminUsersCache || []).filter(u => u.trainerApprovalStatus === "Pending" && u.role !== "Trainer");

  if (pending.length === 0) {
    section.classList.add("hidden");
    container.innerHTML = "";
    return;
  }

  section.classList.remove("hidden");
  container.innerHTML = pending.map(u => {
    const uId = Number(u.id);
    const spec = escapeHtml(u.requestedSpecialization || (isRu ? "Не указана" : "Not specified"));
    const exp = Number(u.requestedExperienceYears || 0);
    const bioHtml = u.requestedBio ? `<div style="font-size:0.74rem; color:var(--text-gray); margin-top:0.2rem;">${escapeHtml(u.requestedBio)}</div>` : "";
    return `
      <div class="compact-row status-Pending">
        <div class="compact-row-main" style="flex-direction:column; align-items:flex-start; gap:0.22rem;">
          <div style="display:flex; gap:0.5rem; align-items:center; flex-wrap:wrap;">
            <strong>${escapeHtml(u.name)}</strong>
            <span style="font-size:0.75rem; color:var(--text-gray);">${escapeHtml(u.email)}</span>
            <span class="badge badge-Trainer">⚡ ${spec} • ${exp} ${isRu ? "лет" : "yrs"}</span>
          </div>
          ${bioHtml}
        </div>
        <div class="compact-row-actions">
          <button type="button" class="btn-mini lime" onclick="approveTrainerRequest(${uId})">✓ ${isRu ? "Одобрить тренера" : "Approve Coach"}</button>
          <button type="button" class="btn-mini danger" onclick="rejectTrainerRequest(${uId})">✕ ${isRu ? "Отклонить" : "Reject"}</button>
        </div>
      </div>
    `;
  }).join("");
}

async function approveTrainerRequest(userId) {
  const isRu = (currentApexLang === "ru");
  try {
    const res = await api(`/api/users/${userId}/approve-trainer`, "POST");
    showToast(isRu ? `✓ Тренер одобрен: ${res.name}` : `✓ Coach approved: ${res.name}`, "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось одобрить заявку" : "Failed to approve request"), "error");
  }
}

async function rejectTrainerRequest(userId) {
  const isRu = (currentApexLang === "ru");
  try {
    const res = await api(`/api/users/${userId}/reject-trainer`, "POST");
    showToast(isRu ? `Заявка отклонена: ${res.name}` : `Request declined: ${res.name}`, "info");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось отклонить заявку" : "Failed to decline request"), "error");
  }
}

function openAdminTopUpUserModal(userId) {
  if (!currentUser || currentUser.role !== "Admin") return;
  const u = findAdminUser(userId);
  if (!u) return;
  document.getElementById("admTopUpUserIdInput").value = u.id;
  document.getElementById("admTopUpUserLabel").textContent = `${u.name} (${u.email}) — ${formatMoney(u.balance)}`;
  document.getElementById("admTopUpAmountInput").value = 100;
  document.getElementById("admTopUpNoteInput").value = "";
  openModal("adminTopUpModal");
}

async function handleAdminTopUpUserSubmit(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const userId = parseInt(document.getElementById("admTopUpUserIdInput")?.value || "0", 10);
  const amount = parseFloat(document.getElementById("admTopUpAmountInput")?.value || "0");
  const note = document.getElementById("admTopUpNoteInput")?.value?.trim() || "";
  if (!userId || !amount || amount <= 0) return;

  try {
    await api(`/api/wallet/admin-topup/${userId}`, "POST", {
      amount,
      description: note || (isRu ? "Пополнение баланса на ресепшене" : "Reception wallet top-up")
    });
    showToast(isRu ? `Баланс клиента пополнен на ${formatMoney(amount)}!` : `Client wallet topped up +${formatMoney(amount)}!`, "success");
    closeModal("adminTopUpModal");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось пополнить баланс" : "Failed to top up wallet"), "error");
  }
}

async function adminUpdateUserRole(userId) {
  const isRu = (currentApexLang === "ru");
  const role = document.getElementById(`userRoleSelect-${userId}`)?.value;
  if (!role) return;
  try {
    await api(`/api/users/${userId}/role`, "PUT", { role });
    showToast(isRu ? `Роль пользователя обновлена: ${role}` : `User role updated to ${role}`, "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось обновить роль" : "Failed to update role"), "error");
  }
}

function setAdminCheckInFilter(status, btnEl) {
  adminCheckInStatusFilter = status;
  btnEl?.closest(".compact-chip-bar")?.querySelectorAll(".compact-chip").forEach(c => c.classList.remove("active"));
  btnEl?.classList.add("active");
  renderAdminCheckIns();
}

function renderAdminCheckIns() {
  const container = document.getElementById("adminCheckInsContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  const filtered = (adminCheckInsCache || []).filter(c => adminCheckInStatusFilter === "all" || c.status === adminCheckInStatusFilter);
  if (filtered.length === 0) {
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:1.5rem;">${isRu ? 'Проходов СКУД по фильтру нет.' : 'No check-ins match filter.'}</div>`;
    return;
  }

  const locale = isRu ? "ru-RU" : "en-US";
  container.innerHTML = filtered.slice(0, 50).map(c => {
    const dt = new Date(c.checkInTime).toLocaleString(locale, { day: "2-digit", month: "short", hour: "2-digit", minute: "2-digit" });
    const ok = c.status === "Granted";
    return `
      <div class="compact-row status-${ok ? 'Confirmed' : 'Cancelled'}">
        <div class="compact-row-main">
          <strong>${escapeHtml(c.userName)}</strong>
          <span style="font-size:0.75rem; color:var(--text-gray);">${dt}</span>
          <span style="font-size:0.76rem; color:var(--text-gray);">${escapeHtml(c.notes)}</span>
        </div>
        <span class="badge badge-${ok ? 'Active' : 'Denied'}">${escapeHtml(c.status)}</span>
      </div>
    `;
  }).join("");
}

async function handleAdminManualCheckIn(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const codeInput = document.getElementById("admCheckInCode");
  const passCode = codeInput.value.replace(/\s+/g, "") || null;
  const userId = passCode ? null : Number(document.getElementById("admCheckInUserSelect").value) || null;
  const gate = document.getElementById("admCheckInGateInput")?.value.trim() || null;
  if (!passCode && !userId) {
    showToast(isRu ? "Введите код пропуска или выберите клиента" : "Enter a pass code or pick a client", "error");
    return;
  }
  try {
    const entry = await api("/api/check-ins", "POST", { userId, passCode, gate });
    showToast(isRu ? `✓ Доступ разрешён: ${entry.userName}` : `✓ Access granted: ${entry.userName}`, "success");
    codeInput.value = "";
  } catch (err) {
    showToast(err.message, "error");
  }
  await loadAdminWorkspace();
}

function renderAdminInvites() {
  const container = document.getElementById("adminInvitesContainer");
  if (!container) return;
  const isRu = (currentApexLang === "ru");
  if (!adminInvitesCache || adminInvitesCache.length === 0) {
    container.innerHTML = `<div style="text-align:center; color:var(--text-gray); padding:1.2rem;">${isRu ? 'Активных инвайт-кодов пока нет. Выпустите код выше.' : 'No staff invite codes yet.'}</div>`;
    return;
  }

  const now = Date.now();
  container.innerHTML = adminInvitesCache.map(inv => {
    const invId = Number(inv.id);
    const expired = inv.expiresAt && new Date(inv.expiresAt).getTime() <= now;
    const exhausted = Number(inv.usedCount) >= Number(inv.maxUses);
    const usable = Boolean(inv.isActive) && !expired && !exhausted;
    const statusText = usable
      ? (isRu ? "Активен" : "Active")
      : expired
        ? (isRu ? "Истёк" : "Expired")
        : (isRu ? "Использован" : "Used");
    const roleTag = inv.role === "Admin" ? "🛡️ Admin" : "⚡ Trainer";
    const usedInfo = inv.usedByEmail ? `• ${isRu ? 'Последний:' : 'Last:'} ${escapeHtml(inv.usedByEmail)}` : "";
    return `
      <div class="compact-row status-${usable ? 'Confirmed' : 'Cancelled'}">
        <div class="compact-row-main" style="flex-wrap:wrap; gap:0.55rem;">
          <span class="invite-code-pill">${escapeHtml(inv.code)}</span>
          <span class="badge badge-${escapeHtml(inv.role)}">${roleTag}</span>
          <span class="badge badge-${usable ? 'Active' : 'Denied'}">${statusText} (${Number(inv.usedCount)}/${Number(inv.maxUses)})</span>
          <span style="font-size:0.75rem; color:var(--text-gray);">${escapeHtml(inv.note || "")} ${usedInfo}</span>
        </div>
        <div class="compact-row-actions">
          ${usable ? `<button type="button" class="btn-mini cyan" onclick="copyInviteCode('${escapeHtml(inv.code)}')">📋 ${isRu ? 'Копировать' : 'Copy'}</button>` : ""}
          <button type="button" class="btn-mini danger" onclick="deleteStaffInvite(${invId})">🗑️ ${isRu ? 'Удалить' : 'Delete'}</button>
        </div>
      </div>
    `;
  }).join("");
}

async function handleCreateStaffInvite(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const role = document.getElementById("admInviteRoleSelect")?.value || "Trainer";
  const maxUses = parseInt(document.getElementById("admInviteMaxUsesInput")?.value || "1", 10);
  const note = document.getElementById("admInviteNoteInput")?.value?.trim() || "";
  const btn = document.getElementById("admCreateInviteBtn");
  if (btn) btn.disabled = true;

  try {
    const created = await api("/api/users/invites", "POST", { role, maxUses, note });
    if (document.getElementById("admInviteNoteInput")) document.getElementById("admInviteNoteInput").value = "";
    showToast(isRu ? `Инвайт-код создан: ${created.code}` : `Invite generated: ${created.code}`, "success");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось выпустить инвайт-код" : "Failed to create invite"), "error");
  } finally {
    if (btn) btn.disabled = false;
  }
}

async function copyInviteCode(code) {
  const isRu = (currentApexLang === "ru");
  try {
    await navigator.clipboard.writeText(code);
    showToast(isRu ? `Код скопирован: ${code}` : `Copied invite code: ${code}`, "success");
  } catch {
    showToast(`${isRu ? 'Инвайт-код' : 'Invite code'}: ${code}`, "info");
  }
}

async function deleteStaffInvite(id) {
  const isRu = (currentApexLang === "ru");
  try {
    await api(`/api/users/invites/${id}`, "DELETE");
    showToast(isRu ? "Инвайт-код удалён" : "Invite code deleted", "info");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось удалить инвайт-код" : "Failed to delete invite"), "error");
  }
}

function openAdminCreateStaffModal(defaultRole = "Trainer") {
  if (!currentUser || currentUser.role !== "Admin") return;
  const roleEl = document.getElementById("admStaffRoleSelect");
  if (roleEl) roleEl.value = defaultRole;
  toggleStaffTrainerFields(defaultRole);
  ["admStaffNameInput", "admStaffEmailInput", "admStaffPhoneInput", "admStaffPassInput", "admStaffBioInput"].forEach(id => {
    const el = document.getElementById(id);
    if (el) el.value = "";
  });
  const specEl = document.getElementById("admStaffSpecInput");
  if (specEl) specEl.value = "Strength & Conditioning";
  const expEl = document.getElementById("admStaffExpInput");
  if (expEl) expEl.value = "3";
  openModal("adminCreateStaffModal");
}

function toggleStaffTrainerFields(role) {
  const box = document.getElementById("admStaffTrainerFields");
  if (box) box.classList.toggle("hidden", role !== "Trainer");
}

async function handleAdminCreateStaffSubmit(e) {
  e.preventDefault();
  const isRu = (currentApexLang === "ru");
  const role = document.getElementById("admStaffRoleSelect")?.value || "Trainer";
  const name = document.getElementById("admStaffNameInput")?.value.trim() || "";
  const email = document.getElementById("admStaffEmailInput")?.value.trim() || "";
  const phoneNumber = document.getElementById("admStaffPhoneInput")?.value.trim() || "";
  const password = document.getElementById("admStaffPassInput")?.value || "";
  const specialization = document.getElementById("admStaffSpecInput")?.value.trim() || "Strength & Conditioning";
  const experienceYears = parseInt(document.getElementById("admStaffExpInput")?.value || "3", 10);
  const bio = document.getElementById("admStaffBioInput")?.value.trim() || "";
  const btn = document.getElementById("admStaffSubmitBtn");
  if (btn) btn.disabled = true;

  try {
    await api("/api/users/staff", "POST", {
      role, name, email, phoneNumber, password,
      specialization: role === "Trainer" ? specialization : null,
      experienceYears: role === "Trainer" ? experienceYears : 0,
      bio: role === "Trainer" ? bio : null
    });
    showToast(isRu ? `Сотрудник создан (${role}): ${name}` : `Staff account created (${role}): ${name}`, "success");
    closeModal("adminCreateStaffModal");
    await loadAdminWorkspace();
  } catch (err) {
    showToast(err.message || (isRu ? "Не удалось создать сотрудника" : "Failed to create staff account"), "error");
  } finally {
    if (btn) btn.disabled = false;
  }
}
