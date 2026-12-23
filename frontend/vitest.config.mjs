import { createRequire } from 'node:module';
import { join } from 'node:path';
import { defineConfig } from 'vitest/config';

// Vite cuts paths at "#", so in a folder like "C# Projects" it cannot load rxjs. Node can, so Node loads it here.
const root = join(process.cwd(), 'package.json');
const require = createRequire(root);
export default defineConfig({
  plugins: [{
    name: 'hash-in-path',
    enforce: 'pre',
    resolveId: (id) => (/^rxjs(\/|$)/.test(id) ? '\0' + id : null),
    load(id) {
      if (!id.startsWith('\0rxjs')) return null;
      const name = JSON.stringify(id.slice(1));
      return `import { createRequire } from 'node:module';
        export const { ${Object.keys(require(id.slice(1))).join(', ')} } = createRequire(${JSON.stringify(root)})(${name});`;
    },
  }],
});
