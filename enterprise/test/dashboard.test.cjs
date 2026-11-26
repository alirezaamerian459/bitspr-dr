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
  dom.window.eval(source + "\nglobalThis.testApp = { state, task, render, renderAuth, accountPage }; ");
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
