"use strict";

const root = document.getElementById("app");
const state = { token: null, me: null, page: "overview", employees: [], credentials: [], vaults: [], sessions: [], audit: [], message: null, firstPasswordChange: false, busy: false };

function clearSession() {
  state.token = null; state.me = null; state.page = "overview";
  state.employees = []; state.credentials = []; state.vaults = []; state.sessions = []; state.audit = [];
}

function element(tag, attributes = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(attributes)) {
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
const pill = value => text("span", value, `pill ${String(value).toLowerCase()}`);

async function api(path, method = "GET", body) {
  const response = await fetch(`/api/v1${path}`, {
    method, cache: "no-store", credentials: "omit",
    headers: { ...(state.token ? { Authorization: `Bearer ${state.token}` } : {}),
      ...(body ? { "Content-Type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined
  });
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
    throw new Error(messages[detail.error] || (response.status === 403 ? "You do not have permission." :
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
  state.credentials = await api("/credentials");
  state.vaults = await api("/vaults");
  state.sessions = await api("/me/sessions");
  if (state.me.role === 1) {
    [state.employees, state.audit] = await Promise.all([api("/employees"), api("/audit")]);
  } else {
    state.audit = await api("/me/activity");
  }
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
          await task(async () => { const result = await api("/login", "POST", { username, password });
            state.token = result.accessToken; state.me = await api("/me"); await refresh(); }, "Signed in.");
        }
      } }, field("Username", "username"), field(change ? "Temporary password" : "Password", "password", "password"),
      change ? field("New password (at least 15 characters)", "newPassword", "password") : null,
      element("button", { type: "submit", class: "btn primary" }, change ? "Change password" : "Sign in")),
      element("hr", { class: "divider" }),
      button(change ? "Back to sign in" : "First sign in with a temporary password", () => renderAuth(!change)),
      text("p", "Local development console. Company passkey signing is not connected.", "hint")))));
}

const navigation = [["overview", "Overview"], ["employees", "Employees"],
  ["vaults", "Vaults"], ["credentials", "Passkeys"], ["activity", "Activity"], ["account", "My account"]];
function navigationList() {
  const items = navigation.filter(([page]) => state.me.role === 1 || page !== "employees");
  return element("nav", { "aria-label": "Main navigation" }, ...items.map(item =>
    button(item[1], () => { state.page = item[0]; state.message = null; render(); },
      `nav${state.page === item[0] ? " active" : ""}`)));
}
function pageHead(title, description, action) {
  return element("div", { class: "page-head" }, element("div", {}, text("h1", title), text("p", description)), action);
}
function renderShell() {
  const content = element("main", { id: "main", class: "content" }, feedback());
  const page = state.page;
  if (page === "employees" && state.me.role === 1) content.append(employeesPage());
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
function render() { if (state.me) renderShell(); else renderAuth(); }

function overviewPage() {
  const active = state.employees.filter(e => e.state === 1).length;
  return element("div", {}, pageHead("Company vault", "Manage team access and review organization activity."),
    element("div", { class: "notice" }, "Managed passkey signing is not connected. The passkey list below contains metadata only."),
    element("div", { class: "grid" },
      element("section", { class: "card metric" }, text("span", "Active employees"), text("strong", state.me.role === 1 ? active : "—")),
      element("section", { class: "card metric" }, text("span", "Company passkey records"), text("strong", state.credentials.length)),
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
    body.append(element("tr", {}, text("td", employee.username), text("td", employee.role === 1 ? "Administrator" : "Employee"),
      element("td", {}, pill(["Invited", "Active", "Suspended", "Removed"][employee.state])), element("td", {}, actions)));
  }
  table.append(body);
  return element("div", {}, pageHead("Employees", "Separate accounts with server-controlled access.",
    button("Add employee", createEmployee, "btn primary")),
    element("section", { class: "card" }, element("div", { class: "table-wrap" }, table),
      state.employees.length ? null : text("p", "No employees yet.", "empty")));
}
function credentialsPage() {
  const list = state.credentials.map(credential => element("section", { class: "card slim credential" },
    element("div", {}, text("strong", credential.accountLabel), text("small", credential.relyingPartyId),
      element("div", { class: "status-line" }, pill(["Pending", "Active", "Disabled", "Quarantined", "Pending deletion", "Deleted"][credential.state]))),
    state.me.role === 1 ? element("div", { class: "actions" },
      button("Assignments", () => assignmentModal(credential), "btn small"),
      credential.state === 1 && credential.assignedMemberIds.length ?
        button("Transfer", () => transferModal(credential), "btn small") : null,
      credential.state === 1 ? button("Disable", () => changeCredentialState(credential, "Disabled"), "btn small danger") : null,
      [2, 3].includes(credential.state) ? button("Enable", () => changeCredentialState(credential, "Active"), "btn small") : null,
      credential.state === 1 ? button("Quarantine", () => changeCredentialState(credential, "Quarantined"), "btn small") : null) : null));
  return element("div", {}, pageHead("Passkeys", "Company passkey records and assignments."),
    element("div", { class: "notice" }, "These records cannot authenticate to PlayStation or Microsoft until a reviewed credential service is connected."),
    ...list, list.length ? null : element("section", { class: "card empty" }, "No company passkeys are connected yet."));
}
function vaultsPage() {
  const cards = state.vaults.map(vault => element("section", { class: "card" },
    text("h2", vault.memberId === state.me.id ? "My vault" : vault.name),
    text("p", `${vault.activeCredentialCount} assigned active passkey records`, "muted"),
    ...state.credentials.filter(c => c.state === 1 && c.assignedMemberIds.includes(vault.memberId))
      .map(c => element("p", {}, text("strong", c.accountLabel), ` · ${c.relyingPartyId}`))));
  return element("div", {}, pageHead("Vaults", "Passkey assignments visible to your account."),
    element("div", { class: "notice" }, "Vaults show access assignments. Company passkey signing is not connected."),
    ...cards, cards.length ? null : element("section", { class: "card empty" }, "No active vaults are available."));
}
function activityPage() {
  const table = element("table", { class: "table" }, element("thead", {}, element("tr", {},
    ...["When", "Action", "Actor", "Target"].map(label => text("th", label)))));
  table.append(element("tbody", {}, ...state.audit.map(item => element("tr", {},
    text("td", new Date(item.occurredAtUtc).toLocaleString()), text("td", item.action),
    text("td", item.actorId === state.me.id ? "You" : state.employees.find(e => e.id === item.actorId)?.username || "Former member"),
    text("td", item.targetId === state.me.id ? "You" : state.employees.find(e => e.id === item.targetId)?.username || "Credential or record")))));
  return element("div", {}, pageHead("Activity", state.me.role === 1 ?
    "The latest 100 management actions." : "Your recent account and access changes."),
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
      text("p", "Changing either value ends your active sessions.", "muted"), form),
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
      state.sessions.length === 100 ? text("p", "Showing the first 100 active sessions.", "hint") : null));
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
function changeCredentialState(credential, newState) {
  confirmAction(`${newState} passkey record`, `${credential.accountLabel}: this changes managed access only; external website sessions remain active.`,
    async currentPassword => { await api(`/credentials/${credential.id}/state`, "PATCH", { state: newState, currentPassword }); await refresh(); },
    "Credential state updated.");
}
function assignmentModal(credential) {
  const checks = state.employees.filter(e => e.state === 1 || credential.assignedMemberIds.includes(e.id)).map(employee => {
    const input = element("input", { type: "checkbox", value: employee.id });
    input.checked = credential.assignedMemberIds.includes(employee.id);
    return element("label", {}, input, employee.username, employee.state === 1 ? "" : " (inactive)");
  });
  const list = element("div", { class: "check-list" }, ...checks);
  const passwordField = field("Your current password", "currentPassword", "password");
  const dialog = modal("Manage assignments", `Choose who may use ${credential.accountLabel} once company signing is available.`,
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
  const source = element("select", { name: "source" },
    ...credential.assignedMemberIds.map(id => element("option", { value: id },
      state.employees.find(e => e.id === id)?.username || "Former member")));
  const destination = element("select", { name: "destination" },
    ...state.employees.filter(e => e.state === 1 && !credential.assignedMemberIds.includes(e.id))
      .map(e => element("option", { value: e.id }, e.username)));
  if (!destination.options.length) { show("No eligible unassigned destination is available.", true); return; }
  const passwordField = field("Your current password", "currentPassword", "password");
  const dialog = modal("Transfer assignment", `Move one assignment for ${credential.accountLabel}.`,
    element("div", { class: "stack" }, element("label", {}, "From", source),
      element("label", {}, "To", destination), passwordField),
    [button("Transfer", () => {
      const currentPassword = passwordField.querySelector("input").value;
      if (!currentPassword) { passwordField.querySelector("input").focus(); return; }
      dialog.closeDialog(); task(async () => {
        await api(`/credentials/${credential.id}/transfer`, "POST", {
          fromMemberId: source.value, toMemberId: destination.value, currentPassword });
        await refresh(); }, "Assignment transferred.");
    }, "btn primary")]);
}

render();
