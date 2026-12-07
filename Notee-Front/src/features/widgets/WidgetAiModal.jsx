// "Sugerir widget" (ADR-048): mostra provedor e custo estimado e só gera com confirmação explícita.
// Usa o texto SALVO da nota; o resultado aparece como card abaixo da barra de ferramentas.
import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Icon } from '../../components/Icon';
import { apiFetch } from '../../api';
import { costText } from '../notes/aiCost';
import { generationError } from './widgetModel';

export function WidgetAiModal({ noteId, onGenerated, onClose }) {
  const [estimate, setEstimate] = useState(null);
  const [state, setState] = useState('estimating'); // estimating | ready | sending | none | error
  const [error, setError] = useState('');
  const [replace, setReplace] = useState(false);

  useEffect(() => {
    let alive = true;
    apiFetch(`/notes/${noteId}/widget/estimate`, { method: 'POST', body: '{}' })
      .then(e => {
        if (!alive) return;
        setEstimate(e);
        setState('ready');
      })
      .catch(err => {
        if (!alive) return;
        setError(err?.message || 'Não foi possível calcular a estimativa.');
        setState('error');
      });
    return () => {
      alive = false;
    };
  }, [noteId]);

  const handleSend = async () => {
    setState('sending');
    try {
      const r = await apiFetch(`/notes/${noteId}/widget`, { method: 'POST', body: JSON.stringify({ confirm: true, replace }) });
      if (!r.widget) {
        setState('none');
        return;
      }
      onGenerated(r.widget);
    } catch (err) {
      setError(generationError(err));
      setState('error');
    }
  };

  const external = estimate?.external;
  const blockedByPin = estimate?.hasPinned && !replace;

  return (
    <div className="modal-overlay">
      <section className="modal organize-ai-modal" role="dialog" aria-modal="true" aria-labelledby="widget-ai-title">
        <div className="modal-title">
          <h2 id="widget-ai-title">Sugerir widget</h2>
          <button className="icon-btn" onClick={onClose} aria-label="Fechar">
            <Icon name="close" />
          </button>
        </div>

        {state === 'estimating' && <p className="muted">Calculando estimativa…</p>}

        {(state === 'ready' || state === 'sending') && estimate && (
          <>
            <p className="small mb16">
              A IA escolhe um card de apoio para o assunto da nota: linha do tempo, livros, pessoas, conceitos, lugares ou fórmulas.
              Livros, pessoas, lugares e datas são conferidos no Open Library e no Wikidata; o que não for encontrado fica marcado
              como “não conferido” ou sai. O texto da nota não é alterado.
            </p>
            <div className={`callout ${external ? 'warning' : 'neutral'} mb16`}>
              <Icon name={external ? 'warning' : 'info'} />
              <span>
                {external ? (
                  <>
                    O texto salvo desta nota{estimate.truncated ? ' (até 12 mil caracteres)' : ''} será enviado para{' '}
                    <strong>{estimate.providerName}</strong>. Aos catálogos vão só os nomes e títulos sugeridos, nunca o texto.
                  </>
                ) : (
                  <>
                    {estimate.externalConfigured ? 'Sua conta não autorizou o uso de IA externa' : 'Nenhum provedor de IA externo está configurado'}
                    , então será usada a <strong>simulação local</strong> (sem custo, nada sai do Notee).{' '}
                    {estimate.externalConfigured && <Link to="/settings">Autorizar em Configurações</Link>}
                  </>
                )}
              </span>
            </div>
            <dl className="organize-ai-facts">
              <dt>Provedor</dt>
              <dd>{estimate.providerName}</dd>
              <dt>Custo estimado</dt>
              <dd>{costText(estimate.estimatedCostUsd, estimate.estimatedInputTokens + estimate.estimatedOutputTokens, external)}</dd>
              <dt>Limite</dt>
              <dd>{estimate.maxPerHour} widgets por hora</dd>
            </dl>
            {estimate.hasPinned && (
              <label className="row gap8 small mt16">
                <input type="checkbox" checked={replace} onChange={e => setReplace(e.target.checked)} />
                Substituir o widget fixado desta nota
              </label>
            )}
            <div className="modal-actions mt16">
              <button className="btn" onClick={onClose} disabled={state === 'sending'}>
                Cancelar
              </button>
              <button className="btn primary" onClick={handleSend} disabled={state === 'sending' || blockedByPin}>
                <Icon name="spark" className="sm" />{' '}
                {state === 'sending' ? 'Gerando e conferindo…' : external ? 'Enviar e sugerir' : 'Sugerir (simulação)'}
              </button>
            </div>
          </>
        )}

        {state === 'none' && (
          <>
            <div className="callout neutral mb16" role="status">
              <Icon name="info" />
              <span>Nenhum widget se encaixou bem nesta nota (ou os itens sugeridos não foram encontrados nos catálogos). Nada foi salvo.</span>
            </div>
            <div className="modal-actions">
              <button className="btn" onClick={onClose}>
                Fechar
              </button>
            </div>
          </>
        )}

        {state === 'error' && (
          <>
            <div className="callout warning mb16" role="alert">
              <Icon name="warning" />
              <span>{error}</span>
            </div>
            <div className="modal-actions">
              <button className="btn" onClick={onClose}>
                Fechar
              </button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}
