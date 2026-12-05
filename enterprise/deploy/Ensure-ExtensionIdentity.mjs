import { createHash, createPrivateKey, createPublicKey, generateKeyPairSync } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const identityDirectory = process.argv[2];
if (!identityDirectory) {
  console.error("Identity directory is required.");
  process.exit(2);
}

mkdirSync(identityDirectory, { recursive: true });
const privateKeyPath = join(identityDirectory, "extension-private-key.pem");
const publicKeyPath = join(identityDirectory, "extension-public-key.txt");

if (!existsSync(privateKeyPath)) {
  const generated = generateKeyPairSync("rsa", {
    modulusLength: 2048,
    publicKeyEncoding: { type: "spki", format: "der" },
    privateKeyEncoding: { type: "pkcs8", format: "pem" },
  });
  writeFileSync(privateKeyPath, generated.privateKey, { encoding: "ascii", mode: 0o600 });
}

const privateKey = createPrivateKey(readFileSync(privateKeyPath, "utf8"));
const publicDer = createPublicKey(privateKey).export({ type: "spki", format: "der" });
const publicKey = publicDer.toString("base64");
writeFileSync(publicKeyPath, `${publicKey}\n`, { encoding: "ascii" });

const digest = createHash("sha256").update(publicDer).digest();
const alphabet = "abcdefghijklmnop";
let extensionId = "";
for (const byte of digest.subarray(0, 16)) {
  extensionId += alphabet[byte >> 4] + alphabet[byte & 0x0f];
}

process.stdout.write(JSON.stringify({ publicKey, extensionId }));
