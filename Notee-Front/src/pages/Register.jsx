// src/pages/Register.jsx
import React, { useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Icon } from '../components/Icon';
import { PasswordInput } from '../components/PasswordInput';
import { apiFetch, saveSession } from '../api';
import {
  firstInvalid,
  FULL_NAME_MAX,
  mapRegisterErrors,
  passwordChecklist,
  REGISTER_FIELDS,
  validateRegister,
} from '../features/auth/authValidation';

/** Máscara visual (11) 98765-4321 / (11) 3456-7890. A API recebe e normaliza os dígitos. */
function formatPhone(value) {
  if (value.trim().startsWith('+')) return value; // número internacional: sem máscara
  const d = value.replace(/\D/g, '').slice(0, 11);
  if (d.length <= 2) return d.length ? `(${d}` : '';
  if (d.length <= 6) return `(${d.slice(0, 2)}) ${d.slice(2)}`;
  if (d.length <= 10) return `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`;
  return `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`;
}

function FieldError({ id, children }) {
  if (!children) return null;
  return (
    <span id={id} className="field-error">
      <Icon name="info" />
      <span>{children}</span>
    </span>
  );
}

export function Register() {
  const navigate = useNavigate();
  const [values, setValues] = useState({ fullName: '', phoneNumber: '', email: '', password: '', confirm: '' });
  const [touched, setTouched] = useState({});
  const [submitted, setSubmitted] = useState(false);
  const [serverErrors, setServerErrors] = useState({}); // erros por campo vindos da API
  const [formErrors, setFormErrors] = useState([]); // erros gerais (rede, limite, inesperados)
  const [emailTaken, setEmailTaken] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const inputs = useRef({}); // campos por nome, para focar o primeiro com erro
  const bind = name => el => {
    inputs.current[name] = el;
  };

  const clientErrors = validateRegister(values);
  const errorOf = field => serverErrors[field] || ((submitted || touched[field]) && clientErrors[field]) || null;
  const checklist = passwordChecklist(values.password);

  const update = (field, transform = v => v) => e => {
    const value = transform(e.target.value);
    setValues(v => ({ ...v, [field]: value }));
    // Editar o campo descarta o erro que a API deu para ele.
    if (serverErrors[field]) {
      setServerErrors(prev => {
        const next = { ...prev };
        delete next[field];
        return next;
      });
    }
    if (field === 'email') setEmailTaken(false);
    setFormErrors([]);
  };
  const blur = field => () => setTouched(t => ({ ...t, [field]: true }));

  // Liga cada campo à sua mensagem para leitores de tela.
  const a11y = (field, extraDescribedBy) => {
    const err = errorOf(field);
    const describedBy = [err && `reg-${field}-error`, extraDescribedBy].filter(Boolean).join(' ') || undefined;
    return { 'aria-invalid': err ? 'true' : undefined, 'aria-describedby': describedBy };
  };

  const handleRegister = async e => {
    e.preventDefault();
    if (submitting) return;
    setSubmitted(true);
    setFormErrors([]);

    const invalid = firstInvalid(clientErrors, REGISTER_FIELDS);
    if (invalid) {
      inputs.current[invalid]?.focus();
      return;
    }

    const email = values.email.trim();
    setSubmitting(true);
    try {
      await apiFetch('/auth/register', {
        method: 'POST',
        body: JSON.stringify({
          email,
          password: values.password,
          fullName: values.fullName.trim(),
          phoneNumber: values.phoneNumber.trim(),
        }),
      });
    } catch (err) {
      const mapped = mapRegisterErrors(err);
      setServerErrors(mapped.fields);
      setFormErrors(mapped.form);
      setEmailTaken(mapped.emailTaken);
      const first = firstInvalid(mapped.fields, REGISTER_FIELDS);
      if (first) inputs.current[first]?.focus();
      setSubmitting(false);
      return;
    }

    // Conta criada: entra direto, sem pedir a senha de novo.
    try {
      const session = await apiFetch('/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email, password: values.password }),
      });
      saveSession({ token: session.token, refreshToken: session.refreshToken });
      navigate('/home', { replace: true });
    } catch {
      navigate('/login', { replace: true, state: { registeredEmail: email } });
    }
  };

  return (
    <div className="auth-shell">
      <aside className="auth-art">
        <Link className="logo" to="/" aria-label="Notee, início">
          <span className="logo-mark">n</span>notee<span style={{ color: '#a7c17e' }}>.</span>
        </Link>
        <h1>
          Anote agora.
          <br />
          Entenda depois.
        </h1>
        <p>Uma boa pergunta não precisa se perder entre as coisas que você ainda vai fazer.</p>
        <p className="tiny" style={{ marginTop: 30 }}>
          Privado por padrão. Compartilhado por escolha.
        </p>
      </aside>

      <main className="auth-main">
        <div className="auth-form">
          <div className="overline mb16">NOTEE / CADASTRO</div>
          <h1>Comece pelo que te interessa.</h1>
          <p className="subtitle">Crie seu espaço para notas e perguntas.</p>

          <form onSubmit={handleRegister} noValidate aria-busy={submitting}>
            <div className="field">
              <label htmlFor="reg-fullName">Seu nome</label>
              <input
                ref={bind('fullName')}
                type="text"
                id="reg-fullName"
                placeholder="Como você quer ser chamado?"
                autoComplete="name"
                maxLength={FULL_NAME_MAX}
                required
                {...a11y('fullName')}
                value={values.fullName}
                onChange={update('fullName')}
                onBlur={blur('fullName')}
              />
              <FieldError id="reg-fullName-error">{errorOf('fullName')}</FieldError>
            </div>

            <div className="field">
              <label htmlFor="reg-phoneNumber">Telefone</label>
              <input
                ref={bind('phoneNumber')}
                type="tel"
                id="reg-phoneNumber"
                placeholder="(11) 98765-4321"
                autoComplete="tel"
                inputMode="tel"
                maxLength={20}
                required
                {...a11y('phoneNumber')}
                value={values.phoneNumber}
                onChange={update('phoneNumber', formatPhone)}
                onBlur={blur('phoneNumber')}
              />
              <FieldError id="reg-phoneNumber-error">{errorOf('phoneNumber')}</FieldError>
            </div>

            <div className="field">
              <label htmlFor="reg-email">E-mail</label>
              <input
                ref={bind('email')}
                type="email"
                id="reg-email"
                placeholder="voce@exemplo.com"
                autoComplete="email"
                inputMode="email"
                autoCapitalize="none"
                spellCheck={false}
                maxLength={256}
                required
                {...a11y('email')}
                value={values.email}
                onChange={update('email')}
                onBlur={blur('email')}
              />
              <FieldError id="reg-email-error">
                {errorOf('email') && (
                  <>
                    {errorOf('email')}
                    {emailTaken && (
                      <>
                        {' '}
                        <Link to="/login" state={{ prefillEmail: values.email.trim() }}>
                          Entrar com este e-mail
                        </Link>
                      </>
                    )}
                  </>
                )}
              </FieldError>
            </div>

            <div className="field">
              <label htmlFor="reg-password">Senha</label>
              <PasswordInput
                ref={bind('password')}
                id="reg-password"
                autoComplete="new-password"
                required
                {...a11y('password', 'reg-password-rules')}
                value={values.password}
                onChange={update('password')}
                onBlur={blur('password')}
              />
              <ul id="reg-password-rules" className="password-rules" aria-label="Requisitos da senha">
                {checklist.map(rule => (
                  <li key={rule.id} className={rule.ok ? 'ok' : 'missing'}>
                    {rule.ok ? <Icon name="check" /> : <span className="dot" aria-hidden="true" />}
                    <span>
                      {rule.label}
                      <span className="visually-hidden">{rule.ok ? ' (atendido)' : ' (pendente)'}</span>
                    </span>
                  </li>
                ))}
              </ul>
              <FieldError id="reg-password-error">{errorOf('password')}</FieldError>
            </div>

            <div className="field">
              <label htmlFor="reg-confirm">Repita a senha</label>
              <PasswordInput
                ref={bind('confirm')}
                id="reg-confirm"
                autoComplete="new-password"
                required
                {...a11y('confirm')}
                value={values.confirm}
                onChange={update('confirm')}
                onBlur={blur('confirm')}
              />
              <FieldError id="reg-confirm-error">{errorOf('confirm')}</FieldError>
              {!errorOf('confirm') && values.confirm && values.confirm === values.password && (
                <span className="field-hint" style={{ color: 'var(--brand)' }}>
                  As senhas coincidem.
                </span>
              )}
            </div>

            {formErrors.length > 0 && (
              <div className="callout warning mb16" role="alert">
                <Icon name="info" />
                <span>
                  {formErrors.map(msg => (
                    <span key={msg} style={{ display: 'block' }}>
                      {msg}
                    </span>
                  ))}
                </span>
              </div>
            )}

            <button className="btn primary full" type="submit" disabled={submitting}>
              {submitting ? 'Criando conta…' : 'Criar minha conta'} <Icon name="arrow" className="sm" />
            </button>
          </form>

          <p className="small muted" style={{ textAlign: 'center', marginTop: 22 }}>
            Já conhece o Notee?{' '}
            <Link to="/login" style={{ color: 'var(--brand)' }}>
              Entrar
            </Link>
          </p>
        </div>
      </main>
    </div>
  );
}
