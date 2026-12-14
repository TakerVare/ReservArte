// Regla local de ESLint: theming por tokens (CLAUDE.md, «Theming»; fábrica local F1c, RA-1an3cktfy37).
// Ningún componente usa colores ni fuentes literales: siempre tokens CSS (`bg-primary` →
// `hsl(var(--primary))`), porque cada organización tiene su marca. Un color literal es un bug de
// arquitectura. Revisa cadenas del script, literales de plantilla y atributos estáticos de las
// plantillas Vue (class="…", style="…"); los comentarios no cuentan.

const PALETTE =
  'slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose';
const UTILITY =
  '(?:bg|text|border|ring|ring-offset|fill|stroke|from|via|to|outline|decoration|divide|placeholder|caret|accent|shadow)(?:-[trblxyse])?';

const CHECKS = [
  {
    id: 'palette',
    re: new RegExp(`(?<![\\w-])${UTILITY}-(${PALETTE})-(?:50|[1-9]00|950)(?:\\/\\d+)?(?![\\w-])`),
  },
  { id: 'blackWhite', re: new RegExp(`(?<![\\w-])${UTILITY}-(black|white)(?:\\/\\d+)?(?![\\w-])`) },
  { id: 'hex', re: /(?<![\w&])#(?:[0-9a-fA-F]{3,4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})(?![\w-])/ },
  { id: 'colorFunction', re: /\b(?:rgba?|hsla?|oklch|oklab|lab|lch|hwb)\(\s*[-\d.][^)]*\)?/ },
  { id: 'font', re: /font-family\s*:[^;"']*|(?<![\w-])font-\[[^\]]*\]?/ },
];

const NEUTRAL = new Set(['slate', 'gray', 'zinc', 'neutral', 'stone']);

// Token que se sugiere para cada familia de la paleta de Tailwind.
const SUGGESTION = {
  red: 'destructive',
  rose: 'destructive',
  pink: 'primary o accent',
  slate: 'muted, muted-foreground o border',
  gray: 'muted, muted-foreground o border',
  zinc: 'muted, muted-foreground o border',
  neutral: 'muted, muted-foreground o border',
  stone: 'muted, muted-foreground o border',
  black: 'foreground',
  white: 'background o primary-foreground',
};
const TOKENS =
  'primary, secondary, accent, highlight, destructive, muted, background, foreground, border, card, popover';

function message(check, match) {
  const found = match[0];
  switch (check.id) {
    case 'palette':
    case 'blackWhite': {
      const family = match[1];
      const utility = found.slice(0, found.indexOf(`-${family}`));
      let token = SUGGESTION[family] ?? 'primary, secondary, accent o highlight';
      if (NEUTRAL.has(family)) {
        if (utility.startsWith('text') || utility === 'placeholder') token = 'muted-foreground';
        else if (/^(border|divide|ring|outline)/.test(utility)) token = 'border';
        else token = 'muted';
      }
      const example = `${utility}-${token.split(/[ ,]/)[0]}`;
      return `Clase de la paleta de Tailwind «${found}»: usa un token de tema (${token}), p. ej. «${example}». Tokens: ${TOKENS} (tailwind.config.js).`;
    }
    case 'hex':
    case 'colorFunction':
      return `Color literal «${found}»: usa un token de tema (clases como bg-primary o text-muted-foreground, o hsl(var(--primary)) en estilos). Tokens: ${TOKENS} (tailwind.config.js).`;
    default:
      return `Fuente literal «${found}»: la fuente sale del tema (clase font-sans, que usa var(--font-sans)).`;
  }
}

function checkText(context, node, text) {
  if (typeof text !== 'string' || text.length === 0) return;
  for (const check of CHECKS) {
    const match = check.re.exec(text);
    if (match) context.report({ node, message: message(check, match) });
  }
}

/** @type {import('eslint').Rule.RuleModule} */
const theming = {
  meta: {
    type: 'problem',
    docs: { description: 'Prohíbe colores y fuentes literales: el theming va por tokens CSS.' },
    schema: [],
  },
  create(context) {
    const script = {
      Literal: (node) => checkText(context, node, node.value),
      TemplateElement: (node) => checkText(context, node, node.value.cooked ?? node.value.raw),
    };
    const services = context.sourceCode.parserServices;
    if (services?.defineTemplateBodyVisitor) {
      return services.defineTemplateBodyVisitor(
        { ...script, VLiteral: (node) => checkText(context, node, node.value) },
        script
      );
    }
    return script;
  },
};

export default { rules: { theming } };
