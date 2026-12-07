import test from 'node:test';
import assert from 'node:assert/strict';
import { KIND_INFO, WIDGET_DEMOS, demoWidget } from './widgetDemos.js';
import { KIND_META, safeUrl, timelineLayout, verificationBadge } from './widgetModel.js';

// Limites do backend (NoteWidgetAi.MaxItemsByKind) e mínimo de itens.
const MAX = { timeline: 9, books: 6, people: 6, concepts: 8, places: 6, formulas: 6 };

test('a galeria tem um exemplo e uma descrição para cada tipo', () => {
  assert.deepEqual(WIDGET_DEMOS.map(d => d.kind).sort(), Object.keys(KIND_META).sort());
  assert.deepEqual(Object.keys(KIND_INFO).sort(), Object.keys(KIND_META).sort());
});

test('exemplos respeitam os limites de itens e não trazem links de catálogo', () => {
  for (const demo of WIDGET_DEMOS) {
    assert.ok(demo.items.length >= 2 && demo.items.length <= MAX[demo.kind], demo.kind);
    for (const item of demo.items) {
      assert.equal(safeUrl(item.url), null, `${demo.kind}: sem url`);
      assert.equal(item.coverUrl, undefined, `${demo.kind}: sem capa`);
    }
  }
});

test('linha do tempo de exemplo tem foco e está em ordem', () => {
  const demo = WIDGET_DEMOS.find(d => d.kind === 'timeline');
  const { points } = timelineLayout(demo.items);
  assert.equal(points.filter(p => p.focus).length, 1);
  assert.deepEqual(points.map(p => p.year), demo.items.map(i => i.year));
});

test('modo "sem conferência" tira selos e coordenadas', () => {
  for (const demo of WIDGET_DEMOS) {
    const w = demoWidget(demo, { unverified: true });
    assert.ok(w.items.every(i => i.verified === false && i.lat === undefined && i.verifiedBy === undefined));
    assert.equal(verificationBadge(w.kind, w.items).tone, 'ai');
  }
  assert.equal(verificationBadge('timeline', demoWidget(WIDGET_DEMOS[0]).items).tone, 'partial');
});
