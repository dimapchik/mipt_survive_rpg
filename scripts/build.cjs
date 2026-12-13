'use strict';
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '..');
const output = path.join(root, 'dist', 'mipt-survive-rpg');
// Copy an explicit allowlist; never package .git, local saves, or test reports.
const files = ['index.html', 'src/content.js', 'src/core.js', 'src/game.js', 'src/style.css', 'README.md', 'docs/production-pipeline.md', 'docs/defense-brief.html', 'docs/playtest.md', 'docs/qa.md', 'docs/source-mapping.md'];
for (const file of files) {
  const target = path.join(output, file);
  fs.mkdirSync(path.dirname(target), { recursive: true });
  fs.copyFileSync(path.join(root, file === 'README.md' ? 'docs/legacy-browser-readme.md' : file), target);
}
console.log(`Portable build: ${output}\nOpen index.html. No network, installation, or server required.`);
