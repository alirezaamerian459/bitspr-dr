// Isolated, synthetic UI review only. Never connects to a company database or provider.
const http = require("node:http");
const fs = require("node:fs");
const path = require("node:path");
const assets = path.resolve(__dirname, "../src/Spre.Api/wwwroot");
const fixture = `
const mode = new URLSearchParams(location.search).get('screen') || 'overview';
if (mode !== 'login') {
  state.me = { id: 'synthetic-admin', username: 'demo-administrator', role: 1 };
  state.token = 'synthetic-ui-only';
  state.employees = [
    { id: 'synthetic-admin', username: 'demo-administrator', role: 1, state: 1 },
    { id: 'synthetic-employee', username: 'demo-employee', role: 0, state: 1 }
  ];
  state.devicesAvailable = true; state.managedEnabled = true;
  state.sessions = [{id:'synthetic-session',isCurrent:true,deviceId:'synthetic-device',expiresAtUtc:'2030-01-01T00:00:00Z'}];
  state.devices = [{id:'synthetic-device',memberId:'synthetic-admin',name:'Demo verification key',state:1,backupEligible:false}];
  state.credentials = [{id:'synthetic-credential',accountLabel:'demo@example.test',relyingPartyId:'accounts.example.test',
    creatorMemberId:'synthetic-employee',state:1,assignedMemberIds:['synthetic-employee'],hasProtectedKey:true}];
  state.vaults = [{memberId:'synthetic-employee',name:'demo-employee',activeCredentialCount:1}];
  state.audit = [{id:'synthetic-event',occurredAtUtc:'2026-11-27T00:00:00Z',action:'device.approved',actorId:'synthetic-admin',targetId:'synthetic-device'}];
  state.page = mode; render();
}
`;
http.createServer((request, response) => {
  const file = new URL(request.url, "http://127.0.0.1").pathname;
  if (file === "/fixture.js") { response.setHeader("Content-Type", "text/javascript"); response.end(fixture); return; }
  if (!["/", "/styles.css", "/app.js"].includes(file)) { response.writeHead(404); response.end(); return; }
  const name = file === "/" ? "index.html" : file.slice(1);
  response.setHeader("Content-Type", name.endsWith("css") ? "text/css" : name.endsWith("js") ? "text/javascript" : "text/html");
  let body = fs.readFileSync(path.join(assets, name), "utf8");
  if (name === "index.html") body = body.replace('</head>', '<script src="/fixture.js" defer></script></head>');
  response.end(body);
}).listen(5298, "127.0.0.1", () => console.log("Synthetic UI fixture at http://127.0.0.1:5298; no real accounts."));
