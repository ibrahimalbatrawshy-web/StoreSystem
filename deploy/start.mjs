import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const port = Number(process.env.PORT || 3000);
if (!Number.isInteger(port) || port < 1 || port > 65535 || port === 5186)
  throw new Error("Invalid public PORT");
if (process.argv[2] === "--health") {
  const result = await fetch(`http://127.0.0.1:${port}/api/health`, {
    signal: AbortSignal.timeout(3500),
  });
  const body = await result.json();
  process.exit(result.ok && body.status === "ready" && body.mode === "demo" ? 0 : 1);
}
if (process.env.STORE_WEB_SQL?.trim())
  throw new Error("Remove STORE_WEB_SQL from the public service");

const children = new Set();
let closing = false;
function stop(code) {
  if (closing) return;
  closing = true;
  process.exitCode = code;
  for (const child of children) child.kill("SIGTERM");
  setTimeout(() => {
    for (const child of children) child.kill("SIGKILL");
  }, 8000).unref();
}
function run(folder, command, args) {
  const child = spawn(command, args, {
    cwd: fileURLToPath(new URL(folder, import.meta.url)),
    stdio: "inherit",
    env: { ...process.env, PUBLIC_DEMO: "true", DEMO_API_PORT: "5186",
      HOSTNAME: process.env.DEMO_BIND || "0.0.0.0", PORT: String(port), ASPNETCORE_ENVIRONMENT: "Production" },
  });
  children.add(child);
  child.once("error", (error) => { console.error(error); stop(1); });
  child.once("close", () => { children.delete(child); stop(1); });
}
process.on("SIGINT", () => stop(0));
process.on("SIGTERM", () => stop(0));
run("./api/", "dotnet", ["StoreManagement.API.dll"]);
run("./web/", process.execPath, ["server.js"]);
