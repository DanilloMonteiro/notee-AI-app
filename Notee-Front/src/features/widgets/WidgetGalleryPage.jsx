// Galeria pública dos tipos de widget contextual (ADR-048). Só exibição, com exemplos fixos:
// nada é enviado à API, à IA ou aos catálogos.
import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { Icon } from '../../components/Icon';
import { NoteWidget } from './NoteWidget';
import { KIND_INFO, WIDGET_DEMOS, demoWidget } from './widgetDemos';
import { kindMeta } from './widgetModel';

export function WidgetGalleryPage() {
  const [filter, setFilter] = useState('all');
  const [unverified, setUnverified] = useState(false);
  const demos = filter === 'all' ? WIDGET_DEMOS : WIDGET_DEMOS.filter(d => d.kind === filter);

  return (
    <div className="wg-page">
      <header className="wg-top">
        <Link to="/" className="logo" style={{ textDecoration: 'none' }}>
          <span className="logo-mark">n</span>notee<span style={{ color: '#a7c17e' }}>.</span>
        </Link>
        <Link to="/login" className="small muted">
          Entrar
        </Link>
      </header>

      <main className="wg-main">
        <div className="overline">WIDGETS CONTEXTUAIS</div>
        <h1 className="wg-title">Um card de apoio para cada assunto</h1>
        <p className="wg-lead">
          No editor, o botão <strong>Sugerir widget</strong> lê a nota e escolhe <strong>um</strong> destes {WIDGET_DEMOS.length} tipos
          para aparecer logo abaixo da barra de ferramentas. Livros, pessoas, lugares e datas são conferidos em catálogos públicos;
          o widget é só uma sugestão: dá para fixar ou dispensar, e ele nunca altera o texto da nota.
        </p>

        <div className="callout neutral wg-notice">
          <Icon name="info" />
          <span>
            Os cards abaixo são <strong>exemplos ilustrativos</strong> com dados fixos: nada foi consultado agora, e os links de
            catálogo foram omitidos. No app, o link aparece só nos itens conferidos.
          </span>
        </div>

        <div className="wg-controls">
          <div className="wg-chips" role="group" aria-label="Filtrar por tipo">
            <button className={`wg-chip ${filter === 'all' ? 'is-active' : ''}`} onClick={() => setFilter('all')} aria-pressed={filter === 'all'}>
              Todos
            </button>
            {WIDGET_DEMOS.map(d => {
              const meta = kindMeta(d.kind);
              return (
                <button key={d.kind} className={`wg-chip ${filter === d.kind ? 'is-active' : ''}`} onClick={() => setFilter(d.kind)} aria-pressed={filter === d.kind}>
                  <Icon name={meta.icon} className="sm" /> {meta.label}
                </button>
              );
            })}
          </div>
          <label className="wg-switch">
            <button
              className={`switch ${unverified ? 'on' : ''}`}
              role="switch"
              aria-checked={unverified}
              aria-label="Ver como se nada tivesse sido conferido"
              onClick={() => setUnverified(v => !v)}
            />
            <span className="small">Ver sem conferência</span>
          </label>
        </div>

        <div className="wg-list">
          {demos.map(demo => {
            const meta = kindMeta(demo.kind);
            const info = KIND_INFO[demo.kind];
            return (
              <article key={demo.id} className="wg-item" aria-labelledby={`${demo.id}-h`}>
                <div className="wg-info">
                  <h2 id={`${demo.id}-h`} className="wg-kind">
                    <span className="wg-kind-icon">
                      <Icon name={meta.icon} />
                    </span>
                    {meta.label}
                    <code className="wg-kind-id">{demo.kind}</code>
                  </h2>
                  <dl className="wg-facts">
                    <dt>Quando aparece</dt>
                    <dd>{info.when}</dd>
                    <dt>Itens</dt>
                    <dd>{info.items}</dd>
                    <dt>Conferência</dt>
                    <dd>{info.verification}</dd>
                  </dl>
                </div>
                <div className="wg-preview">
                  <p className="tiny muted wg-preview-note">{demo.note}</p>
                  <NoteWidget key={`${demo.id}-${unverified}`} noteId={demo.id} widget={demoWidget(demo, { unverified })} readOnly />
                </div>
              </article>
            );
          })}
        </div>

        <section className="wg-how">
          <h2>Como funciona</h2>
          <ol>
            <li>Você salva a nota e clica em <strong>Sugerir widget</strong>; o app mostra o provedor e o custo estimado antes de enviar.</li>
            <li>A IA escolhe o tipo que mais ajuda (ou nenhum, se nada se encaixar bem).</li>
            <li>Os itens são conferidos no Open Library e no Wikidata. Para os catálogos vão só os nomes e títulos, nunca o texto da nota.</li>
            <li>O card aparece abaixo da barra de ferramentas. Se a nota mudar, ele avisa e oferece atualizar.</li>
            <li>Em Configurações dá para ligar a geração automática ao salvar (vem desligada).</li>
          </ol>
          <Link to="/register" className="btn primary">
            Criar conta e experimentar
          </Link>
        </section>
      </main>
    </div>
  );
}
