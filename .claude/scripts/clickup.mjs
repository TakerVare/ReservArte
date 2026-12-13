#!/usr/bin/env node
// Gestión de ClickUp de ReservArte sobre la API REST v2 (sustituye al conector MCP).
// Node 24, sin dependencias. Límite de la API: 100 peticiones por minuto y token, sin tope diario.
//
// Token personal (ClickUp → Settings → Apps → API Token), nunca en el repo. Se busca en:
//   1. la variable de entorno CLICKUP_TOKEN;
//   2. el fichero ~/.config/reservarte/clickup-token (una sola línea).
//
// Uso: node .claude/scripts/clickup.mjs <comando> [argumentos] [opciones]
//   lists                                   listas, IDs y estados válidos de cada una
//   tasks [--list l1,l2] [--status s1,s2] [--tag t1,t2] [--parent id] [--closed] [--json]
//                                           tareas (por defecto, abiertas de todas las listas;
//                                           con --tag, las que llevan todas esas etiquetas)
//   get <id> [--comments] [--json]          una tarea con descripción, subtareas y dependencias
//   status <estado> <id> [<id>...]          cambia el estado (valida que exista en la lista)
//   comment <id> (--text "..." | --file f)  añade un comentario
//   create --list l --name "..." [--parent id] [--desc "..." | --desc-file f]
//          [--estimate minutos] [--status s] [--tags t1,t2]
//                                           crea una tarea o subtarea (con --parent, en su lista)
//   tag <id> [--add t1,t2] [--remove t3]    pone o quita etiquetas (deben existir en el espacio)
//   tags [--create]                         etiquetas de cada espacio; con --create, crea las
//                                           de la fábrica local que falten (H-56)
//   depend <id> --on <id>                   <id> queda esperando a (waiting_on) --on
//   undepend <id> --on <id>                 quita esa dependencia
// Listas: backend, frontend, infra, docs, mobile (o su ID numérico). Separador de valores: coma.

import { readFileSync, existsSync } from 'node:fs';
import { homedir } from 'node:os';
import { join } from 'node:path';

const BASE = 'https://api.clickup.com/api/v2';
const LISTS = {
  backend: '901217806120',
  frontend: '901217806129',
  infra: '901217806144',
  docs: '901217806148',
  mobile: '901217806139',
};
const LIST_NAMES = Object.fromEntries(Object.entries(LISTS).map(([k, v]) => [v, k]));

// Etiquetas de la fábrica local (H-56, .claude/contexto/fabrica-local.md). Viven en cada espacio.
const FACTORY_TAGS = {
  'agente-listo': 'Atómica y lista: la fábrica puede cogerla',
  'agente-en-curso': 'La fábrica la está ejecutando',
  'agente-fallido': 'La fábrica falló: la revisa Claude o Guillermo',
  'ejecutor-local': 'La ejecuta el modelo local',
  'ejecutor-claude': 'La ejecuta Claude (diseño, seguridad, migraciones, varias capas)',
  humano: 'La hace Guillermo (consolas, cuentas, trámites)',
  'decision-tecnica': 'Decisión técnica: a los 3 días sin respuesta se aplica la recomendación',
  'decision-producto': 'Decisión de producto: siempre espera a Guillermo',
  'fusion-manual': 'Su PR nunca se fusiona solo',
};

function fail(msg, code = 1) {
  console.error(`clickup: ${msg}`);
  process.exit(code);
}

function loadToken() {
  if (process.env.CLICKUP_TOKEN) return process.env.CLICKUP_TOKEN.trim();
  const file = join(homedir(), '.config', 'reservarte', 'clickup-token');
  if (existsSync(file)) return readFileSync(file, 'utf8').trim();
  fail('falta el token: define CLICKUP_TOKEN o crea ~/.config/reservarte/clickup-token');
}

const TOKEN = loadToken();
let lastRemaining = null;

async function api(method, path, body) {
  for (let attempt = 0; attempt < 2; attempt++) {
    const res = await fetch(BASE + path, {
      method,
      headers: { Authorization: TOKEN, 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    lastRemaining = res.headers.get('x-ratelimit-remaining');
    if (res.status === 429 && attempt === 0) {
      const reset = Number(res.headers.get('x-ratelimit-reset')) * 1000;
      const wait = Math.min(Math.max(reset - Date.now(), 1000), 65000);
      console.error(`clickup: límite por minuto alcanzado, espero ${Math.ceil(wait / 1000)} s`);
      await new Promise((r) => setTimeout(r, wait));
      continue;
    }
    const text = await res.text();
    const data = text ? JSON.parse(text) : {};
    if (!res.ok) fail(`${method} ${path} → HTTP ${res.status} ${data.err ?? text} (${data.ECODE ?? ''})`);
    return data;
  }
}

// --- argumentos ---------------------------------------------------------------
function parseArgs(argv) {
  const pos = [];
  const opt = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a.startsWith('--')) {
      const key = a.slice(2);
      const next = argv[i + 1];
      if (next === undefined || next.startsWith('--')) opt[key] = true;
      else { opt[key] = next; i++; }
    } else pos.push(a);
  }
  return { pos, opt };
}

const csv = (v) => (typeof v === 'string' ? v.split(',').map((s) => s.trim()).filter(Boolean) : []);

function listId(nameOrId) {
  const key = String(nameOrId).toLowerCase();
  if (LISTS[key]) return LISTS[key];
  if (/^\d+$/.test(key)) return key;
  fail(`lista desconocida «${nameOrId}» (usa ${Object.keys(LISTS).join(', ')} o un ID)`);
}

// --- utilidades ----------------------------------------------------------------
const statusCache = new Map();
async function listStatuses(id) {
  if (!statusCache.has(id)) {
    const list = await api('GET', `/list/${id}`);
    statusCache.set(id, (list.statuses ?? []).map((s) => s.status));
  }
  return statusCache.get(id);
}

function fmtDate(ms) {
  return ms ? new Date(Number(ms)).toISOString().slice(0, 10) : '';
}

function summary(t) {
  return {
    id: t.id,
    name: t.name,
    status: t.status?.status,
    list: LIST_NAMES[t.list?.id] ?? t.list?.id,
    parent: t.parent ?? null,
    priority: t.priority?.priority ?? null,
    time_estimate_min: t.time_estimate ? Math.round(t.time_estimate / 60000) : null,
    due_date: fmtDate(t.due_date) || null,
    date_created: fmtDate(t.date_created),
    date_updated: fmtDate(t.date_updated),
    date_done: fmtDate(t.date_done) || null,
    waiting_on: (t.dependencies ?? []).filter((d) => d.task_id === t.id).map((d) => d.depends_on),
    tags: (t.tags ?? []).map((x) => x.name),
    url: t.url,
  };
}

function line(s) {
  const extra = [
    s.parent ? `padre ${s.parent}` : '',
    s.waiting_on.length ? `espera a ${s.waiting_on.join(',')}` : '',
    s.tags.length ? `#${s.tags.join(' #')}` : '',
  ]
    .filter(Boolean).join('; ');
  return `${s.id}  [${s.status}]  ${s.list}  ${s.name}${extra ? `  (${extra})` : ''}`;
}

async function fetchList(id, { statuses, closed, tags = [] }) {
  const out = [];
  for (let page = 0; ; page++) {
    const q = new URLSearchParams({ subtasks: 'true', page: String(page) });
    if (closed || statuses.length) q.set('include_closed', 'true');
    for (const s of statuses) q.append('statuses[]', s);
    for (const t of tags) q.append('tags[]', t);
    const data = await api('GET', `/list/${id}/task?${q}`);
    out.push(...data.tasks);
    if (data.last_page !== false || data.tasks.length === 0) break;
  }
  return out;
}

// --- comandos ---------------------------------------------------------------------
const commands = {
  async lists() {
    for (const [name, id] of Object.entries(LISTS)) {
      console.log(`${name.padEnd(9)} ${id}  ${(await listStatuses(id)).join(' | ')}`);
    }
  },

  async tasks({ opt }) {
    const ids = opt.list ? csv(opt.list).map(listId) : Object.values(LISTS);
    const statuses = csv(opt.status);
    let all = [];
    const tags = csv(opt.tag);
    for (const id of ids) all.push(...(await fetchList(id, { statuses, closed: !!opt.closed, tags })));
    if (opt.parent) all = all.filter((t) => t.parent === opt.parent);
    // La API devuelve las que llevan alguna de las etiquetas: aquí se exigen todas.
    if (tags.length) all = all.filter((t) => tags.every((n) => (t.tags ?? []).some((x) => x.name === n)));
    const rows = all.map(summary);
    if (opt.json) console.log(JSON.stringify(rows, null, 2));
    else {
      rows.forEach((r) => console.log(line(r)));
      console.log(`— ${rows.length} ${rows.length === 1 ? 'tarea' : 'tareas'}`);
    }
  },

  async get({ pos, opt }) {
    const id = pos[0] ?? fail('uso: get <id>');
    const t = await api('GET', `/task/${id}?include_subtasks=true&include_markdown_description=true`);
    const s = summary(t);
    const subtasks = (t.subtasks ?? []).map((x) => ({ id: x.id, name: x.name, status: x.status?.status }));
    const blocking = (t.dependencies ?? []).filter((d) => d.depends_on === t.id).map((d) => d.task_id);
    let comments = [];
    if (opt.comments) {
      const c = await api('GET', `/task/${id}/comment`);
      comments = (c.comments ?? []).map((x) => ({ date: fmtDate(x.date), user: x.user?.username, text: x.comment_text }));
    }
    if (opt.json) {
      console.log(JSON.stringify({ ...s, blocking, subtasks, description: t.markdown_description ?? t.description, comments }, null, 2));
      return;
    }
    console.log(line(s));
    console.log(`url: ${s.url}  ·  creada ${s.date_created}  ·  actualizada ${s.date_updated}` +
      (s.time_estimate_min ? `  ·  estimación ${s.time_estimate_min} min` : '') + (s.due_date ? `  ·  fecha ${s.due_date}` : ''));
    if (blocking.length) console.log(`bloquea a: ${blocking.join(', ')}`);
    if (subtasks.length) {
      console.log('subtareas:');
      subtasks.forEach((x) => console.log(`  ${x.id}  [${x.status}]  ${x.name}`));
    }
    console.log('\n' + (t.markdown_description || t.description || '(sin descripción)'));
    if (comments.length) {
      console.log('\ncomentarios:');
      comments.forEach((c) => console.log(`- ${c.date} ${c.user}: ${c.text.trim()}`));
    }
  },

  async status({ pos }) {
    const [target, ...ids] = pos;
    if (!target || !ids.length) fail('uso: status <estado> <id> [<id>...]');
    for (const id of ids) {
      const t = await api('GET', `/task/${id}`);
      const valid = await listStatuses(t.list.id);
      if (!valid.includes(target)) {
        fail(`«${target}» no existe en la lista ${LIST_NAMES[t.list.id] ?? t.list.id} (válidos: ${valid.join(', ')})`);
      }
      const before = t.status.status;
      const after = await api('PUT', `/task/${id}`, { status: target });
      console.log(`${id}  ${before} → ${after.status.status}  ${t.name}`);
    }
  },

  async comment({ pos, opt }) {
    const id = pos[0] ?? fail('uso: comment <id> (--text "..." | --file f)');
    const text = opt.file ? readFileSync(opt.file, 'utf8') : opt.text;
    if (!text || text === true) fail('falta --text o --file');
    const r = await api('POST', `/task/${id}/comment`, { comment_text: text, notify_all: false });
    console.log(`comentario ${r.id} añadido a ${id}`);
  },

  async create({ opt }) {
    if (!opt.name || opt.name === true) fail('falta --name');
    let list;
    if (opt.parent) list = (await api('GET', `/task/${opt.parent}`)).list.id;
    else if (opt.list) list = listId(opt.list);
    else fail('falta --list (o --parent)');
    if (opt.list && opt.parent && listId(opt.list) !== list) {
      fail(`la subtarea debe ir en la lista del padre (${LIST_NAMES[list] ?? list})`);
    }
    const body = { name: opt.name };
    if (opt.parent) body.parent = opt.parent;
    const desc = opt['desc-file'] ? readFileSync(opt['desc-file'], 'utf8') : opt.desc;
    if (desc && desc !== true) body.markdown_content = desc;
    if (opt.estimate) body.time_estimate = Number(opt.estimate) * 60000;
    if (opt.status) {
      const valid = await listStatuses(list);
      if (!valid.includes(opt.status)) fail(`«${opt.status}» no existe en esa lista (válidos: ${valid.join(', ')})`);
      body.status = opt.status;
    }
    if (opt.tags) body.tags = csv(opt.tags);
    const t = await api('POST', `/list/${list}/task`, body);
    console.log(line(summary(t)));
    console.log(`url: ${t.url}`);
  },

  async depend({ pos, opt }) {
    const id = pos[0];
    if (!id || !opt.on || opt.on === true) fail('uso: depend <id> --on <id>');
    await api('POST', `/task/${id}/dependency`, { depends_on: opt.on });
    console.log(`${id} espera ahora a ${opt.on}`);
  },

  async tag({ pos, opt }) {
    const id = pos[0];
    const add = csv(opt.add);
    const remove = csv(opt.remove);
    if (!id || (!add.length && !remove.length)) fail('uso: tag <id> [--add t1,t2] [--remove t3]');
    const t = await api('GET', `/task/${id}`);
    const space = (await api('GET', `/list/${t.list.id}`)).space.id;
    const existing = new Set((await api('GET', `/space/${space}/tag`)).tags.map((x) => x.name));
    const missing = add.filter((n) => !existing.has(n));
    if (missing.length) fail(`no existen en el espacio: ${missing.join(', ')} (créalas con «tags --create»)`);
    for (const n of add) await api('POST', `/task/${id}/tag/${encodeURIComponent(n)}`);
    for (const n of remove) await api('DELETE', `/task/${id}/tag/${encodeURIComponent(n)}`);
    const after = await api('GET', `/task/${id}`);
    console.log(line(summary(after)));
  },

  async tags({ opt }) {
    const spaces = new Map();
    for (const [name, id] of Object.entries(LISTS)) {
      const sp = (await api('GET', `/list/${id}`)).space.id;
      spaces.set(sp, [...(spaces.get(sp) ?? []), name]);
    }
    for (const [sp, lists] of spaces) {
      let names = (await api('GET', `/space/${sp}/tag`)).tags.map((x) => x.name);
      if (opt.create) {
        for (const n of Object.keys(FACTORY_TAGS).filter((x) => !names.includes(x))) {
          await api('POST', `/space/${sp}/tag`, { tag: { name: n, tag_fg: '#ffffff', tag_bg: '#7b68ee' } });
          console.log(`creada «${n}» en el espacio ${sp}`);
        }
        names = (await api('GET', `/space/${sp}/tag`)).tags.map((x) => x.name);
      }
      console.log(`espacio ${sp} (${lists.join(', ')}):`);
      for (const n of names.sort()) console.log(`  ${n}${FACTORY_TAGS[n] ? `  — ${FACTORY_TAGS[n]}` : ''}`);
      const missing = Object.keys(FACTORY_TAGS).filter((x) => !names.includes(x));
      if (missing.length) console.log(`  faltan de la fábrica: ${missing.join(', ')}`);
    }
  },

  async undepend({ pos, opt }) {
    const id = pos[0];
    if (!id || !opt.on || opt.on === true) fail('uso: undepend <id> --on <id>');
    await api('DELETE', `/task/${id}/dependency?depends_on=${encodeURIComponent(opt.on)}`);
    console.log(`${id} ya no espera a ${opt.on}`);
  },
};

const [cmd, ...rest] = process.argv.slice(2);
if (!cmd || !commands[cmd]) {
  const src = readFileSync(new URL(import.meta.url), 'utf8');
  const lines = src.split('\n').slice(1);
  const header = lines.slice(0, lines.findIndex((l) => !l.startsWith('//')));
  console.log(header.map((l) => l.slice(3)).join('\n'));
  process.exit(cmd ? 1 : 0);
}
await commands[cmd](parseArgs(rest));
if (lastRemaining !== null && Number(lastRemaining) < 20) {
  console.error(`clickup: quedan ${lastRemaining} peticiones en este minuto`);
}
