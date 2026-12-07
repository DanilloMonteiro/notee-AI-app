// src/pages/Login.jsx
import React, { useRef, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { Icon } from '../components/Icon';
import { PasswordInput } from '../components/PasswordInput';
import { apiFetch, saveSession } from '../api';
import { describeLoginError, firstInvalid, LOGIN_FIELDS, validateLogin } from '../features/auth/authValidation';

export function Login() {
  const location = useLocation();
  const navigate = useNavigate();
  const [values, setValues] = useState({ email: location.state?.registeredEmail || location.state?.prefillEmail || '', password: '' });
  const [touched, setTouched] = useState({});
  const [submitted, setSubmitted] = useState(false);
  const [formError, setFormError] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const inputs = useRef({}); // campos por nome, para focar o primeiro com erro
  const bind = name => el => {
    inputs.current[name] = el;
  };

  const errors = validateLogin(values);
  const show = field => (submitted || touched[field]) && errors[field];

  const update = field => e => {
    setValues(v => ({ ...v, [field]: e.target.value }));
    setFormError('');
  };
  const blur = field => () => setTouched(t => ({ ...t, [field]: true }));

  const handleLogin = async e => {
    e.preventDefault();
    if (submitting) return;
    setSubmitted(true);
    setFormError('');

    const invalid = firstInvalid(errors, LOGIN_FIELDS);
    if (invalid) {
      inputs.current[invalid]?.focus();
      return;
    }

    setSubmitting(true);
    try {
      const response = await apiFetch('/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email: values.email.trim(), password: values.password }),
      });
      const token = response?.accessToken || response?.token;
      if (!token) throw new Error('Resposta de login sem token.');
      saveSession({ token, refreshToken: response.refreshToken });
      navigate('/home', { replace: true });
    } catch (err) {
      setFormError(err?.status || err instanceof TypeError ? describeLoginError(err) : 'Não foi possível entrar. Tente novamente.');
      // Senha errada: limpa e devolve o foco para digitar de novo.
      if (err?.status === 401) {
        setValues(v => ({ ...v, password: '' }));
        inputs.current.password?.focus();
      }
      setSubmitting(false);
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
        <p>Uma boa pergunta não precisa de se perder.</p>
      </aside>

      <main className="auth-main">
        <div className="auth-form">
          <div className="overline mb16">NOTEE / ENTRAR</div>
          <h1>Que bom ter você por aqui.</h1>
          <p className="subtitle">Volte para as suas notas e perguntas.</p>

          {location.state?.registeredEmail && !formError && (
            <div className="callout mb16" role="status">
              <Icon name="check" />
              <span>Conta criada. Entre com seu e-mail e a senha que você cadastrou.</span>
            </div>
          )}

          <form onSubmit={handleLogin} noValidate aria-busy={submitting}>
            <div className="field">
              <label htmlFor="auth-email">E-mail</label>
              <input
                ref={bind('email')}
                type="email"
                id="auth-email"
                autoComplete="username"
                inputMode="email"
                autoCapitalize="none"
                spellCheck={false}
                maxLength={256}
                required
                aria-invalid={show('email') ? 'true' : undefined}
                aria-describedby={show('email') ? 'auth-email-error' : undefined}
                value={values.email}
                onChange={update('email')}
                onBlur={blur('email')}
              />
              {show('email') && (
                <span id="auth-email-error" className="field-error">
                  <Icon name="info" />
                  {errors.email}
                </span>
              )}
            </div>
            <div className="field">
              <label htmlFor="auth-password">Senha</label>
              <PasswordInput
                ref={bind('password')}
                id="auth-password"
                autoComplete="current-password"
                required
                aria-invalid={show('password') ? 'true' : undefined}
                aria-describedby={show('password') ? 'auth-password-error' : undefined}
                value={values.password}
                onChange={update('password')}
                onBlur={blur('password')}
              />
              {show('password') && (
                <span id="auth-password-error" className="field-error">
                  <Icon name="info" />
                  {errors.password}
                </span>
              )}
            </div>

            {formError && (
              <div className="callout warning mb16" role="alert">
                <Icon name="info" />
                <span>{formError}</span>
              </div>
            )}

            <button className="btn primary full" type="submit" disabled={submitting}>
              {submitting ? 'Entrando…' : 'Entrar na conta'} <Icon name="arrow" className="sm" />
            </button>
          </form>

          <p className="small muted" style={{ textAlign: 'center', marginTop: 22 }}>
            Ainda não tem uma conta?{' '}
            <Link to="/register" style={{ color: 'var(--brand)' }}>
              Criar conta
            </Link>
          </p>
        </div>
      </main>
    </div>
  );
}
