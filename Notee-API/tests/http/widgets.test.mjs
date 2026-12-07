// Widget contextual da nota (ADR-048): estimativa, confirmação, simulação, isolamento, fixar/dispensar e "stale".
// Nenhum provedor real é chamado: sem consentimento a API usa a simulação local (Fake).
// Rode com Widgets__Verify=false (como no CI) para Open Library/Wikidata não serem consultados.
import { blocks, call, newUser, ok, summary } from './lib.mjs';

const t = await newUser('wid');
const other = await newUser('wid-other');

const history = 'A Primeira Guerra começou em 1914. O armistício foi assinado em 1918. Em 1939 começou a Segunda Guerra Mundial.';
const note = (await call(t, 'POST', '/notes', { title: 'Guerras mundiais', content: blocks(history) })).json;

ok((await call(t, 'GET', `/notes/${note.id}/widget`)).status === 204, 'nota sem widget -> 204');

let r = await call(t, 'POST', `/notes/${note.id}/widget/estimate`, {});
ok(r.status === 200 && r.json.provider === 'fake' && r.json.consentGiven === false && r.json.estimatedCostUsd === 0, 'estimativa sem consentimento usa simulação sem custo');
ok(r.json.estimatedInputTokens > 0 && r.json.maxPerHour >= 1 && r.json.hasPinned === false, 'estimativa informa tokens, cota e se há widget fixado');

ok((await call(t, 'POST', `/notes/${note.id}/widget`, {})).status === 400, 'sem confirmação -> 400');

r = await call(t, 'POST', `/notes/${note.id}/widget`, { confirm: true });
const w = r.json?.widget;
ok(r.status === 200 && r.json.kind === 'timeline' && w?.status === 'suggested', 'gera linha do tempo sugerida (simulação)');
ok(JSON.stringify(w?.items.map(i => i.year)) === JSON.stringify([1914, 1918, 1939]), 'itens da linha do tempo em ordem');
ok(w?.items.every(i => i.verified === false && !i.url), 'sem conferência: nada marcado como conferido nem com link');
ok(w?.stale === false && r.json.costUsd === 0, 'widget atual e sem custo');

const after = (await call(t, 'GET', `/notes/${note.id}`)).json;
ok(after.version === note.version, 'gerar widget não altera a nota');

ok((await call(other, 'GET', `/notes/${note.id}/widget`)).status === 404, 'widget de nota alheia -> 404');
ok((await call(other, 'POST', `/notes/${note.id}/widget`, { confirm: true })).status === 404, 'gerar em nota alheia -> 404');
ok((await call(other, 'POST', `/widgets/${w.id}/pin`, {})).status === 404, 'fixar widget alheio -> 404');

r = await call(t, 'POST', `/widgets/${w.id}/pin`, {});
ok(r.status === 200 && r.json.status === 'pinned', 'fixar');
r = await call(t, 'POST', `/notes/${note.id}/widget`, { confirm: true });
ok(r.status === 409 && r.json?.code === 'WidgetPinned', 'gerar com widget fixado exige replace -> 409');
r = await call(t, 'POST', `/notes/${note.id}/widget`, { confirm: true, replace: true });
const w2 = r.json?.widget;
ok(r.status === 200 && w2.id !== w.id, 'replace=true substitui o fixado');
ok((await call(t, 'GET', `/notes/${note.id}/widget`)).json?.id === w2.id, 'só um widget ativo por nota');

await call(t, 'PUT', `/notes/${note.id}`, { title: note.title, content: blocks(history + ' Fim.'), expectedVersion: note.version, tagIds: [] });
ok((await call(t, 'GET', `/notes/${note.id}/widget`)).json?.stale === true, 'nota editada -> widget stale');

r = await call(t, 'POST', `/widgets/${w2.id}/dismiss`, {});
ok(r.status === 200 && r.json.status === 'dismissed', 'dispensar');
ok((await call(t, 'GET', `/notes/${note.id}/widget`)).status === 204, 'dispensado some');
ok((await call(t, 'POST', `/widgets/${w2.id}/pin`, {})).status === 400, 'dispensado não pode ser fixado');

const short = (await call(t, 'POST', '/notes', { title: 'Curta', content: blocks('oi') })).json;
ok((await call(t, 'POST', `/notes/${short.id}/widget/estimate`, {})).status === 400, 'nota curta demais -> 400');

const plain = (await call(t, 'POST', '/notes', { title: 'Sem tema', content: blocks('Um texto qualquer sem anos nem termos que se repetem bastante aqui.') })).json;
r = await call(t, 'POST', `/notes/${plain.id}/widget`, { confirm: true });
ok(r.status === 200 && r.json.kind === 'none' && r.json.widget === null, 'nenhum tipo se encaixa -> kind none, nada salvo');

await call(t, 'POST', `/notes/${note.id}/trash`, {});
ok((await call(t, 'POST', `/notes/${note.id}/widget`, { confirm: true })).status === 400, 'nota na lixeira -> 400');

// Modo automático (precisa de Widgets__AutoPollSeconds=1 e Widgets__AutoDelaySeconds=0, como no CI).
const longText = Array.from({ length: 8 }, (_, i) => `Em ${1900 + i * 10} aconteceu um marco importante da história do país, com mudanças sociais e econômicas.`).join(' ');
const sleep = ms => new Promise(res => setTimeout(res, ms));
const waitWidget = async (token, noteId, tries = 12) => {
  for (let i = 0; i < tries; i++) {
    const res = await call(token, 'GET', `/notes/${noteId}/widget`);
    if (res.status === 200) return res;
    await sleep(500);
  }
  return null;
};

const off = await newUser('wid-auto-off');
const offNote = (await call(off, 'POST', '/notes', { title: 'Sem automático', content: blocks(longText) })).json;
ok((await call(off, 'GET', '/me/preferences')).json?.autoWidget === false, 'automático vem desligado');
ok((await waitWidget(off, offNote.id, 6)) === null, 'automático desligado não gera nada');

const on = await newUser('wid-auto-on');
const prefs = (await call(on, 'GET', '/me/preferences')).json;
r = await call(on, 'PATCH', '/me/preferences', { expectedVersion: prefs.version, autoWidget: true });
ok(r.status === 200 && r.json.autoWidget === true, 'ligar automático nas preferências');
const onNote = (await call(on, 'POST', '/notes', { title: 'Com automático', content: blocks(longText) })).json;
const auto = await waitWidget(on, onNote.id);
ok(auto?.json?.kind === 'timeline' && auto.json.status === 'suggested', 'automático gera widget sugerido depois de salvar');
const pinnedAuto = await call(on, 'POST', `/widgets/${auto?.json?.id}/pin`, {});
await call(on, 'PUT', `/notes/${onNote.id}`, { title: onNote.title, content: blocks(`${longText} ${longText}`), expectedVersion: onNote.version, tagIds: [] });
await sleep(3000);
ok(pinnedAuto.status === 200 && (await call(on, 'GET', `/notes/${onNote.id}/widget`)).json?.id === auto?.json?.id, 'automático não substitui widget fixado');

process.exit(summary('widgets') ? 1 : 0);
