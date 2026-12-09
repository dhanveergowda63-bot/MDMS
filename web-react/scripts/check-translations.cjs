// Lists English UI texts that are missing from the Hindi or Kannada dictionary.
//   npm run i18n:check
// It reads every string and JSX text in src/ (with the TypeScript parser), skips code-only
// strings (class names, ids, imports...), and compares the rest with
// src/shared/i18n/translations/hi.ts and kn.ts. A missing text still works: it shows in English.
const fs = require("fs");
const path = require("path");
const ts = require("typescript");

const SRC = path.join(__dirname, "..", "src");
const DICTS = ["hi", "kn"];
// Not UI text: developer errors, sample data, file names.
const IGNORE = [
  /must be used inside|needs a signed-in user|Summary not loaded|^No meter$|Zone pages need/,
  /@example\.com$|^Asha Rao$|^PasswordField$|^Input$|^Content-Type$|^application\/json$|^Rs\.$/,
  /^translate\(|^MDMS-|^Saving to the server comes in Phase 2\.$/,
  /^(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)$/,
  // Only used in exported CSV/PDF files, which stay in English.
  /^(Installed|Last reading \(kWh\)|Last reading at|none \(all entries\))$/,
];
const SKIP_FILE = /(services[\\/]api|query\.ts|[Pp]df\.ts|Export\.ts|download\.ts|routes\.tsx|[\\/]types[\\/]|refresh\.ts|session\.ts|idle\.ts|redirect\.ts|AuthProvider|chartTheme|geography|meterMapStatus|Service\.ts|useApi|useTableState|useForm|useLocalisation|main\.tsx|App\.tsx|[\\/]i18n[\\/])/;
const SKIP_ATTR = new Set(["className", "type", "role", "variant", "size", "tone", "autoComplete", "inputMode", "name", "key", "xKey", "id", "htmlFor", "to", "step", "height", "accept", "form", "position", "viewBox", "fill", "stroke", "d", "preserveAspectRatio", "align", "lang", "maxWidth", "value", "min", "max", "strokeDasharray"]);
const SKIP_PROP = new Set(["key", "field", "direction", "value", "id", "kind", "urlPrefix", "xKey", "color", "status", "align", "position", "to", "role", "zoneId", "method", "sort", "fill", "stroke", "maxWidth"]);
const SKIP_CALL = /(get|set|has|delete|startsWith|includes|querySelector\w*|addEventListener|removeEventListener|setFilter|setField|getItem|setItem|matchMedia|useState|navigate|setStage|split|join|replace|padStart|slice|toLocaleString|format\w*|Date|downloadTextFile|recordExport|setParams|setTab|setRange|setGranularity|setMeterStatus|setCustomerStatus|setZoneStatus|getElementById|run|generate|exportLogs|createElement)$/;

function files(dir, out = []) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) files(p, out);
    else if (/\.tsx?$/.test(e.name) && !e.name.endsWith(".d.ts")) out.push(p);
  }
  return out;
}

function parse(file) {
  return ts.createSourceFile(file, fs.readFileSync(file, "utf8"), ts.ScriptTarget.Latest, true,
    file.endsWith("x") ? ts.ScriptKind.TSX : ts.ScriptKind.TS);
}

function uiTexts() {
  const found = new Map();
  const add = (text, file) => {
    const s = text.replace(/\s+/g, " ").trim();
    if (!s || IGNORE.some((re) => re.test(s))) return;
    if (!found.has(s)) found.set(s, path.relative(SRC, file));
  };
  for (const file of files(SRC)) {
    if (SKIP_FILE.test(file)) continue;
    const visit = (n) => {
      if (ts.isImportDeclaration(n) || ts.isExportDeclaration(n) || ts.isLiteralTypeNode(n)) return;
      if (ts.isStringLiteral(n) || ts.isNoSubstitutionTemplateLiteral(n)) {
        const p = n.parent;
        const skip =
          (ts.isJsxAttribute(p) && SKIP_ATTR.has(p.name.getText())) ||
          (ts.isPropertyAssignment(p) && p.initializer === n && SKIP_PROP.has(p.name.getText())) ||
          (ts.isBinaryExpression(p) && [ts.SyntaxKind.EqualsEqualsEqualsToken, ts.SyntaxKind.ExclamationEqualsEqualsToken].includes(p.operatorToken.kind)) ||
          ts.isCaseClause(p) || ts.isElementAccessExpression(p) ||
          (ts.isCallExpression(p) && SKIP_CALL.test(p.expression.getText()));
        const s = n.text;
        if (!skip && /[A-Za-z]{2}/.test(s) && !/^[a-z][\w.-]*$/.test(s) && !/--|__/.test(s) &&
          !/^(\/|https?:|#|var\(|\(|M-\d|\+91|\d|[A-Z]{2,5}$|[A-Z][a-z]+\/[A-Za-z_]+$|YYYY|text\/|[a-z]+@)/.test(s))
          add(s, file);
      }
      if (ts.isJsxText(n) && /[A-Za-z]{2}/.test(n.text)) add(n.text, file);
      ts.forEachChild(n, visit);
    };
    visit(parse(file));
  }
  return found;
}

function dictionaryKeys(lang) {
  const file = path.join(SRC, "shared", "i18n", "translations", `${lang}.ts`);
  const keys = new Set();
  const visit = (n) => {
    if (ts.isPropertyAssignment(n) && ts.isStringLiteral(n.name)) keys.add(n.name.text);
    ts.forEachChild(n, visit);
  };
  visit(parse(file));
  return keys;
}

const texts = uiTexts();
let missingTotal = 0;
for (const lang of DICTS) {
  const keys = dictionaryKeys(lang);
  const missing = [...texts].filter(([text]) => !keys.has(text));
  missingTotal += missing.length;
  console.log(`\n${lang}: ${missing.length} missing of ${texts.size} texts`);
  for (const [text, file] of missing) console.log(`  "${text}"  (${file})`);
}
const [hi, kn] = DICTS.map(dictionaryKeys);
const onlyOne = [...hi].filter((k) => !kn.has(k)).concat([...kn].filter((k) => !hi.has(k)));
if (onlyOne.length) console.log(`\nIn one dictionary only: ${onlyOne.map((k) => `"${k}"`).join(", ")}`);
console.log(missingTotal ? "\nAdd the texts above to both dictionaries." : "\nAll texts are translated.");
