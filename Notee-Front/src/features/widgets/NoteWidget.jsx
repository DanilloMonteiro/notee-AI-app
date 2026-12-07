// Card do widget contextual (ADR-048), logo abaixo da barra de ferramentas do editor.
// É só sugestão: fixar, dispensar ou atualizar nunca altera o texto da nota.
import React, { useState } from 'react';
import { Icon } from '../../components/Icon';
import { apiFetch } from '../../api';
import { BooksWidget, ConceptsWidget, FormulasWidget, PeopleWidget, PlacesWidget, TimelineWidget } from './renderers';
import { isStale, kindMeta, readCollapsed, verificationBadge, writeCollapsed } from './widgetModel';

const RENDERERS = {
  timeline: TimelineWidget,
  books: BooksWidget,
  people: PeopleWidget,
  concepts: ConceptsWidget,
  places: PlacesWidget,
  formulas: FormulasWidget,
};

/** `readOnly`: só exibição (galeria pública), sem ações nem chamadas à API e sem lembrar o recolhido. */
export function NoteWidget({ noteId, widget, noteVersion, isDirty, disabled, onChange, onRegenerate, onError, readOnly = false }) {
  const [collapsed, setCollapsed] = useState(() => (readOnly ? false : readCollapsed(noteId)));
  const [busy, setBusy] = useState(false);
  const meta = kindMeta(widget.kind);
  const badge = verificationBadge(widget.kind, widget.items);
  const stale = isStale(widget, noteVersion);
  const Renderer = RENDERERS[widget.kind];
  const pinned = widget.status === 'pinned';

  const toggle = () => {
    setCollapsed(c => {
      if (!readOnly) writeCollapsed(noteId, !c);
      return !c;
    });
  };

  const act = async action => {
    setBusy(true);
    try {
      const updated = await apiFetch(`/widgets/${widget.id}/${action}`, { method: 'POST', body: '{}' });
      onChange(action === 'dismiss' ? null : updated);
    } catch (err) {
      onError?.(err?.message || 'Não foi possível atualizar o widget.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className={`ne-widget ${collapsed ? 'is-collapsed' : ''}`} aria-label={`Widget: ${widget.title}`}>
      <header className="ne-widget-head">
        <button className="ne-widget-toggle" onClick={toggle} aria-expanded={!collapsed} title={collapsed ? 'Mostrar' : 'Recolher'}>
          <Icon name={meta.icon} className="sm" />
          <strong>{widget.title || meta.label}</strong>
          <Icon name="down" className={`sm ne-widget-chevron ${collapsed ? '' : 'is-open'}`} />
        </button>
        <span className={`ne-widget-badge is-${badge.tone}`} title={widget.provider === 'fake' ? 'Gerado pela simulação local' : undefined}>
          {badge.text}
        </span>
        {pinned && (
          <span className="ne-widget-badge is-pinned">
            <Icon name="pin" className="sm" /> fixado
          </span>
        )}
        <span className="ne-tool-spacer" />
        {!readOnly && (
        <div className="ne-widget-actions">
          {!pinned && (
            <button className="btn compact ghost" onClick={() => act('pin')} disabled={busy || disabled} title="Manter este widget mesmo se a nota mudar">
              <Icon name="pin" className="sm" /> Fixar
            </button>
          )}
          <button className="btn compact ghost" onClick={onRegenerate} disabled={busy || disabled || isDirty} title={isDirty ? 'Salve a nota para atualizar' : 'Gerar de novo a partir do texto salvo'}>
            <Icon name="refresh" className="sm" /> Atualizar
          </button>
          <button className="btn compact ghost" onClick={() => act('dismiss')} disabled={busy || disabled} title="Dispensar este widget">
            <Icon name="close" className="sm" /> Dispensar
          </button>
        </div>
        )}
      </header>

      {stale && !collapsed && !readOnly && (
        <p className="ne-widget-stale tiny">
          <Icon name="info" className="sm" /> A nota mudou desde que este widget foi gerado.{' '}
          <button className="link-btn" onClick={onRegenerate} disabled={busy || disabled || isDirty}>
            Atualizar?
          </button>
        </p>
      )}

      {!collapsed && (Renderer ? <Renderer items={widget.items} /> : <p className="tiny muted">Tipo de widget desconhecido.</p>)}
    </section>
  );
}
