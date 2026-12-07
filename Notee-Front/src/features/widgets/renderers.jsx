// Renderizadores por tipo do widget contextual (ADR-048). Links só aparecem em itens conferidos.
import React from 'react';
import { Icon } from '../../components/Icon';
import { formatPeriod, formatYear, lifeSpan, osmUrl, safeUrl, timelineLayout } from './widgetModel';

function VerifiedMark({ item }) {
  if (!item.verified) return <span className="ne-widget-unverified" title="Não conferido em catálogo">não conferido</span>;
  const href = safeUrl(item.url);
  const label = item.verifiedBy === 'openlibrary' ? 'Open Library' : 'Wikidata';
  return href ? (
    <a className="ne-widget-verified" href={href} target="_blank" rel="noopener noreferrer" title={`Conferido em ${label}`}>
      <Icon name="check" className="sm" /> {label}
    </a>
  ) : (
    <span className="ne-widget-verified">
      <Icon name="check" className="sm" /> {label}
    </span>
  );
}

export function TimelineWidget({ items }) {
  const { points } = timelineLayout(items);
  return (
    <div className="ne-widget-timeline" role="list">
      <div className="ne-widget-axis" aria-hidden="true" />
      {points.map(p => (
        <div key={`${p.year}-${p.index}`} role="listitem" className={`ne-widget-milestone ${p.focus ? 'is-focus' : ''}`}>
          <span className="ne-widget-dot" aria-hidden="true" />
          <strong className="ne-widget-year">{formatPeriod(p.year, p.endYear)}</strong>
          <span className="ne-widget-label">{p.label}</span>
          {p.focus && <span className="ne-widget-focus-tag">foco da nota</span>}
          <VerifiedMark item={p} />
        </div>
      ))}
    </div>
  );
}

export function BooksWidget({ items }) {
  return (
    <ul className="ne-widget-cards">
      {items.map((b, i) => {
        const href = b.verified ? safeUrl(b.url) : null;
        const cover = b.verified ? safeUrl(b.coverUrl) : null;
        const body = (
          <>
            {cover ? <img src={cover} alt="" loading="lazy" className="ne-widget-cover" /> : <span className="ne-widget-cover is-empty"><Icon name="book" /></span>}
            <span className="ne-widget-card-text">
              <strong>{b.title}</strong>
              <span className="tiny muted">{[b.author, formatYear(b.year)].filter(Boolean).join(' · ')}</span>
            </span>
          </>
        );
        return (
          <li key={i} className="ne-widget-card">
            {href ? <a href={href} target="_blank" rel="noopener noreferrer">{body}</a> : <div>{body}</div>}
            <VerifiedMark item={b} />
          </li>
        );
      })}
    </ul>
  );
}

export function PeopleWidget({ items }) {
  return (
    <ul className="ne-widget-list">
      {items.map((p, i) => (
        <li key={i}>
          <span>
            <strong>{p.name}</strong>
            {lifeSpan(p.born, p.died) && <span className="tiny muted"> ({lifeSpan(p.born, p.died)})</span>}
            {p.role && <span className="ne-widget-detail">{p.role}</span>}
          </span>
          <VerifiedMark item={p} />
        </li>
      ))}
    </ul>
  );
}

export function ConceptsWidget({ items }) {
  return (
    <dl className="ne-widget-concepts">
      {items.map((c, i) => (
        <div key={i}>
          <dt>{c.term}</dt>
          <dd>{c.definition}</dd>
        </div>
      ))}
    </dl>
  );
}

export function PlacesWidget({ items }) {
  return (
    <ul className="ne-widget-list">
      {items.map((p, i) => {
        const map = p.verified ? osmUrl(p.lat, p.lon) : null;
        return (
          <li key={i}>
            <span>
              <strong>{p.name}</strong>
              {p.why && <span className="ne-widget-detail">{p.why}</span>}
            </span>
            <span className="row gap8">
              {map && (
                <a className="ne-widget-verified" href={map} target="_blank" rel="noopener noreferrer" title="Abrir no OpenStreetMap">
                  <Icon name="place" className="sm" /> mapa
                </a>
              )}
              <VerifiedMark item={p} />
            </span>
          </li>
        );
      })}
    </ul>
  );
}

export function FormulasWidget({ items }) {
  return (
    <ul className="ne-widget-list">
      {items.map((f, i) => (
        <li key={i}>
          <span>
            <strong>{f.name}</strong>
            <code className="ne-widget-formula">{f.expression}</code>
            {f.meaning && <span className="ne-widget-detail">{f.meaning}</span>}
          </span>
        </li>
      ))}
    </ul>
  );
}

