import assert from "node:assert/strict";
import { setTimeout as wait } from "node:timers/promises";

const base = new URL(process.argv[2] || "http://127.0.0.1:3000");
const request = (path, options) => fetch(new URL(path, base), {
  signal: AbortSignal.timeout(8000), redirect: "error", ...options,
});
for (let i = 0; i < 40; i++) {
  if (await request("/api/health").then(r => r.ok, () => false)) break;
  await wait(500);
}
assert.deepEqual(await (await request("/api/health")).json(), { status: "ready", mode: "demo" });
const home = await request("/");
assert.equal(home.status, 200);
const script = (await home.text()).match(/src="(\/_next\/static\/[^"]+\.js[^"]*)"/);
assert(script, "Missing Next.js assets");
assert.equal((await request(script[1])).status, 200);
const post = (path, data = {}, cookie) => request("/api/v1/" + path, {
  method: "POST", body: JSON.stringify(data),
  headers: { "X-Store-Demo": "1", "Content-Type": "application/json", ...(cookie ? { cookie } : {}) },
});
assert.equal((await post("store/start")).status, 404);
const first = await post("demo/start");
assert.equal(first.status, 200);
const header = first.headers.get("set-cookie");
for (const flag of ["Secure", "HttpOnly", "SameSite=Strict"]) assert(header.toLowerCase().includes(flag.toLowerCase()));
const cookie = header.split(";")[0];
const { version, items } = await first.json();
const { sku, stock } = items[0];
const sale = await post("demo/sales", { version, lines: [{sku, quantity: 1}] }, cookie);
assert.equal(sale.status, 200);
assert.equal((await sale.json()).items[0].stock, stock - 1);
const other = await (await post("demo/start")).json();
assert.equal(other.items[0].stock, stock);
assert.equal(other.invoices.length, 0);
console.log("Ready: assets, API, secure cookies, demo sale, session isolation, SQL routes disabled.");
