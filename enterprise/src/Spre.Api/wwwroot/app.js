"use strict";

const root = document.getElementById("app");
const state = { token: null, me: null, page: "overview", employees: [], credentials: [], vaults: [], sessions: [], devices: [], devicesAvailable: false, permissions: [], rules: [], accountBindings: [], managedEnabled: false, nativeCopyEnabled: false, audit: [], auditOffset: 0, auditAction: "", auditActorId: "", auditFrom: "", auditTo: "", message: null, firstPasswordChange: false, busy: false, mfaTicket: null, enrollment: null, windowsHelloTicket: null, windowsHelloOptions: null, windowsHelloEnrollment: false, recoveryCodes: [] };
Object.assign(state, { credentialOffset: 0, credentialSearch: "", credentialAssignee: null, credentialPublicOnly: false, summary: null });

function clearSession() {
  for (const controller of portalRequests.values()) controller.abort();
  portalRequests.clear();
  for (const pending of nativeCopyRequests.values()) { clearTimeout(pending.timer); pending.reject(new Error("Company session ended.")); }
  nativeCopyRequests.clear();
  if (state.token) window.postMessage({ source: "SPRE_PORTAL", kind: "disconnect" }, location.origin);
  state.token = null; state.me = null; state.page = "overview";
  state.employees = []; state.credentials = []; state.vaults = []; state.sessions = []; state.audit = [];
  state.devices = []; state.devicesAvailable = false;
  state.mfaTicket = null; state.enrollment = null; state.windowsHelloTicket = null;
  state.windowsHelloOptions = null; state.windowsHelloEnrollment = false; state.recoveryCodes = [];
  state.permissions = []; state.rules = []; state.accountBindings = []; state.managedEnabled = false; state.nativeCopyEnabled = false;
  state.auditOffset = 0; state.auditAction = ""; state.auditActorId = ""; state.auditFrom = ""; state.auditTo = "";
  state.credentialOffset = 0; state.credentialSearch = ""; state.credentialAssignee = null; state.credentialPublicOnly = false; state.summary = null;
}
function element(tag, attributes = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(attributes)) {
    if (value === undefined || value === null) continue;
    if (key === "class") node.className = value;
    else if (key === "text") node.textContent = value;
    else if (key === "onClick") node.addEventListener("click", value);
    else if (key === "onSubmit") node.addEventListener("submit", value);
    else if (key === "onInput") node.addEventListener("input", value);
    else if (value !== undefined && value !== null) node.setAttribute(key, String(value));
  }
  for (const child of children.flat()) if (child !== null && child !== undefined)
    node.append(child instanceof Node ? child : document.createTextNode(String(child)));
  return node;
}
const text = (tag, value, className) => element(tag, { text: value, class: className });
const button = (label, action, className = "btn") => element("button", { type: "button", class: className, onClick: action }, label);
const field = (label, name, type = "text", value = "") => {
  const id = `field-${name}`;
  return element("div", { class: "field" }, element("label", { for: id }, label),
    element("input", { id, name, type, value, required: "", autocomplete: type === "password" ? "off" : "on" }));
};
const optionalField = (label, name, type = "text", value = "") => {
  const group = field(label, name, type, value);
  group.querySelector("input").removeAttribute("required");
  return group;
};
const pill = value => text("span", value, `pill ${String(value).toLowerCase().replace(/\s+/g, "")}`);

async function api(path, method = "GET", body, signal) {
  const controller = new AbortController();
  const cancel = () => controller.abort();
  const timeout = setTimeout(cancel, 15000);
  if (signal?.aborted) controller.abort();
  signal?.addEventListener("abort", cancel, { once: true });
  let response;
  try { response = await fetch(`/api/v1${path}`, {
    method, cache: "no-store", credentials: "omit",
    headers: { ...(state.token ? { Authorization: `Bearer ${state.token}` } : {}),
      ...(body ? { "Content-Type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined, signal: controller.signal
  }); } catch (error) {
    if (controller.signal.aborted) throw new Error(signal?.aborted ? "Operation cancelled." : "The server did not respond. Try again.");
    throw error;
  } finally { clearTimeout(timeout); signal?.removeEventListener("abort", cancel); }
  if (response.status === 401 && state.token) {
    clearSession();
    render();
    throw new Error("Your session ended. Sign in again.");
  }
  if (!response.ok) {
    const detail = await response.json().catch(() => ({}));
    const messages = { invalid_input: "Check the entered values.", invalid_state: "Invalid state.",
      invalid_role: "Invalid role.", invalid_transition: "This change is not allowed for the current state.",
      conflict: "This value is already in use or the record changed.", invalid_password: "Incorrect password." };
    messages.device_unavailable = "Authenticator enrollment requires the configured HTTPS server.";
    messages.invalid_device_proof = "Authenticator verification failed. Start again.";
    messages.managed_disabled = "Central credential testing is disabled on this server.";
    messages.device_not_approved = "This browser authenticator is not approved for company operations.";
    messages.employee_permission_denied = "Your employee account is not permitted to perform this operation.";
    messages.website_policy_denied = "This exact website origin is not authorized by company policy.";
    messages.credential_not_authorized = "This company passkey is no longer assigned or enabled.";
    messages.operation_expired = "The company approval expired. Start the passkey operation again.";
    messages.invalid_verification = "Verification failed. Use your current password and a fresh code, or wait five minutes after repeated failures.";
    messages.invalid_windows_hello = "Windows Hello verification was rejected. Restart sign-in and try again.";
    messages.windows_hello_unavailable = "Windows Hello is not available on this server. Contact the administrator.";
    throw new Error(messages[detail.error] || (response.status === 403 ? "You do not have permission." :
      response.status === 401 && path.startsWith("/mfa/") ? "Verification failed. Wait for a new code or restart sign-in." :
      response.status === 404 ? "Record not found." : `Request failed (${response.status}).`));
  }
  return response.status === 204 ? null : response.json();
}
function show(message, error = false) { state.message = { message, error }; render(); }
async function task(work, success) {
  if (state.busy) return;
  state.busy = true;
  root.setAttribute("aria-busy", "true");
  root.querySelectorAll("button").forEach(node => { node.disabled = true; });
  try { await work(); state.message = { message: success, error: false }; }
  catch (error) { state.message = { message: error.message, error: true }; }
  finally { state.busy = false; root.removeAttribute("aria-busy"); render(); }
}
async function refresh() {
  if (!state.me) return;
  state.credentials = await api(`/credentials?offset=${state.credentialOffset}&limit=50&search=${encodeURIComponent(state.credentialSearch)}${state.credentialAssignee ? `&assigneeId=${encodeURIComponent(state.credentialAssignee)}` : ""}${state.credentialPublicOnly ? "&publicOnly=true" : ""}`);
  state.summary = await api("/credentials/summary");
  state.vaults = await api("/vaults");
  state.sessions = await api("/me/sessions");
  const devices = await api("/devices");
  state.devices = devices.items || []; state.devicesAvailable = devices.available === true;
  const managed = await api("/managed/status"); state.managedEnabled = managed.enabled === true;
  state.nativeCopyEnabled = managed.nativeCopyEnabled === true;
  if (state.me.role === 1) {
    [state.employees, state.audit, state.permissions, state.rules, state.accountBindings] = await Promise.all([
      api("/employees"), api(`/audit${auditQuery(true)}`), api("/managed/permissions"), api("/managed/rules"),
      state.nativeCopyEnabled ? api("/managed/account-bindings") : Promise.resolve([])]);
  } else {
    state.audit = await api(`/me/activity${auditQuery(true)}`);
  }
}

function auditQuery(includePage) {
  const params = new URLSearchParams();
  if (includePage) { params.set("offset", String(state.auditOffset)); params.set("limit", "50"); }
  if (state.me?.role === 1) {
    if (state.auditAction) params.set("action", state.auditAction);
    if (state.auditActorId) params.set("actorId", state.auditActorId);
    const from = auditDate(state.auditFrom); if (from) params.set("fromUtc", from);
    const to = auditDate(state.auditTo); if (to) params.set("toUtc", to);
  }
  const query = params.toString();
  return query ? `?${query}` : "";
}
function auditDate(value) {
  if (!value) return undefined;
  const parsed = new Date(value);
  return Number.isNaN(parsed.valueOf()) ? undefined : parsed.toISOString();
}
async function downloadAudit() {
  const response = await fetch(`/api/v1/audit/export${auditQuery(false)}`, {
    cache: "no-store", credentials: "omit", headers: { Authorization: `Bearer ${state.token}` }
  });
  if (response.status === 401) { clearSession(); render(); throw new Error("Your session ended. Sign in again."); }
  if (!response.ok) throw new Error(response.status === 413 ? "Narrow the audit filters before exporting." : `Request failed (${response.status}).`);
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = element("a", { href: url, download: "audit.csv" });
  document.body.append(link); link.click(); link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}

function brand() { return element("div", { class: "brand" }, element("span", { class: "mark", "aria-hidden": "true" }),
  text("span", "SPR Enterprise · company vault")); }
function header(auth = false) {
  return element("header", { class: "topbar" }, brand(), auth ? null :
    element("div", { class: "top-actions" }, text("span", state.me.username, "username"),
      button("Sign out", async () => { await api("/logout", "POST").catch(() => {});
        clearSession(); state.message = null; render(); })));
}
function feedback() {
  if (!state.message) return null;
  const current = state.message;
  return element("div", { class: `feedback${current.error ? " error" : ""}`, role: "status" }, current.message);
}

function renderAuth(change = state.firstPasswordChange) {
  state.firstPasswordChange = change;
  root.replaceChildren(element("div", { class: "auth-shell" }, header(true),
    element("main", { class: "auth-main" }, element("div", { class: "auth-card" },
      text("h1", change ? "Set your new password" : "Sign in to your company vault"),
      text("p", change ? "Your temporary password expires after 24 hours." :
        "Use your individual company account.", "muted"), feedback(),
      element("form", { class: "stack", onSubmit: async event => {
        event.preventDefault(); const data = new FormData(event.currentTarget);
        const username = String(data.get("username") || "");
        const password = String(data.get("password") || "");
        if (change) {
          await task(async () => { await api("/first-password-change", "POST", {
            username, temporaryPassword: password, newPassword: String(data.get("newPassword") || "") });
            state.firstPasswordChange = false; }, "Password changed. Sign in with your new password.");
        } else {
          await task(async () => {
            const result = await api("/login", "POST", { username, password });
            if (result.status === "mfa_required" || result.status === "mfa_enrollment") {
              state.mfaTicket = result.ticket;
              state.enrollment = result.status === "mfa_enrollment" ?
                await api("/mfa/enrollment", "POST", { ticket: result.ticket }) : null;
            } else if (result.status === "webauthn_required" || result.status === "webauthn_enrollment") {
              state.windowsHelloTicket = result.ticket;
              state.windowsHelloOptions = result.publicKey;
              state.windowsHelloEnrollment = result.status === "webauthn_enrollment";
            } else await finishLogin(result);
          }, "Continue sign-in.");
        }
      } }, field("Username", "username"), field(change ? "Temporary password" : "Password", "password", "password"),
      change ? field("New password (at least 15 characters)", "newPassword", "password") : null,
      element("button", { type: "submit", class: "btn primary" }, change ? "Change password" : "Sign in")),
      element("hr", { class: "divider" }),
      button(change ? "Back to sign in" : "First sign in with a temporary password", () => renderAuth(!change)),
      text("p", "Employees sign in with their password and Windows Hello. No six-digit authenticator code is required.", "hint")))));
}

const navigation = [["overview", "Overview"], ["employees", "Employees"],
  ["vaults", "Vaults"], ["credentials", "Passkeys"], ["activity", "Activity"], ["account", "My account"]];
function navigationList() {
  const items = navigation.filter(([page]) => state.me.role === 1 || page !== "employees");
  return element("nav", { "aria-label": "Main navigation" }, ...items.map(item =>
    button(item[1], () => { state.page = item[0]; state.message = null; if (item[0] === "credentials") { state.credentialAssignee = null; state.credentialPublicOnly = false; state.credentialOffset = 0; } render(); },
      `nav${state.page === item[0] ? " active" : ""}`)));
}
function pageHead(title, description, action) {
  return element("div", { class: "page-head" }, element("div", {}, text("h1", title), text("p", description)), action);
}
function renderShell() {
  const content = element("main", { id: "main", class: "content" }, feedback());
  const page = state.page;
  if (page === "employees" && state.me.role === 1) content.append(employeesPage());
  else if (page === "policies" && state.me.role === 1) content.append(policiesPage());
  else if (page === "vaults") content.append(vaultsPage());
  else if (page === "credentials") content.append(credentialsPage());
  else if (page === "activity") content.append(activityPage());
  else if (page === "account") content.append(accountPage());
  else content.append(overviewPage());
  root.replaceChildren(element("a", { href: "#main", class: "skip" }, "Skip to content"),
    header(), element("div", { class: "shell" }, element("aside", { class: "sidebar" },
      text("div", "COMPANY VAULT", "sidebar-label"), navigationList()), content),
    element("div", { class: "mobile-nav" }, navigationList()));
}
async function finishLogin(result) {
  state.token = result.accessToken;
  state.mfaTicket = null; state.enrollment = null; state.windowsHelloTicket = null;
  state.windowsHelloOptions = null; state.windowsHelloEnrollment = false;
  state.recoveryCodes = result.recoveryCodes || [];
  state.me = await api("/me"); await refresh();
}
async function completeWindowsHello() {
  if (!state.windowsHelloTicket || !state.windowsHelloOptions) throw new Error("Restart sign-in to continue.");
  if (!navigator.credentials || (state.windowsHelloEnrollment ? !navigator.credentials.create : !navigator.credentials.get))
    throw new Error("This browser does not support Windows Hello passkeys.");
  const options = browserOptions(state.windowsHelloOptions);
  const credential = state.windowsHelloEnrollment
    ? await navigator.credentials.create({ publicKey: options })
    : await navigator.credentials.get({ publicKey: options });
  if (!credential) throw new Error("Windows Hello verification cancelled.");
  const result = await api("/login/windows-hello", "POST", {
    ticket: state.windowsHelloTicket,
    registration: state.windowsHelloEnrollment ? serializeCredential(credential) : null,
    assertion: state.windowsHelloEnrollment ? null : serializeCredential(credential)
  });
  await finishLogin(result);
}
function renderWindowsHello() {
  const enrolling = state.windowsHelloEnrollment;
  root.replaceChildren(element("div", { class: "auth-shell" }, header(true),
    element("main", { class: "auth-main" }, element("div", { class: "auth-card" },
      text("h1", enrolling ? "Set up Windows Hello" : "Verify with Windows Hello"), feedback(),
      text("p", enrolling
        ? "Use your Windows PIN, fingerprint, or face to protect this company account. The first employee device may require administrator approval."
        : "Use Windows Hello to verify this sign-in. Your Windows profile must contain the passkey registered for this account.", "muted"),
      button(enrolling ? "Register Windows Hello" : "Continue with Windows Hello",
        () => task(completeWindowsHello, enrolling ? "Windows Hello registered. Signed in." : "Signed in with Windows Hello."), "btn primary"),
      text("p", "No six-digit authenticator code is required. If Windows Hello is unavailable, restart sign-in or contact your administrator.", "hint"),
      button("Restart sign-in", () => { clearSession(); state.message = null; render(); })))));
}
function renderMfa() {
  const enrolling = state.enrollment !== null;
  root.replaceChildren(element("div", { class: "auth-shell" }, header(true),
    element("main", { class: "auth-main" }, element("div", { class: "auth-card" },
      text("h1", enrolling ? "Set up your authenticator" : "Verify your sign-in"), feedback(),
      enrolling ? element("div", { class: "stack" },
        text("p", "In your authenticator app, add an account using a setup key. Choose time-based codes."),
        element("div", { class: "field" }, element("label", { for: "setup-key" }, "Setup key"),
          element("input", { id: "setup-key", readonly: "", value: state.enrollment.secret, autocomplete: "off" })),
        text("p", "Keep this key private. Enter the six-digit code from your authenticator to finish.")) :
        text("p", "Enter a new code from your authenticator, or a single-use recovery code."),
      element("form", { class: "stack", onSubmit: async event => {
        event.preventDefault(); const code = String(new FormData(event.currentTarget).get("code") || "");
        await task(async () => {
          const result = await api("/mfa/complete", "POST", { ticket: state.mfaTicket, code });
          await finishLogin(result);
        }, "Signed in.");
      } }, field(enrolling ? "Authenticator code" : "Authenticator or recovery code", "code"),
        element("button", { type: "submit", class: "btn primary" }, "Verify")),
      text("p", "Use a fresh code. Repeated failures lock verification for five minutes; then restart sign-in.", "hint"),
      button("Restart sign-in", () => { clearSession(); state.message = null; render(); })))));
  root.querySelector('[name="code"]').setAttribute("autocomplete", "one-time-code");
}
function renderRecoveryCodes() {
  root.replaceChildren(element("div", { class: "auth-shell" }, header(true),
    element("main", { class: "auth-main" }, element("div", { class: "auth-card" },
      text("h1", "Save your recovery codes"),
      text("p", "Store these codes securely, separately from your password. Each works once if you lose your authenticator. They are shown only now."),
      element("textarea", { readonly: "", rows: "10", "aria-label": "Single-use recovery codes", spellcheck: "false" }, state.recoveryCodes.join("\n")),
      button("I've saved my recovery codes", () => { state.recoveryCodes = []; render(); }, "btn primary")))));
}
function render() {
  if (state.recoveryCodes.length) renderRecoveryCodes();
  else if (state.me) renderShell();
  else if (state.windowsHelloTicket) renderWindowsHello();
  else if (state.mfaTicket) renderMfa();
  else renderAuth();
}

function overviewPage() {
  const active = state.employees.filter(e => e.state === 1).length;
  return element("div", {}, pageHead("Company vault", "Manage team access and review organization activity."),
    element("div", { class: "notice" }, state.managedEnabled ?
      "Central credential testing is enabled. Each operation requires an approved authenticator. Live provider compatibility is unverified." :
      "Central credential testing is disabled. Metadata records cannot authenticate to a website."),
    element("div", { class: "grid" },
      element("section", { class: "card metric" }, text("span", "Active employees"), text("strong", state.me.role === 1 ? active : "—")),
      element("section", { class: "card metric" }, text("span", "Company passkey records"), text("strong", state.summary?.totalCredentials ?? "—")),
      element("section", { class: "card metric" }, text("span", "Recent actions"), text("strong", state.me.role === 1 ? state.audit.length : "—"))),
    element("section", { class: "card" }, text("h2", "Your access"),
      text("p", `Signed in as ${state.me.username}. Role: ${state.me.role === 1 ? "Administrator" : "Employee"}.`),
      text("p", "Assignments and employee states are checked by the server for every management request.", "muted")));
}
function employeesPage() {
  const table = element("table", { class: "table" }, element("thead", {}, element("tr", {},
    ...["Username", "Role", "State", "Actions"].map(label => text("th", label)))));
  const body = element("tbody");
  for (const employee of state.employees) {
    const actions = element("div", { class: "actions" });
    if (employee.state !== 3) actions.append(button("Permissions", () => permissionModal(employee), "btn small"));
    if (employee.state === 1 || employee.state === 2) actions.append(button(employee.state === 1 ? "Suspend" : "Reactivate",
      () => confirmAction(employee.state === 1 ? "Suspend employee" : "Reactivate employee",
        `${employee.username}: this changes access to managed operations.`, async currentPassword => {
          await api(`/employees/${employee.id}/state`, "PATCH", { state: employee.state === 1 ? "Suspended" : "Active", currentPassword });
          await refresh(); }, "Employee state updated."), "btn small"));
    if (employee.state === 1) actions.append(button(employee.role === 1 ? "Demote" : "Promote",
      () => confirmAction("Change employee role", `${employee.username} will ${employee.role === 1 ? "lose" : "gain"} administrator access. Active sessions will end.`, async currentPassword => {
        await api(`/employees/${employee.id}/role`, "PATCH", { role: employee.role === 1 ? "Employee" : "Administrator", currentPassword });
        await refresh(); }, "Role updated."), "btn small"));
    if (employee.state === 1) actions.append(button("End sessions", () => confirmAction(
      "End employee sessions", `${employee.username} will need to sign in again to the company vault.`,
      async currentPassword => { await api(`/employees/${employee.id}/revoke-sessions`, "POST", { currentPassword });
        await refresh(); }, "Enterprise sessions ended."), "btn small"));
    if (employee.role !== 1 && employee.state !== 3) actions.append(button("Reset password", () => resetPassword(employee), "btn small"));
    if (employee.state === 2) actions.append(button("Remove", () => confirmAction("Remove employee",
      `${employee.username} will lose access. Their organization passkey records remain.`, async currentPassword => {
        await api(`/employees/${employee.id}/state`, "PATCH", { state: "Removed", currentPassword }); await refresh();
      }, "Employee removed."), "btn small danger"));
    if (employee.state === 2 && employee.role !== 1) actions.append(button("Reset Windows Hello", () => confirmAction("Reset employee Windows Hello",
      `${employee.username}: verify their identity first. This revokes enrolled Windows Hello devices and active sessions. Reactivation requires new Windows Hello enrollment.`,
      async currentPassword => { await api(`/employees/${employee.id}/reset-mfa`, "POST", { currentPassword }); await refresh(); },
      "Windows Hello reset. Employee remains suspended."), "btn small danger"));
    body.append(element("tr", {}, text("td", employee.username), text("td", employee.role === 1 ? "Administrator" : "Employee"),
      element("td", {}, pill(["Invited", "Active", "Suspended", "Removed"][employee.state])), element("td", {}, actions)));
  }
  table.append(body);
  return element("div", {}, pageHead("Employees", "Separate accounts with server-controlled access.",
    element("div", { class: "actions" }, button("Security policies", () => { state.page = "policies"; render(); }),
      button("Add employee", createEmployee, "btn primary"))),
    element("section", { class: "card" }, element("div", { class: "table-wrap" }, table),
      state.employees.length ? null : text("p", "No employees yet.", "empty")));
}
function credentialsPage() {
  const search = element("input", { name: "search", type: "search", value: state.credentialSearch, maxlength: "320", "aria-label": "Search account or relying party" });
  const searchForm = element("form", { class: "actions", onSubmit: event => {
    event.preventDefault(); state.credentialSearch = search.value; state.credentialOffset = 0; task(refresh, "Passkeys refreshed.");
  } }, search, element("button", { type: "submit", class: "btn" }, "Search"));
  const previous = button("Previous page", () => task(async () => { state.credentialOffset = Math.max(0, state.credentialOffset - 50); await refresh(); }, "Passkeys refreshed."));
  previous.disabled = state.credentialOffset === 0;
  const next = button("Next page", () => task(async () => { state.credentialOffset += 50; await refresh(); }, "Passkeys refreshed."));
  next.disabled = state.credentials.length < 50 || state.credentialOffset >= 1000000;
  const list = state.credentials.map(credential => element("section", { class: "card slim credential" },
    element("div", {}, text("strong", credential.accountLabel), text("small", credential.relyingPartyId),
      credential.isPublic ? text("small", credential.providerUseReady ?
        "Company public vault · native Bitwarden organization binding observed" :
        "Company public vault · metadata only until native organization sync is observed") : null,
      credential.isPublic && !credential.providerUseReady ?
        text("small", "Move the native cipher into the approved Bitwarden organization collection, then use it once to reconcile access.", "hint") : null,
      text("small", credential.hasProtectedKey ?
        (credential.state === 0 ? "Protected central key · provider registration pending verification" :
          "Protected central key · website registration unverified") :
        "Native Bitwarden credential · SPR stores ownership metadata only"),
      !credential.hasProtectedKey && credential.externalBindingState && credential.externalBindingState !== "unlinked" ?
        text("small", `External vault link: ${credential.externalBindingState}`) : null,
      element("div", { class: "status-line" }, pill(["Pending", "Active", "Disabled", "Quarantined", "Pending deletion", "Deleted"][credential.state]))),
    state.me.role === 1 ? element("div", { class: "actions" },
      button("Assignments", () => assignmentModal(credential), "btn small"),
      credential.state === 0 ? button("Mark provider verified", () => changeCredentialState(credential, "Active", true), "btn small") : null,
      credential.state === 1 && credential.assignedMemberIds.length ?
        button("Transfer", () => transferModal(credential), "btn small") : null,
      credential.state === 1 ? button("Disable", () => changeCredentialState(credential, "Disabled"), "btn small danger") : null,
      credential.state === 1 ? button(credential.isPublic ? "Remove from public vault" : "Put in public vault", () => changeCredentialVisibility(credential), "btn small") : null,
      [2, 3].includes(credential.state) ? button("Enable", () => changeCredentialState(credential, "Active"), "btn small") : null,
      [2, 3].includes(credential.state) ? button("Request deletion", () => deletionDialog(credential, "request"), "btn small danger") : null,
      credential.state === 4 ? button("Cancel deletion", () => confirmAction(credential.hasProtectedKey ? "Cancel local deletion" : "Cancel ownership-record deletion", "The record will remain disabled until explicitly enabled.",
        async currentPassword => { await api(`/credentials/${credential.id}/deletion`, "POST", { action: "cancel", currentPassword }); await refresh(); }, "Deletion cancelled."), "btn small") : null,
      credential.state === 4 ? button("Finalize local deletion", () => deletionDialog(credential, "finalize"), "btn small danger") : null,
      credential.state === 1 ? button("Quarantine", () => changeCredentialState(credential, "Quarantined"), "btn small") : null) : null));
  return element("div", {}, pageHead("Passkeys", "Company passkey records and assignments."),
    element("div", { class: "toolbar" }, searchForm, element("div", { class: "actions" }, previous, next)),
    state.credentialAssignee || state.credentialPublicOnly ? element("div", { class: "notice" }, state.credentialPublicOnly ? "Showing the company public vault. " : "Showing one employee's vault. ", button("Show all permitted records", () => {
      state.credentialAssignee = null; state.credentialPublicOnly = false; state.credentialOffset = 0; task(refresh, "Passkeys refreshed.");
    }, "btn small")) : null,
    element("div", { class: "notice" }, "Native Bitwarden records keep signing keys in Bitwarden's encrypted vault. SPR stores ownership metadata and opaque organization-link observations, then applies company access checks. Removing SPR access does not revoke a provider passkey or erase an offline Bitwarden cache."),
    ...list, list.length ? null : element("section", { class: "card empty" }, "No company passkeys are connected yet."));
}
function vaultsPage() {
  const cards = state.vaults.map(vault => element("section", { class: "card" },
    text("h2", vault.isPublic ? "Company public vault" : (vault.memberId === state.me.id ? "My vault" : vault.name)),
    text("p", `${vault.activeCredentialCount} ${vault.isPublic ? "shared" : "assigned"} active passkey records`, "muted"),
    button("View assigned passkeys", () => {
      state.credentialAssignee = vault.isPublic ? null : vault.memberId; state.credentialPublicOnly = vault.isPublic; state.credentialOffset = 0; state.credentialSearch = ""; state.page = "credentials";
      task(refresh, "Vault opened.");
    })));
  return element("div", {}, pageHead("Vaults", "Passkey assignments visible to your account."),
    element("div", { class: "notice" }, state.managedEnabled ?
      "Vaults show current access assignments. Protected company keys require approval with your registered authenticator." :
      "Vaults show current access assignments. Managed passkey operations are disabled on this server."),
    ...cards, cards.length ? null : element("section", { class: "card empty" }, "No active vaults are available."));
}
function activityPage() {
  const previous = button("Previous page", () => task(async () => { state.auditOffset = Math.max(0, state.auditOffset - 50); await refresh(); }, "Activity refreshed."));
  previous.disabled = state.auditOffset === 0;
  const next = button("Next page", () => task(async () => { state.auditOffset += 50; await refresh(); }, "Activity refreshed."));
  next.disabled = state.audit.length < 50 || state.auditOffset >= 10000;
  const table = element("table", { class: "table" }, element("thead", {}, element("tr", {},
    ...["When", "Action", "Actor", "Target"].map(label => text("th", label)))));
  table.append(element("tbody", {}, ...state.audit.map(item => element("tr", {},
    text("td", new Date(item.occurredAtUtc).toLocaleString()), text("td", item.action),
    text("td", item.actorId === state.me.id ? "You" : state.employees.find(e => e.id === item.actorId)?.username ||
      (state.me.role === 0 ? "Organization administrator" : "Former member")),
    text("td", item.targetId === state.me.id ? "You" : state.employees.find(e => e.id === item.targetId)?.username || "Credential or record")))));
  const toolbar = element("div", { class: "toolbar" }, text("p", state.audit.length ? `Events ${state.auditOffset + 1}–${state.auditOffset + state.audit.length}` : "No events on this page."),
    element("div", { class: "actions" }, previous, next, state.me.role === 1 ? button("Export CSV", () => task(downloadAudit, "Audit export downloaded."), "btn small") : null));
  let filters = null;
  if (state.me.role === 1) {
    const actor = element("select", { id: "audit-actor", name: "actorId", "aria-label": "Filter by actor" },
      element("option", { value: "" }, "All actors"),
      ...state.employees.map(employee => element("option", { value: employee.id }, employee.username)));
    actor.value = state.auditActorId;
    filters = element("form", { class: "form-row audit-filters", onSubmit: event => {
      event.preventDefault(); const data = new FormData(event.currentTarget);
      state.auditAction = String(data.get("action") || "").trim(); state.auditActorId = String(data.get("actorId") || "");
      state.auditFrom = String(data.get("from") || ""); state.auditTo = String(data.get("to") || ""); state.auditOffset = 0;
      task(refresh, "Activity filters applied.");
    } }, optionalField("Action", "action", "text", state.auditAction),
    element("div", { class: "field" }, element("label", { for: "audit-actor" }, "Actor"), actor),
    optionalField("From", "from", "datetime-local", state.auditFrom), optionalField("To", "to", "datetime-local", state.auditTo),
    element("div", { class: "actions" }, element("button", { type: "submit", class: "btn primary" }, "Apply filters"),
      button("Clear", () => { state.auditAction = ""; state.auditActorId = ""; state.auditFrom = ""; state.auditTo = ""; state.auditOffset = 0; task(refresh, "Activity filters cleared."); }, "btn")));
  }
  return element("div", {}, pageHead("Activity", state.me.role === 1 ?
    "Organization management actions, newest first." : "Your account and access actions, newest first."), filters, toolbar,
    element("section", { class: "card table-wrap" }, table,
      state.audit.length ? null : text("p", "No activity yet.", "empty")));
}
function accountPage() {
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget);
    await task(async () => { await api("/me/profile", "PUT", {
      username: String(data.get("username")), currentPassword: String(data.get("currentPassword")),
      newPassword: String(data.get("newPassword")) });
      clearSession(); }, "Profile updated. Sign in again.");
  } }, field("Username", "username", "text", state.me.username),
  field("Current password", "currentPassword", "password"),
  field("New password (optional, at least 15 characters)", "newPassword", "password"),
  element("button", { type: "submit", class: "btn primary" }, "Save changes"));
  form.querySelector('[name="newPassword"]').removeAttribute("required");
  return element("div", {}, pageHead("My account", "Update your username or password."),
    element("section", { class: "card" }, text("h2", "Sign-in details"),
      text("p", "Changing either value ends your active sessions. Employees use Windows Hello instead of six-digit codes.", "muted"), form),
    element("section", { class: "card" }, text("h2", "Active sessions"),
      text("p", "Ending a session signs it out of the company vault. Website sessions are separate.", "muted"),
      button("Refresh sessions", () => task(refresh, "Sessions refreshed.")),
      ...state.sessions.map(session => element("div", { class: "toolbar" },
        text("p", `${session.isCurrent ? "This session" : "Other session"} · expires ${new Date(session.expiresAtUtc).toLocaleString()}`),
        button(session.isCurrent ? "Sign out this session" : "End session", () => {
          task(async () => {
            await api(`/me/sessions/${session.id}`, "DELETE");
            if (session.isCurrent) clearSession();
            else await refresh();
          }, "Session ended.");
        }, "btn danger"))),
      state.sessions.length === 100 ? text("p", "Showing the first 100 active sessions.", "hint") : null),
    devicesSection(),
    element("section", { class: "card" }, text("h2", "Browser connection"),
      text("p", "Sign in here, verify this session with an approved authenticator, then connect the company extension. Keep this tab open for passkey approvals.", "muted"),
      state.managedEnabled && state.sessions.some(s => s.isCurrent && s.deviceId) ?
        button("Connect company extension", () => window.postMessage({ source: "SPRE_PORTAL", kind: "connect", token: state.token }, location.origin)) :
        text("p", "A verified authenticator session and enabled central credential testing are required.", "hint")));
}

function devicesSection() {
  return element("section", { class: "card" }, text("h2", "Approved authenticators"),
    text("p", "Enroll an authenticator for this company server, then ask your administrator to approve it. Syncable credentials cannot be approved as device identity.", "muted"),
    state.devicesAvailable ? button("Enroll authenticator", registerAuthenticator) :
      text("p", "Enrollment becomes available on the configured HTTPS server.", "hint"),
    ...state.devices.map(device => element("div", { class: "toolbar" }, element("div", {},
      text("strong", device.name), text("p", `${["Pending approval", "Approved", "Revoked"][device.state]}${device.backupEligible ? " · syncable" : ""}`, "muted")),
      element("div", { class: "actions" },
        device.memberId === state.me.id && device.state === 1 ? button("Verify this session", () => task(async () => {
          const options = await api(`/devices/${device.id}/binding/options`, "POST");
          const credential = await navigator.credentials.get({ publicKey: browserOptions(options.publicKey) });
          if (!credential) throw new Error("Authenticator verification cancelled.");
          await api("/devices/binding/complete", "POST", { ceremonyId: options.ceremonyId, credential: serializeCredential(credential) });
          await refresh();
        }, "Session linked to approved authenticator.")) : null,
        state.me.role === 1 && device.state === 0 && !device.backupEligible ? button("Approve", () => deviceState(device, 1)) : null,
        state.me.role === 1 && device.state !== 2 ? button("Revoke", () => deviceState(device, 2), "btn danger") : null))),
    state.devices.length ? null : text("p", "No authenticators enrolled.", "hint"));
}
function regenerateRecoveryCodes() {
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget); dialog.closeDialog();
    await task(async () => {
      const result = await api("/me/recovery-codes", "POST", { currentPassword: String(data.get("currentPassword")), code: String(data.get("code")) });
      state.recoveryCodes = result.recoveryCodes;
    }, "New recovery codes generated. Previous codes no longer work.");
  } }, field("Current password", "currentPassword", "password"), field("Fresh authenticator or recovery code", "code"),
    text("p", "Use a different code from the one used to sign in. All previous recovery codes will be invalidated.", "hint"),
    element("button", { type: "submit", class: "btn primary" }, "Generate recovery codes"));
  const dialog = modal("Replace recovery codes", "Save the new codes securely. They will be shown once.", form, []);
}
function permissionModal(employee) {
  const permission = state.permissions.find(p => p.memberId === employee.id) || { canRegister: true, canUse: true };
  const register = element("input", { type: "checkbox" }); register.checked = permission.canRegister;
  const use = element("input", { type: "checkbox" }); use.checked = permission.canUse;
  const password = field("Your current password", "currentPassword", "password");
  const dialog = modal("Employee permissions", `${employee.username}: controls managed passkey operations. Administrator rights follow the account role.`,
    element("div", { class: "stack" }, element("label", {}, register, " Create company passkeys"),
      element("label", {}, use, " Use assigned company passkeys"), password),
    [button("Save permissions", () => {
      const currentPassword = password.querySelector("input").value;
      if (!currentPassword) { password.querySelector("input").focus(); return; }
      dialog.closeDialog(); task(async () => { await api(`/managed/permissions/${employee.id}`, "PUT", {
        canRegister: register.checked, canUse: use.checked, currentPassword }); await refresh(); }, "Permissions updated.");
    }, "btn primary")]);
}
function policiesPage() {
  return element("div", {}, pageHead("Security policies", "Allow exact website origins only for company-authorized accounts.",
    button("Back to employees", () => { state.page = "employees"; render(); })),
    element("section", { class: "card" }, text("h2", "Approved relying parties"),
      text("p", "A rule permits the named RP ID and exact HTTPS origin. It does not prove that the provider supports central credentials.", "muted"),
      button("Add website rule", addRule),
      ...state.rules.map(rule => element("div", { class: "toolbar" }, element("p", {}, text("strong", rule.relyingPartyId), ` · ${rule.origin}`),
        button("Remove rule", () => confirmAction("Remove website rule", `${rule.origin}: future managed operations will be denied.`,
          async currentPassword => { await api("/managed/rules", "POST", { ...rule, enabled: false, companyAccountsAcknowledged: false, currentPassword }); await refresh(); },
          "Website rule removed."), "btn danger"))),
      state.rules.length ? null : text("p", "No websites are approved for managed credentials.", "hint")),
    state.nativeCopyEnabled ? accountBindingsSection() : null);
}
function accountBindingsSection() {
  return element("section", { class: "card" }, text("h2", "Bitwarden account bindings"),
    text("p", "Approve only the exact Bitwarden account connected by an employee. SPR stores the account ID and email for matching; it never stores a password or vault key.", "muted"),
    ...state.accountBindings.map(binding => element("div", { class: "toolbar" },
      element("div", {}, text("strong", state.employees.find(employee => employee.id === binding.memberId)?.username || "Unknown employee"),
        text("p", `${binding.accountEmail} · ${binding.bitwardenUserId} · ${bindingStateLabel(binding.state)}`, "muted")),
      element("div", { class: "actions" },
        (binding.state === 0 || binding.state === "Pending") ? button("Approve", () => setAccountBindingState(binding, "Approved"), "btn small") : null,
        (binding.state === 1 || binding.state === "Approved") ? button("Revoke", () => setAccountBindingState(binding, "Revoked"), "btn small danger") : null))),
    state.accountBindings.length ? null : text("p", "No Bitwarden account has connected in native-copy mode.", "hint"));
}
function bindingStateLabel(value) {
  if (typeof value === "number") return ["Pending approval", "Approved", "Revoked"][value] || "Unknown";
  return value === "Pending" ? "Pending approval" : String(value || "Unknown");
}
function setAccountBindingState(binding, stateName) {
  confirmAction(stateName === "Approved" ? "Approve Bitwarden account" : "Revoke Bitwarden account",
    `${binding.accountEmail}: ${stateName === "Approved" ? "allow native copies for this identity" : "invalidate future native-copy authorizations"}.`,
    async currentPassword => { await api(`/managed/account-bindings/${binding.id}/state`, "PATCH", { state: stateName, currentPassword }); await refresh(); },
    stateName === "Approved" ? "Bitwarden account approved." : "Bitwarden account revoked.");
}
function addRule() {
  const acknowledgment = element("input", { type: "checkbox", required: "", name: "authorized" });
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget); dialog.closeDialog();
    await task(async () => { await api("/managed/rules", "POST", {
      relyingPartyId: String(data.get("rpId")), origin: String(data.get("origin")), enabled: true,
      companyAccountsAcknowledged: acknowledgment.checked, currentPassword: String(data.get("currentPassword")) }); await refresh(); }, "Website rule added.");
  } }, field("RP ID", "rpId"), field("Exact HTTPS origin", "origin", "url"),
    element("label", {}, acknowledgment, " These accounts are company-owned or authorized for company management."),
    field("Your current password", "currentPassword", "password"), element("button", { type: "submit", class: "btn primary" }, "Add rule"));
  const dialog = modal("Approve website", "Use the RP ID and origin from the validated website request. Avoid broad rules.", form, []);
}
function deviceState(device, newState) {
  confirmAction(newState === 1 ? "Approve authenticator" : "Revoke authenticator",
    `${device.name}: ${newState === 1 ? "allow session verification" : "end linked company sessions and cancel pending verification"}.`,
    async currentPassword => { await api(`/devices/${device.id}/state`, "PATCH", { state: newState, currentPassword }); await refresh(); },
    "Authenticator state updated.");
}
function registerAuthenticator() {
  if (!navigator.credentials?.create) { show("This browser does not support authenticator enrollment.", true); return; }
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget); dialog.closeDialog();
    await task(async () => {
      const options = await api("/devices/registration/options", "POST", {
        name: String(data.get("deviceName")), currentPassword: String(data.get("currentPassword")) });
      const credential = await navigator.credentials.create({ publicKey: browserOptions(options.publicKey) });
      if (!credential) throw new Error("Authenticator enrollment cancelled.");
      await api("/devices/registration/complete", "POST", { ceremonyId: options.ceremonyId, credential: serializeCredential(credential) });
      await refresh();
    }, "Authenticator enrolled and awaiting administrator approval.");
  } }, field("Authenticator label", "deviceName"), field("Current password", "currentPassword", "password"),
    element("button", { type: "submit", class: "btn primary" }, "Continue enrollment"));
  const dialog = modal("Enroll authenticator", "Use a platform authenticator or security key with user verification.", form, []);
}
function fromBase64Url(value) {
  const encoded = value.replace(/-/g, "+").replace(/_/g, "/");
  return Uint8Array.from(atob(encoded.padEnd(Math.ceil(encoded.length / 4) * 4, "=")), character => character.charCodeAt(0));
}
function toBase64Url(value) {
  return btoa(Array.from(new Uint8Array(value), byte => String.fromCharCode(byte)).join(""))
    .replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}
function browserOptions(options) {
  const result = { ...options, challenge: fromBase64Url(options.challenge) };
  if (options.user) result.user = { ...options.user, id: fromBase64Url(options.user.id) };
  for (const key of ["allowCredentials", "excludeCredentials"]) if (options[key])
    result[key] = options[key].map(item => ({ ...item, id: fromBase64Url(item.id) }));
  return result;
}
function serializeCredential(credential) {
  const response = credential.response;
  const result = { id: credential.id, rawId: toBase64Url(credential.rawId), type: credential.type,
    clientExtensionResults: credential.getClientExtensionResults(), response: { clientDataJSON: toBase64Url(response.clientDataJSON) } };
  if (response.attestationObject) Object.assign(result.response, {
    attestationObject: toBase64Url(response.attestationObject), transports: response.getTransports?.() || [] });
  else Object.assign(result.response, { authenticatorData: toBase64Url(response.authenticatorData), signature: toBase64Url(response.signature),
    userHandle: response.userHandle ? toBase64Url(response.userHandle) : null });
  return result;
}

function modal(title, description, content, actions) {
  const previousFocus = document.activeElement;
  const backdrop = element("div", { class: "modal-backdrop" });
  backdrop.closeDialog = () => { backdrop.remove(); previousFocus?.focus(); };
  const box = element("div", { class: "modal", role: "dialog", "aria-modal": "true", "aria-label": title },
    text("h2", title), text("p", description, "muted"), content,
    element("div", { class: "actions" }, button("Cancel", () => backdrop.closeDialog()), ...actions));
  backdrop.append(box); root.append(backdrop);
  box.querySelector("input,select,textarea,button")?.focus();
  backdrop.addEventListener("click", event => { if (event.target === backdrop) backdrop.closeDialog(); });
  backdrop.addEventListener("keydown", event => {
    if (event.key === "Escape") backdrop.closeDialog();
    if (event.key !== "Tab") return;
    const focusable = [...box.querySelectorAll("input:not(:disabled),select:not(:disabled),textarea:not(:disabled),button:not(:disabled)")];
    if (!focusable.length) return;
    const first = focusable[0], last = focusable[focusable.length - 1];
    if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
    else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
  });
  return backdrop;
}
function confirmAction(title, description, work, success) {
  const passwordField = field("Your current password", "currentPassword", "password");
  const dialog = modal(title, description, passwordField, [button("Confirm", () => {
    const currentPassword = passwordField.querySelector("input").value;
    if (!currentPassword) { passwordField.querySelector("input").focus(); return; }
    dialog.closeDialog(); task(() => work(currentPassword), success);
  }, "btn primary")]);
}
function createEmployee() {
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget);
    dialog.closeDialog(); await task(async () => {
      await api("/employees", "POST", { username: String(data.get("username")),
        temporaryPassword: String(data.get("temporaryPassword")) }); await refresh();
    }, "Employee invited. Deliver the temporary password through an approved private channel.");
  } }, field("Username", "username"), field("Temporary password (at least 15 characters)", "temporaryPassword", "password"),
  text("p", "The temporary password is never shown again and expires in 24 hours.", "hint"),
  element("button", { type: "submit", class: "btn primary" }, "Create employee"));
  const dialog = modal("Add employee", "Create an individual company account.", form, []);
}
function resetPassword(employee) {
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget); dialog.closeDialog();
    await task(async () => { await api(`/employees/${employee.id}/reset-password`, "POST", {
      temporaryPassword: String(data.get("temporaryPassword")), currentPassword: String(data.get("currentPassword")) }); await refresh();
    }, "Temporary password set. Existing sessions ended.");
  } }, field("Your current password", "currentPassword", "password"),
  field("New temporary password (at least 15 characters)", "temporaryPassword", "password"),
  element("button", { type: "submit", class: "btn primary" }, "Reset password"));
  const dialog = modal("Reset employee password", `Reset ${employee.username}'s password and end active sessions.`, form, []);
}
function changeCredentialState(credential, newState, providerVerified = false) {
  const description = providerVerified ?
    `${credential.accountLabel}: confirm that the provider retained this passkey in its account settings before enabling company sign-in. This changes managed access only; it does not modify the provider account.` :
    `${credential.accountLabel}: this changes managed access only; external website sessions remain active.`;
  confirmAction(`${newState} passkey record`, description,
    async currentPassword => { await api(`/credentials/${credential.id}/state`, "PATCH", { state: newState, currentPassword }); await refresh(); },
    "Credential state updated.");
}
function changeCredentialVisibility(credential) {
  const next = !credential.isPublic;
  const description = next ?
    `${credential.accountLabel} will appear in the company public vault. Actual shared use requires the native Bitwarden cipher to be in the approved organization collection; SPR never copies its private key.` :
    `${credential.accountLabel} will leave the company public vault and return to explicit employee assignments. Existing provider credentials are unchanged.`;
  confirmAction(next ? "Add to public vault" : "Remove from public vault", description,
    async currentPassword => {
      await api(`/credentials/${credential.id}/visibility`, "PATCH", { isPublic: next, currentPassword });
      if (next && state.nativeCopyEnabled) {
        const prepared = await api("/transfers", "POST", {
          kind: "PublicVaultCopy", credentialIds: [credential.id], currentPassword });
        const result = await executeNativeTransfer(prepared);
        // Always refresh after native work so a partial failure is visible and retryable.
        await refresh();
        if (result.failed) throw new Error(`Public-vault distribution is incomplete: ${result.completed}/${result.total} copies completed.`);
      }
      await refresh();
    },
    next ? "Credential added to public vault." : "Credential removed from public vault.");
}
function deletionDialog(credential, action) {
  const acknowledgment = element("input", { type: "checkbox", required: "" });
  const form = element("form", { class: "stack", onSubmit: async event => {
    event.preventDefault(); const data = new FormData(event.currentTarget); dialog.closeDialog();
    await task(async () => { await api(`/credentials/${credential.id}/deletion`, "POST", {
      action, currentPassword: String(data.get("currentPassword")), confirmationLabel: String(data.get("confirmationLabel") || ""),
       alternativeAccessAcknowledged: acknowledgment.checked }); await refresh(); }, action === "request" ? "Deletion requested. The seven-day retention period has started." :
       (credential.hasProtectedKey ? "Local key deleted; metadata retained." : "SPR metadata deleted; the provider credential is unchanged."));
  } }, text("p", credential.hasProtectedKey ?
    "Deletion removes the key from this server after a seven-day retention period. It does not remove the website's registered passkey or existing website sessions. Encrypted backups may retain older key material." :
    "Deletion removes this SPR ownership record after a seven-day retention period. It does not remove the native Bitwarden credential, the website's registered passkey, or existing website sessions.", "hint"),
    credential.deletionAvailableAtUtc ? text("p", `Deletion available after ${new Date(credential.deletionAvailableAtUtc).toLocaleString()}.`) : null,
    element("label", {}, acknowledgment, " I verified alternative account access/recovery, or intentionally accept loss of access."),
    action === "finalize" ? field(`Type the account label: ${credential.accountLabel}`, "confirmationLabel") : null,
    field("Your current password", "currentPassword", "password"), element("button", { type: "submit", class: "btn danger" }, action === "request" ? "Request deletion" :
      (credential.hasProtectedKey ? "Delete local key" : "Delete ownership record")));
  const dialog = modal(credential.hasProtectedKey ? "Local credential deletion" : "Ownership record deletion", credential.accountLabel, form, []);
}
function assignmentModal(credential) {
  const checks = state.employees.filter(e => e.state === 1 || credential.assignedMemberIds.includes(e.id)).map(employee => {
    const input = element("input", { type: "checkbox", value: employee.id });
    input.checked = credential.assignedMemberIds.includes(employee.id);
    return element("label", {}, input, employee.username, employee.state === 1 ? "" : " (inactive)");
  });
  const list = element("div", { class: "check-list" }, ...checks);
  const passwordField = field("Your current password", "currentPassword", "password");
  const dialog = modal("Manage assignments", `Choose which employees may use ${credential.accountLabel}. Native Bitwarden credentials remain provider-facing; SPR assignments control company access checks.`,
    element("div", { class: "stack" }, list, passwordField),
    [button("Save assignments", () => { const selected = [...list.querySelectorAll("input:checked")].map(input => input.value);
      const currentPassword = passwordField.querySelector("input").value;
      if (!currentPassword) { passwordField.querySelector("input").focus(); return; }
      dialog.closeDialog(); task(async () => {
        await api(`/credentials/${credential.id}/assignments`, "PUT", {
          expectedMemberIds: credential.assignedMemberIds, memberIds: selected, currentPassword });
        await refresh(); }, "Assignments updated.");
    }, "btn primary")]);
}

function transferModal(credential) {
  const sources = credential.assignedMemberIds.map(id => state.employees.find(e => e.id === id))
    .filter(e => e && e.state === 1 && e.role !== 1);
  if (!sources.length) { show("No active employee source vault is available.", true); return; }
  const source = element("select", { name: "source" },
    ...sources.map(e => element("option", { value: e.id }, e.username)));
  const destination = element("select", { name: "destination" });
  const scope = element("select", { name: "scope" },
    element("option", { value: "individual" }, "This passkey only"),
    element("option", { value: "full" }, "All managed passkeys"));
  const rebuildDestinations = () => destination.replaceChildren(
    state.me && state.me.id !== source.value ? element("option", { value: state.me.id }, "CEO master vault") : null,
    ...state.employees.filter(e => e.state === 1 && e.id !== source.value)
      .map(e => element("option", { value: e.id }, e.username)));
  source.addEventListener("change", rebuildDestinations);
  rebuildDestinations();
  if (!destination.options.length) { show("No eligible active destination is available.", true); return; }
  const passwordField = field("Your current password", "currentPassword", "password");
  const dialog = modal("Transfer native copy", `Copy ${credential.accountLabel} through the native Bitwarden vault while both accounts are unlocked. The source remains unchanged.`,
    element("div", { class: "stack" }, element("label", {}, "From employee", source),
      element("label", {}, "To", destination), element("label", {}, "Scope", scope), passwordField),
    [button("Transfer", () => {
      const currentPassword = passwordField.querySelector("input").value;
      if (!currentPassword) { passwordField.querySelector("input").focus(); return; }
      dialog.closeDialog(); task(async () => {
        const fullVault = scope.value === "full";
        const body = { kind: fullVault ? "FullVaultCopy" : "IndividualCopy", sourceMemberId: source.value,
          destinationMemberId: destination.value, currentPassword };
        if (!fullVault) body.credentialIds = [credential.id];
        const prepared = await api("/transfers", "POST", body);
        if (state.nativeCopyEnabled) {
          const result = await executeNativeTransfer(prepared);
          // Always refresh after native work so a partial failure is visible and retryable.
          await refresh();
          if (result.failed) throw new Error(`Native transfer is incomplete: ${result.completed}/${result.total} copies completed.`);
        } else await refresh();
      }, state.nativeCopyEnabled ? (scope.value === "full" ? "All managed passkeys copied in the connected Bitwarden vault." : "Native passkey copy completed in the connected Bitwarden vault.") :
        "Native copy prepared. Complete the Bitwarden import on the destination.");
    }, "btn primary")]);
}

async function executeNativeTransfer(prepared) {
  if (!prepared || typeof prepared.id !== "string" || !Array.isArray(prepared.items) || prepared.items.length === 0)
    throw new Error("The transfer did not produce any eligible credential items.");
  const pendingItems = prepared.items.filter(item => item.state !== 1 && item.state !== "Verified" && item.state !== 3 && item.state !== "Skipped");
  let completed = prepared.items.length - pendingItems.length; let failed = 0;
  for (const item of pendingItems) {
    try {
      const authorization = await api("/managed/transfers/authorize", "POST", {
        transferId: prepared.id, credentialId: item.credentialId, destinationMemberId: item.destinationMemberId });
      await requestNativeCopy(authorization); completed += 1;
    } catch { failed += 1; }
  }
  return { completed, failed, total: prepared.items.length };
}

render();

const portalRequests = new Map();
const nativeCopyRequests = new Map();
window.addEventListener("message", event => {
  if (event.source !== window || event.origin !== location.origin || event.data?.source !== "SPRE_EXTENSION") return;
  const message = event.data;
  if (message.kind === "nativeCopyResult" && typeof message.requestId === "string") {
    const pending = nativeCopyRequests.get(message.requestId);
    if (!pending) return;
    nativeCopyRequests.delete(message.requestId); clearTimeout(pending.timer);
    if (message.error) pending.reject(new Error("The native Bitwarden copy was not completed."));
    else pending.resolve(message.result);
    return;
  }
  if (message.kind === "connected") { show("Company extension connected. Keep this tab open for approvals."); return; }
  if (message.kind === "connection_error") { show("Extension connection failed. Check its company policy and verify this session with an approved authenticator.", true); return; }
  if (message.kind === "cancel" && typeof message.requestId === "string") { portalRequests.get(message.requestId)?.abort(); return; }
  if (!["choose", "approve"].includes(message.kind) || typeof message.requestId !== "string" || message.requestId.length > 80) return;
  void handlePortalRequest(message);
});

function requestNativeCopy(request) {
  return new Promise((resolve, reject) => {
    const requestId = crypto.randomUUID();
    const timer = setTimeout(() => { nativeCopyRequests.delete(requestId); reject(new Error("The native Bitwarden copy timed out. Keep both vaults unlocked and try again.")); }, 120000);
    nativeCopyRequests.set(requestId, { resolve, reject, timer });
    window.postMessage({ source: "SPRE_PORTAL", kind: "nativeCopy", requestId, request }, location.origin);
  });
}
async function handlePortalRequest(message) {
  let replied = false;
  const reply = payload => {
    if (replied) return;
    replied = true;
    window.postMessage({ source: "SPRE_PORTAL", kind: "reply", requestId: message.requestId, ...payload }, location.origin);
  };
  if (!state.me || !state.managedEnabled || state.busy || portalRequests.has(message.requestId)) { reply({ error: "unavailable" }); return; }
  const controller = new AbortController(); portalRequests.set(message.requestId, controller);
  state.busy = true; root.setAttribute("aria-busy", "true");
  root.querySelectorAll("button").forEach(node => { node.disabled = true; });
  try {
    if (message.kind === "choose") {
      if (!Array.isArray(message.candidates) || message.candidates.length < 1 || message.candidates.length > 100) throw new Error("Invalid candidate list.");
      const choices = message.candidates.filter(candidate => typeof candidate.id === "string" && typeof candidate.userName === "string" &&
        candidate.userName.length <= 320 && typeof candidate.relyingPartyId === "string");
      if (choices.length !== message.candidates.length) throw new Error("Invalid candidate list.");
      const id = await portalChoice("Choose company passkey", "Choose an eligible assigned account for this request.",
        choices.map(candidate => [candidate.id, `${candidate.userName} · ${candidate.relyingPartyId}`]), controller.signal);
      reply({ result: { id } });
    } else {
      if (typeof message.operationId !== "string" || !/^[0-9a-f-]{36}$/i.test(message.operationId)) throw new Error("Invalid operation.");
      const operation = await api(`/managed/operations/${message.operationId}`, "GET", undefined, controller.signal);
      await portalChoice(operation.registration ? "Approve company passkey creation" : "Approve company sign-in",
        `${operation.accountLabel} · ${operation.relyingPartyId}\nWebsite: ${operation.origin}`,
        [["approve", "Continue with authenticator"]], controller.signal);
      const credential = await navigator.credentials.get({ publicKey: browserOptions(operation.approval.publicKey), signal: controller.signal });
      if (!credential || controller.signal.aborted) throw new Error("Operation cancelled.");
      const result = await api(`/managed/operations/${message.operationId}/complete`, "POST", { proof: serializeCredential(credential) }, controller.signal);
      reply({ result });
      await refresh();
    }
  } catch { reply({ error: "cancelled_or_denied" }); }
  finally { portalRequests.delete(message.requestId); state.busy = false; root.removeAttribute("aria-busy"); render(); }
}
function portalChoice(title, description, choices, signal) {
  return new Promise((resolve, reject) => {
    if (signal.aborted) { reject(new Error("Cancelled.")); return; }
    let chosen = false;
    const dialog = modal(title, description, element("div", { class: "stack" }), choices.map(([id, label]) =>
      button(label, () => { chosen = true; dialog.closeDialog(); resolve(id); }, "btn primary")));
    const close = dialog.closeDialog;
    const abort = () => dialog.closeDialog();
    dialog.closeDialog = () => { signal.removeEventListener("abort", abort); close(); if (!chosen) reject(new Error("Cancelled.")); };
    signal.addEventListener("abort", abort, { once: true });
  });
}
