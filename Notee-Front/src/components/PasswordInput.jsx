// src/components/PasswordInput.jsx
import React, { useState } from 'react';
import { Icon } from './Icon';

/**
 * Campo de senha com botão para mostrar/ocultar e aviso de Caps Lock.
 * Repassa as demais props ao <input> (id, value, onChange, onBlur, autoComplete, aria-*...).
 */
export function PasswordInput({ id, ref, onBlur, onKeyDown, onKeyUp, ...inputProps }) {
  const [visible, setVisible] = useState(false);
  const [capsLock, setCapsLock] = useState(false);

  const trackCaps = e => {
    if (typeof e.getModifierState === 'function') setCapsLock(e.getModifierState('CapsLock'));
  };

  return (
    <>
      <div className="password-input">
        <input
          {...inputProps}
          ref={ref}
          id={id}
          type={visible ? 'text' : 'password'}
          autoCapitalize="none"
          autoCorrect="off"
          spellCheck={false}
          onKeyDown={e => {
            trackCaps(e);
            onKeyDown?.(e);
          }}
          onKeyUp={e => {
            trackCaps(e);
            onKeyUp?.(e);
          }}
          onBlur={e => {
            setCapsLock(false);
            onBlur?.(e);
          }}
        />
        <button
          type="button"
          className="password-toggle"
          aria-controls={id}
          aria-pressed={visible}
          aria-label={visible ? 'Ocultar senha' : 'Mostrar senha'}
          title={visible ? 'Ocultar senha' : 'Mostrar senha'}
          // Mantém o foco (e o cursor) no campo ao clicar no olho.
          onMouseDown={e => e.preventDefault()}
          onClick={() => setVisible(v => !v)}
        >
          <Icon name={visible ? 'eyeOff' : 'eye'} />
        </button>
      </div>
      {capsLock && (
        <span className="field-hint warning" role="status">
          Caps Lock está ativado.
        </span>
      )}
    </>
  );
}
