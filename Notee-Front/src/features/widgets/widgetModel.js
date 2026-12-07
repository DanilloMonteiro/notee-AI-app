// Widget contextual da nota (ADR-048): funções puras de apresentação.
// O servidor já normaliza e confere os itens; aqui só formatamos e decidimos o que exibir.

export const KIND_META = {
  timeline: { label: 'Linha do tempo', icon: 'clock' },
  books: { label: 'Livros de referência', icon: 'book' },
  people: { label: 'Pessoas relacionadas', icon: 'users' },
  concepts: { label: 'Conceitos-chave', icon: 'bulb' },
  places: { label: 'Lugares', icon: 'place' },
  formulas: { label: 'Fórmulas', icon: 'sigma' },
};

const CATALOG_NAME = { openlibrary: 'Open Library', wikidata: 'Wikidata' };

export function kindMeta(kind) {
  return KIND_META[kind] || { label: 'Widget', icon: 'spark' };
}

/** Ano para leitura: negativos viram "a.C.". */
export function formatYear(year) {
  if (year === null || year === undefined || Number.isNaN(Number(year))) return '';
  const y = Number(year);
  return y < 0 ? `${-y} a.C.` : String(y);
}

export function formatPeriod(start, end) {
  if (start === null || start === undefined) return '';
  return end !== null && end !== undefined && end !== start ? `${formatYear(start)}–${formatYear(end)}` : formatYear(start);
}

/** Período de vida: "1879–1955", "n. 1950" ou "". */
export function lifeSpan(born, died) {
  const hasBorn = born !== null && born !== undefined;
  const hasDied = died !== null && died !== undefined;
  if (hasBorn && hasDied) return `${formatYear(born)}–${formatYear(died)}`;
  if (hasBorn) return `n. ${formatYear(born)}`;
  if (hasDied) return `m. ${formatYear(died)}`;
  return '';
}

/** Só links http(s): o que vier diferente disso não vira link. */
export function safeUrl(url) {
  if (typeof url !== 'string') return null;
  try {
    const u = new URL(url);
    return u.protocol === 'http:' || u.protocol === 'https:' ? u.href : null;
  } catch {
    return null;
  }
}

/** Link para o mapa do OpenStreetMap (sem embed) a partir de coordenadas conferidas. */
export function osmUrl(lat, lon) {
  if (typeof lat !== 'number' || typeof lon !== 'number' || Math.abs(lat) > 90 || Math.abs(lon) > 180) return null;
  const la = lat.toFixed(4);
  const lo = lon.toFixed(4);
  return `https://www.openstreetmap.org/?mlat=${la}&mlon=${lo}#map=8/${la}/${lo}`;
}

/**
 * Linha do tempo: ordena por ano, calcula a posição (0–100%) de cada marco no eixo
 * e escolhe o foco da nota (o marcado pela IA; senão, nenhum).
 */
export function timelineLayout(items = []) {
  const sorted = items
    .filter(i => typeof i.year === 'number')
    .slice()
    .sort((a, b) => a.year - b.year || (a.endYear ?? a.year) - (b.endYear ?? b.year));
  if (sorted.length === 0) return { points: [], min: null, max: null };
  const min = sorted[0].year;
  const max = Math.max(...sorted.map(i => i.endYear ?? i.year));
  const span = max - min;
  const points = sorted.map((item, index) => ({
    ...item,
    index,
    position: span === 0 ? 50 : Math.round(((item.year - min) / span) * 1000) / 10,
    focus: item.isNoteFocus === true,
  }));
  return { points, min, max };
}

/** Selo de conferência do card inteiro. */
export function verificationBadge(kind, items = []) {
  if (kind === 'concepts' || kind === 'formulas') {
    return { tone: 'ai', text: 'Gerado por IA, não conferido' };
  }
  const verified = items.filter(i => i.verified);
  if (verified.length === 0) return { tone: 'ai', text: 'Gerado por IA, não conferido' };
  const catalogs = [...new Set(verified.map(i => CATALOG_NAME[i.verifiedBy] || i.verifiedBy).filter(Boolean))].join(' e ');
  if (verified.length === items.length) return { tone: 'ok', text: `Conferido em ${catalogs}` };
  return { tone: 'partial', text: `${verified.length} de ${items.length} conferidos em ${catalogs}` };
}

/** O widget foi gerado com uma versão anterior da nota? */
export function isStale(widget, noteVersion) {
  if (!widget) return false;
  if (typeof noteVersion === 'number' && typeof widget.noteVersion === 'number') return widget.noteVersion < noteVersion;
  return widget.stale === true;
}

// Estado recolhido por nota, guardado no navegador (conveniência; falha em silêncio).
const collapseKey = noteId => `notee.widget.collapsed.${noteId}`;

export function readCollapsed(noteId, storage = globalThis.localStorage) {
  try {
    return storage?.getItem(collapseKey(noteId)) === '1';
  } catch {
    return false;
  }
}

export function writeCollapsed(noteId, collapsed, storage = globalThis.localStorage) {
  try {
    if (collapsed) storage?.setItem(collapseKey(noteId), '1');
    else storage?.removeItem(collapseKey(noteId));
  } catch {
    // armazenamento bloqueado: o card só não lembra o estado
  }
}

/** Mensagem de erro amigável para a geração. */
export function generationError(err) {
  if (err?.status === 429) return 'Limite de widgets por hora atingido. Tente mais tarde.';
  if (err?.status === 409 && err?.problem?.code === 'WidgetPinned') return 'Esta nota tem um widget fixado. Confirme a substituição.';
  if (err?.status === 502) return 'O provedor de IA não respondeu. Nenhum widget foi criado.';
  return err?.message || 'Não foi possível sugerir um widget.';
}
