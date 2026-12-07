import test from 'node:test';
import assert from 'node:assert/strict';
import {
  formatPeriod,
  formatYear,
  generationError,
  isStale,
  kindMeta,
  lifeSpan,
  osmUrl,
  readCollapsed,
  safeUrl,
  timelineLayout,
  verificationBadge,
  writeCollapsed,
} from './widgetModel.js';

test('anos e períodos, incluindo antes de Cristo', () => {
  assert.equal(formatYear(1914), '1914');
  assert.equal(formatYear(-44), '44 a.C.');
  assert.equal(formatYear(null), '');
  assert.equal(formatPeriod(1789, 1799), '1789–1799');
  assert.equal(formatPeriod(1789, 1789), '1789');
  assert.equal(lifeSpan(1879, 1955), '1879–1955');
  assert.equal(lifeSpan(1950, null), 'n. 1950');
  assert.equal(lifeSpan(undefined, undefined), '');
});

test('linha do tempo ordenada, posições no eixo e foco', () => {
  const { points, min, max } = timelineLayout([
    { year: 1939, label: 'c' },
    { year: 1914, label: 'a', isNoteFocus: true },
    { year: 1918, label: 'b' },
    { label: 'sem ano' },
  ]);
  assert.deepEqual(points.map(p => p.label), ['a', 'b', 'c']);
  assert.equal(min, 1914);
  assert.equal(max, 1939);
  assert.equal(points[0].position, 0);
  assert.equal(points[2].position, 100);
  assert.equal(points[1].position, 16);
  assert.equal(points[0].focus, true);
  assert.equal(points[1].focus, false);
});

test('linha do tempo com um ano só fica no meio', () => {
  assert.equal(timelineLayout([{ year: 2000, label: 'x' }]).points[0].position, 50);
  assert.deepEqual(timelineLayout([]).points, []);
});

test('selo de conferência', () => {
  assert.equal(verificationBadge('concepts', [{ verified: true }]).tone, 'ai');
  assert.equal(verificationBadge('books', [{ verified: false }]).text, 'Gerado por IA, não conferido');
  assert.equal(verificationBadge('books', [{ verified: true, verifiedBy: 'openlibrary' }]).text, 'Conferido em Open Library');
  const partial = verificationBadge('timeline', [{ verified: true, verifiedBy: 'wikidata' }, { verified: false }]);
  assert.equal(partial.tone, 'partial');
  assert.equal(partial.text, '1 de 2 conferidos em Wikidata');
});

test('links: só http(s) e mapa só com coordenadas válidas', () => {
  assert.equal(safeUrl('javascript:alert(1)'), null);
  assert.equal(safeUrl('nada'), null);
  assert.equal(safeUrl('https://openlibrary.org/works/OL1W'), 'https://openlibrary.org/works/OL1W');
  assert.equal(osmUrl(-22.9068, -43.1729), 'https://www.openstreetmap.org/?mlat=-22.9068&mlon=-43.1729#map=8/-22.9068/-43.1729');
  assert.equal(osmUrl(null, 1), null);
  assert.equal(osmUrl(95, 1), null);
});

test('desatualizado pela versão da nota', () => {
  assert.equal(isStale({ noteVersion: 2 }, 3), true);
  assert.equal(isStale({ noteVersion: 3 }, 3), false);
  assert.equal(isStale({ stale: true }, undefined), true);
  assert.equal(isStale(null, 3), false);
});

test('estado recolhido no armazenamento, tolerando falhas', () => {
  const data = new Map();
  const storage = { getItem: k => data.get(k) ?? null, setItem: (k, v) => data.set(k, v), removeItem: k => data.delete(k) };
  writeCollapsed('n1', true, storage);
  assert.equal(readCollapsed('n1', storage), true);
  writeCollapsed('n1', false, storage);
  assert.equal(readCollapsed('n1', storage), false);
  const broken = { getItem: () => { throw new Error('bloqueado'); }, setItem: () => { throw new Error('bloqueado'); } };
  assert.equal(readCollapsed('n1', broken), false);
  assert.doesNotThrow(() => writeCollapsed('n1', true, broken));
});

test('rótulos e mensagens de erro', () => {
  assert.equal(kindMeta('timeline').label, 'Linha do tempo');
  assert.equal(kindMeta('x').icon, 'spark');
  assert.match(generationError({ status: 429 }), /Limite/);
  assert.match(generationError({ status: 409, problem: { code: 'WidgetPinned' } }), /fixado/);
  assert.equal(generationError({ message: 'x' }), 'x');
});
