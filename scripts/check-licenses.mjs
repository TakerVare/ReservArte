#!/usr/bin/env node
// Comprobación de licencias de las dependencias (CLAUDE.md, «Dependencias»; fábrica local F1c,
// RA-1an3cktfy37). Sin dependencias y sin red: npm desde package-lock.json y NuGet desde la caché
// local (~/.nuget/packages o NUGET_PACKAGES), así que vale en el contenedor del agente.
//
// Uso: node scripts/check-licenses.mjs [npm|nuget|all]   (por defecto, all)
// La lista permitida está en scripts/licenses-allowed.json: licencias de producción, las que solo
// valen en desarrollo y excepciones por paquete y versión, con su motivo.
// NuGet necesita la solución restaurada (dotnet restore). Salida: 0 si todo está permitido;
// 1 si hay licencias no permitidas o desconocidas; 2 si el uso es incorrecto.
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { homedir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const ROOT = join(dirname(fileURLToPath(import.meta.url)), "..");
const allowed = JSON.parse(readFileSync(join(ROOT, "scripts/licenses-allowed.json"), "utf8"));
const target = process.argv[2] ?? "all";
if (!["npm", "nuget", "all"].includes(target)) {
  console.error(`check-licenses: objetivo desconocido «${target}» (npm, nuget o all)`);
  process.exit(2);
}

const PROD = new Set(allowed.produccion);
const DEV = new Set([...allowed.produccion, ...allowed.soloDesarrollo]);

/** Una expresión SPDX vale si alguna alternativa (OR) tiene todas sus partes (AND) permitidas. */
function expressionAllowed(expression, set) {
  const clean = expression.replace(/[()]/g, " ").trim();
  return clean
    .split(/\s+OR\s+/)
    .some((alt) => alt.split(/\s+AND\s+/).every((id) => set.has(id.trim().replace(/\+$/, ""))));
}

const problems = [];
let checked = 0;

function check(ecosystem, name, version, license, dev) {
  checked++;
  const key = `${name}@${version}`;
  if (allowed.excepciones[ecosystem]?.[key]) return;
  if (license && expressionAllowed(license, dev ? DEV : PROD)) return;
  problems.push(
    `${ecosystem.padEnd(5)} ${key}  licencia «${license ?? "desconocida"}»${dev ? " (desarrollo)" : ""}`,
  );
}

function checkNpm() {
  const lock = JSON.parse(readFileSync(join(ROOT, "reservarte-web/package-lock.json"), "utf8"));
  for (const [path, pkg] of Object.entries(lock.packages)) {
    if (!path) continue; // el propio proyecto
    const name = path.replace(/^.*node_modules\//, "");
    let license = pkg.license;
    if (!license) {
      // Algunos lockfiles no copian el campo: se lee del package.json instalado, si lo hay.
      const manifest = join(ROOT, "reservarte-web", path, "package.json");
      if (existsSync(manifest)) {
        const m = JSON.parse(readFileSync(manifest, "utf8"));
        license = typeof m.license === "string" ? m.license : m.license?.type;
      }
    }
    check("npm", name, pkg.version, license, Boolean(pkg.dev));
  }
}

function checkNuget() {
  const json = execFileSync(
    "dotnet",
    ["list", "ReservArte.sln", "package", "--include-transitive", "--format", "json"],
    { cwd: ROOT, encoding: "utf8", stdio: ["ignore", "pipe", "pipe"] },
  );
  const report = JSON.parse(json);
  const packages = new Map();
  for (const project of report.projects ?? []) {
    const dev = /[\\/]tests[\\/]/.test(project.path);
    for (const fw of project.frameworks ?? []) {
      for (const p of [...(fw.topLevelPackages ?? []), ...(fw.transitivePackages ?? [])]) {
        const key = `${p.id}@${p.resolvedVersion}`;
        // Un paquete que usa producción cuenta como producción aunque también lo usen los tests.
        packages.set(key, {
          id: p.id,
          version: p.resolvedVersion,
          dev: (packages.get(key)?.dev ?? true) && dev,
        });
      }
    }
  }
  const cache = process.env.NUGET_PACKAGES ?? join(homedir(), ".nuget", "packages");
  for (const { id, version, dev } of packages.values()) {
    const nuspec = join(
      cache,
      id.toLowerCase(),
      version.toLowerCase(),
      `${id.toLowerCase()}.nuspec`,
    );
    let license;
    if (existsSync(nuspec)) {
      license = /<license\s+type="expression">([^<]+)<\/license>/.exec(
        readFileSync(nuspec, "utf8"),
      )?.[1];
    }
    check("nuget", id, version, license, dev);
  }
}

if (target !== "nuget") checkNpm();
if (target !== "npm") checkNuget();

if (problems.length) {
  console.log(
    `LICENCIAS: FALLO · ${problems.length} de ${checked} paquetes sin licencia permitida:`,
  );
  for (const p of problems) console.log(`  ${p}`);
  console.log(
    "Arreglo: usa otro paquete con licencia permisiva. Si la licencia vale para uso comercial, añádela (o el\n" +
      "paquete@versión con su motivo) a scripts/licenses-allowed.json en un PR que revise Guillermo.",
  );
  process.exit(1);
}
console.log(`LICENCIAS: OK · ${checked} paquetes (${target})`);
