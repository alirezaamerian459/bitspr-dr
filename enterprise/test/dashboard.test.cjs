const { test } = require("node:test");
const assert = require("node:assert/strict");
const { readFileSync } = require("node:fs");
const path = require("node:path");
const { createRequire } = require("node:module");
// Reuse the pinned client's installed test dependency; no production dependency is added.
const upstreamRequire = createRequire(path.resolve(__dirname, "../../bitwarden-clients/package.json"));
const { JSDOM } = upstreamRequire("jsdom");
const source = readFileSync(path.join(__dirname, "../src/Spre.Api/wwwroot/app.js"), "utf8");
function setup() {
  const dom = new JSDOM('<div id="app"></div>', { url: "http://localhost/", runScripts: "outside-only" });
  dom.window.eval(source + "\nglobalThis.testApp = { state, task, render, renderAuth, accountPage, activityPage, handlePortalRequest, clearSession }; ");
  return dom;
}

test("failed first-password submission keeps the first-password form", async () => {
  const dom = setup();
  try {
    const { window } = dom;
    window.fetch = async () => ({ ok: false, status: 400, json: async () => ({ error: "invalid_input" }) });
    window.testApp.renderAuth(true);
    window.document.querySelector('[name="username"]').value = "synthetic-employee";
    window.document.querySelector('[name="password"]').value = "synthetic-invalid";
    window.document.querySelector('[name="newPassword"]').value = "short";
    window.document.querySelector("form").dispatchEvent(new window.Event("submit", { bubbles: true, cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.ok(window.document.querySelector('[name="newPassword"]'));
    assert.match(window.document.querySelector('[role="status"]').textContent, /Check the entered values/);
  } finally { dom.window.close(); }
});
test("cancelling a company approval never requests an authenticator signature", async () => {
  const dom = setup();
  try {
    const { window } = dom;
    const app = window.testApp;
    app.state.me = { id: "synthetic-member", username: "demo", role: 0 };
    app.state.managedEnabled = true;
    window.fetch = async () => ({ok:true,status:200,json:async()=>({registration:false,
      accountLabel:"demo@example.test", relyingPartyId:"accounts.example.test", origin:"https://accounts.example.test"})});
    let signatures = 0;
    Object.defineProperty(window.navigator, "credentials", {value:{get:async()=>{signatures++;}}});
    const replies = [];
    window.postMessage = message => replies.push(message);
    const pending = app.handlePortalRequest({kind:"approve",requestId:"synthetic-request",operationId:"00000000-0000-0000-0000-000000000001"});
    await new Promise(resolve=>setTimeout(resolve,0));
    assert.match(window.document.querySelector('[role="dialog"]').textContent,/accounts.example.test/);
    window.document.querySelector('[role="dialog"]').dispatchEvent(new window.KeyboardEvent("keydown",{key:"Escape",bubbles:true}));
    await pending;
    assert.equal(signatures,0);
    assert.equal(replies.length,1);
    assert.equal(replies[0].error,"cancelled_or_denied");
    assert.equal(app.state.busy,false);
  } finally {dom.window.close();}
});

test("signing out cancels a pending company choice and clears its dialog", async () => {
  const dom = setup();
  try {
    const {window} = dom;
    const app = window.testApp;
    app.state.me={id:"synthetic-member",username:"demo",role:0}; app.state.managedEnabled=true;
    const replies=[]; window.postMessage=message=>replies.push(message);
    const pending=app.handlePortalRequest({kind:"choose",requestId:"synthetic-choice",candidates:[
      {id:"synthetic-key",userName:"demo@example.test",relyingPartyId:"accounts.example.test"}]});
    assert.ok(window.document.querySelector('[role="dialog"]'));
    app.clearSession(); await pending;
    assert.equal(window.document.querySelector('[role="dialog"]'),null);
    assert.equal(app.state.me,null);
    assert.equal(replies.length,1);
    assert.equal(replies[0].error,"cancelled_or_denied");
  } finally {dom.window.close();}
});

test("pending action prevents a duplicate mutation and restores controls", async () => {
  const dom = setup();
  try {
    let finish;
    let calls = 0;
    const pending = dom.window.testApp.task(() => { calls++; return new Promise(resolve => { finish = resolve; }); }, "Saved");
    assert.equal(dom.window.document.getElementById("app").getAttribute("aria-busy"), "true");
    await dom.window.testApp.task(async () => { calls++; }, "Duplicate");
    finish(); await pending;
    assert.equal(calls, 1);
    assert.equal(dom.window.document.querySelector("button").disabled, false);
  } finally { dom.window.close(); }
});
test("ending current session signs out the dashboard", async () => {
  const dom = setup();
  try {
    const { window } = dom;
    const requests = [];
    window.fetch = async (url, options) => { requests.push([url, options.method]); return { ok: true, status: 204 }; };
    window.testApp.state.me = { id: "synthetic-member", username: "synthetic-employee", role: 0 };
    window.testApp.state.token = "synthetic-test-session";
    window.testApp.state.sessions = [{ id: "synthetic-session-id", isCurrent: true, expiresAtUtc: "2030-01-01T00:00:00Z" }];
    window.testApp.state.page = "account";
    window.testApp.render();
    [...window.document.querySelectorAll("button")].find(button => button.textContent === "Sign out this session").click();
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.equal(window.testApp.state.token, null);
    assert.equal(window.testApp.state.me, null);
    assert.equal(window.testApp.state.sessions.length, 0);
    assert.deepEqual(requests, [["/api/v1/me/sessions/synthetic-session-id", "DELETE"]]);
    assert.match(window.document.querySelector("h1").textContent, /Sign in/);
  } finally { dom.window.close(); }
});

test("MFA enrollment shows recovery codes once and clears the setup key", async () => {
  const dom = setup();
  try {
    const { window } = dom;
    const replies = {
      "/login": { status: "mfa_enrollment", ticket: "synthetic-ticket" },
      "/mfa/enrollment": { secret: "synthetic-setup-key" },
      "/mfa/complete": { accessToken: "synthetic-session", recoveryCodes: ["synthetic-recovery-code"] },
      "/me": { id: "synthetic-member", username: "synthetic-employee", role: 0 }
    };
    window.fetch = async url => ({ ok: true, status: 200, json: async () => replies[url.replace("/api/v1", "")] || [] });
    window.document.querySelector('[name="username"]').value = "synthetic-employee";
    window.document.querySelector('[name="password"]').value = "synthetic-password";
    window.document.querySelector("form").dispatchEvent(new window.Event("submit", { cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.equal(window.testApp.state.token, null);
    assert.equal(window.document.getElementById("setup-key").value, "synthetic-setup-key");
    window.document.querySelector('[name="code"]').value = "synthetic-code";
    window.document.querySelector("form").dispatchEvent(new window.Event("submit", { cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.equal(window.testApp.state.enrollment, null);
    assert.match(window.document.querySelector("textarea").value, /synthetic-recovery-code/);
    [...window.document.querySelectorAll("button")].find(button => button.textContent === "I've saved my recovery codes").click();
    assert.equal(window.testApp.state.recoveryCodes.length, 0);
    assert.equal(window.document.querySelector("textarea"), null);
  } finally { dom.window.close(); }
});

test("administrator activity filters are sent to the server", async () => {
  const dom = setup();
  try {
    const { window } = dom;
    const requests = [];
    window.fetch = async url => {
      requests.push(url);
      const path = url.replace("/api/v1", "");
      const body = path === "/devices" ? { items: [], available: false } :
        path === "/managed/status" ? { enabled: false } : [];
      return { ok: true, status: 200, json: async () => body };
    };
    window.testApp.state.me = { id: "synthetic-admin", username: "ceo", role: 1 };
    window.testApp.state.token = "synthetic-session";
    window.testApp.state.employees = [{ id: "synthetic-employee", username: "alice", role: 0, state: 1 }];
    window.testApp.state.page = "activity";
    window.testApp.render();
    window.document.querySelector('[name="action"]').value = "employee.create";
    window.document.querySelector('[name="actorId"]').value = "synthetic-employee";
    window.document.querySelector(".audit-filters").dispatchEvent(new window.Event("submit", { bubbles: true, cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 0));
    const auditRequest = requests.find(url => url.includes("/audit?"));
    assert.match(auditRequest, /action=employee\.create/);
    assert.match(auditRequest, /actorId=synthetic-employee/);
  } finally { dom.window.close(); }
});

test("employee activity labels unknown administrators clearly", async () => {
  const dom = setup();
  try {
    const { window } = dom;
    window.testApp.state.me = { id: "synthetic-employee", username: "amer459", role: 0 };
    window.testApp.state.employees = [];
    window.testApp.state.audit = [{ occurredAtUtc: "2026-11-28T12:00:00Z", action: "employee.create",
      actorId: "synthetic-admin", targetId: "synthetic-employee" }];
    window.testApp.state.page = "activity";
    window.testApp.render();
    const cells = window.document.querySelectorAll("tbody tr td");
    assert.equal(cells[2].textContent, "Organization administrator");
    assert.equal(cells[3].textContent, "You");
  } finally { dom.window.close(); }
});
