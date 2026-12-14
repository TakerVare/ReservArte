// @vitest-environment node
// Tests de la regla local reservarte/theming (RA-1an3cktfy37).
import { describe, it } from 'vitest';
import { RuleTester } from 'eslint';
import vueParser from 'vue-eslint-parser';
import plugin from '../theming.js';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const rule = plugin.rules.theming;
const ts = new RuleTester({ languageOptions: { ecmaVersion: 'latest', sourceType: 'module' } });
const vue = new RuleTester({
  languageOptions: { parser: vueParser, ecmaVersion: 'latest', sourceType: 'module' },
});

const sfc = (template, script = '') =>
  `<script setup>\n${script}\n</script>\n<template>\n${template}\n</template>\n`;

ts.run('theming en TypeScript', rule, {
  valid: [
    "const c = 'bg-primary text-primary-foreground';",
    "const c = 'hsl(var(--primary))';",
    "const sel = '#app';",
    '// #FFB6C1 en un comentario no cuenta\nconst a = 1;',
    "const c = 'text-muted-foreground border-border';",
  ],
  invalid: [
    { code: "const c = '#ff0000';", errors: [{ message: /Color literal «#ff0000»/ }] },
    { code: 'const c = `rgba(0, 0, 0, 0.5)`;', errors: [{ message: /«rgba\(0, 0, 0, 0\.5\)»/ }] },
    {
      code: "const c = 'p-2 bg-red-500';",
      errors: [{ message: /«bg-red-500».*\(destructive\).*«bg-destructive»/ }],
    },
    { code: "const c = 'text-gray-700';", errors: [{ message: /«text-muted-foreground»/ }] },
    { code: "const c = 'border-slate-200';", errors: [{ message: /«border-border»/ }] },
    { code: "const c = 'bg-white/80';", errors: [{ message: /«bg-white\/80»/ }] },
  ],
});

vue.run('theming en plantillas Vue', rule, {
  valid: [sfc('<!-- #FFB6C1 --><div class="bg-accent text-foreground" />')],
  invalid: [
    { code: sfc('<div class="bg-blue-600" />'), errors: [{ message: /«bg-blue-600»/ }] },
    { code: sfc(`<div :class="'text-zinc-500'" />`), errors: [{ message: /«text-zinc-500»/ }] },
    { code: sfc('<div style="color: #fff" />'), errors: [{ message: /«#fff»/ }] },
    {
      code: sfc(`<p class="font-['Inter']" />`),
      errors: [{ message: /Fuente literal «font-\['Inter'\]»/ }],
    },
  ],
});
