// Fails when a text used by the screens, or an error code the API can answer, is missing in either language.
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const root = join(import.meta.dirname, '..');
const read = (path) => readFileSync(join(root, path), 'utf8');
const files = (dir, end) => readdirSync(join(root, dir), { recursive: true }).filter((f) => end.test(f)).map((f) => read(join(dir, f)));
const en = JSON.parse(read('public/i18n/en.json')), ar = JSON.parse(read('public/i18n/ar.json'));
const problems = [];

for (const key of new Set([...Object.keys(en), ...Object.keys(ar)])) {
  if (!en[key]?.trim() || !ar[key]?.trim()) problems.push(`missing in one language: ${key}`);
  const names = (text) => [...(text ?? '').matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort().join();
  if (names(en[key]) !== names(ar[key])) problems.push(`different placeholders: ${key}`);
}

const used = new Set();
for (const code of files('src/app', /(?<!spec)\.(ts|html)$/)) {
  for (const call of code.matchAll(/\bt\(/g)) {
    let depth = 1, end = call.index + 2;
    while (depth && end < code.length) { const c = code[end++]; depth += c === '(' ? 1 : c === ')' ? -1 : 0; }
    // Literals that are compared, joined or listed as arguments are not keys themselves.
    const args = code.slice(call.index + 2, end - 1).replace(/\{[^}]*\}/g, '').replace(/[=!]==?\s*'[^']*'/g, '').replace(/'[^']*\.'\s*\+/g, '').replace(/can\('[^']*'\)|\['[^']*'\]|\+ '\.[^']*'/g, '');
    for (const [, key] of args.matchAll(/'([^']+)'/g)) used.add(key);
  }
  for (const [, key] of code.matchAll(/(?:label|title|message|action): '([a-z][\w.]*)'/g)) used.add(key);
  for (const [, key] of code.matchAll(/toasts\.show\('([^']+)'/g)) used.add(key);
}
const backend = join(root, '../backend/src');
if (existsSync(backend)) for (const code of files('../backend/src', /\.cs$/)) {
  for (const [, key] of code.matchAll(/(?:Error|new|Conflict|SaveAsync)\("([a-z_]+\.[a-z_]+|changed_by_other)"/g)) used.add('error.' + key);
  for (const [, what] of code.matchAll(/NotFound\("([a-z]+)"\)/g)) used.add(`error.${what}.not_found`);
}
for (const key of used) if (!(key in en)) problems.push(`used but not translated: ${key}`);

console.log(problems.length ? problems.join('\n') : `${Object.keys(en).length} texts, ${used.size} used directly, all translated`);
process.exitCode = problems.length ? 1 : 0;
