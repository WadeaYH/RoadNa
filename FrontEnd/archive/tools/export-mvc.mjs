// Copies the static frontend into the ASP.NET Core MVC project (BackEnd/RoadNa.Web) so both stay the same.
// Every page pages/<group>/<name>/<name>.html becomes Views/<Group>/<Name>.cshtml, served at /<group>/<name>,
// and its CSS and JS go to wwwroot/pages/<group>/<name>/. shared/ goes to wwwroot/shared/.
// Links between pages are rewritten to the MVC routes; nothing else in the pages changes.
// Run it again after changing the frontend:  node tools/export-mvc.mjs
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const FE = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const WEB = path.resolve(FE, "..", "BackEnd", "RoadNa.Web");
const GROUPS = ["account", "admin", "public", "resident", "team"];
const pascal = (s) => s.split("-").map((w) => w[0].toUpperCase() + w.slice(1)).join("");
const TEXT = new Set([".js", ".mjs", ".html"]);

// Links that work from any file: another page, shared files, the screen directory.
function rewriteCommon(s) {
  return s
    .replace(/(?:\.\.\/)+(account|admin|public|resident|team)\/([\w-]+)\/\2\.html/g, "/$1/$2")
    .replace(/(?:\.\.\/)+shared\//g, "/shared/")
    .replace(/(?:\.\.\/)+index\.html/g, "/directory");
}
// Links that only make sense inside one page's folder: a sibling page, the page itself, its own files.
function rewritePage(s, group, name) {
  return rewriteCommon(s)
    .replace(/(^|[^\w./])\.\.\/([\w-]+)\/\2\.html/g, `$1/${group}/$2`)
    .replace(/(^|[^\w/])\.\/([\w-]+)\.html/g, `$1/${group}/$2`)
    .replace(/(["'(])\.\/(?=[\w-]+\.(?:css|js)\b|assets\/)/g, `$1/pages/${group}/${name}/`);
}
const razor = (html) => "@{ Layout = null; }\n" + html.replace(/@/g, "@@");

function copyTree(from, to, transform) {
  fs.mkdirSync(to, { recursive: true });
  for (const entry of fs.readdirSync(from, { withFileTypes: true })) {
    const a = path.join(from, entry.name), b = path.join(to, entry.name);
    if (entry.isDirectory()) { copyTree(a, b, transform); continue; }
    const ext = path.extname(entry.name);
    if (TEXT.has(ext) && !a.includes(`${path.sep}vendor${path.sep}`)) fs.writeFileSync(b, transform(fs.readFileSync(a, "utf8"), a));
    else fs.copyFileSync(a, b);
  }
}

// 1. Shared files
copyTree(path.join(FE, "shared"), path.join(WEB, "wwwroot", "shared"), (s) => rewriteCommon(s));

// 2. Pages: the view, plus the page's own CSS, JS and assets
const routes = {};
for (const group of GROUPS) {
  for (const name of fs.readdirSync(path.join(FE, "pages", group))) {
    const dir = path.join(FE, "pages", group, name), html = path.join(dir, `${name}.html`);
    if (!fs.existsSync(html)) continue;
    const view = path.join(WEB, "Views", pascal(group), `${pascal(name)}.cshtml`);
    fs.mkdirSync(path.dirname(view), { recursive: true });
    fs.writeFileSync(view, razor(rewritePage(fs.readFileSync(html, "utf8"), group, name)));
    copyTree(dir, path.join(WEB, "wwwroot", "pages", group, name), (s, file) => (file.endsWith(".html") ? "" : rewritePage(s, group, name)));
    fs.rmSync(path.join(WEB, "wwwroot", "pages", group, name, `${name}.html`), { force: true });
    (routes[group] ||= []).push(name);
  }
}

// 3. The database design site (static, served as is at /database/database.html)
const DBDIR = path.resolve(FE, "..", "DataBase");
for (const f of ["database.html", "database.js", "database-data.js", "database.css"]) { fs.mkdirSync(path.join(WEB, "wwwroot", "database"), { recursive: true }); fs.copyFileSync(path.join(DBDIR, f), path.join(WEB, "wwwroot", "database", f)); }
copyTree(path.join(DBDIR, "assets"), path.join(WEB, "wwwroot", "database", "assets"), (s) => s);

// 4. The screen directory and the not-found page
const directory = fs.readFileSync(path.join(FE, "index.html"), "utf8")
  .replace(/\.\/pages\/(account|admin|public|resident|team)\/([\w-]+)\/\2\.html/g, "/$1/$2")
  .replace(/(["'])\.?\/?shared\//g, "$1/shared/")
  .replace(/\.\/database\//g, "/database/");
fs.mkdirSync(path.join(WEB, "Views", "Home"), { recursive: true });
fs.writeFileSync(path.join(WEB, "Views", "Home", "Directory.cshtml"), razor(directory));
const notFound = fs.readFileSync(path.join(FE, "404.html"), "utf8").replace(/\/pages\/(account|admin|public|resident|team)\/([\w-]+)\/\2\.html/g, "/$1/$2");
fs.writeFileSync(path.join(WEB, "Views", "Home", "NotFound.cshtml"), razor(notFound));

// 5. One controller per group: each action only returns its view
for (const [group, names] of Object.entries(routes)) {
  const actions = names.sort().map((n) => `    [HttpGet("${group}/${n}")]\n    public IActionResult ${pascal(n)}() => View();`).join("\n\n");
  const extra = group === "public" ? `    // The home page of the site.\n    [HttpGet("/")]\n    public IActionResult Home() => View("Landing");\n\n` : "";
  fs.writeFileSync(path.join(WEB, "Controllers", `${pascal(group)}Controller.cs`), `using Microsoft.AspNetCore.Mvc;

namespace RoadNa.Web.Controllers;

// ${pascal(group)} screens. Each action shows one view; data comes later from the ASP.NET backend.
// Generated by FrontEnd/tools/export-mvc.mjs: change the frontend and run it again rather than editing this file.
public class ${pascal(group)}Controller : Controller
{
${extra}${actions}
}
`.replace(/^/, () => { fs.mkdirSync(path.join(WEB, "Controllers"), { recursive: true }); return ""; }));
}
fs.writeFileSync(path.join(WEB, "Controllers", "HomeController.cs"), `using Microsoft.AspNetCore.Mvc;

namespace RoadNa.Web.Controllers;

// The screen directory (every preview screen in one list) and the page-not-found screen.
public class HomeController : Controller
{
    [HttpGet("directory")]
    public IActionResult Directory() => View();

    [Route("not-found")]
    [Route("error")]
    public IActionResult NotFound404() { Response.StatusCode = 404; return View("NotFound"); }
}
`);
console.log(`Exported ${Object.values(routes).flat().length} pages into ${path.relative(FE, WEB)}`);
