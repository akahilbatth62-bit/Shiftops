import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { homeFor, useAuth } from '../auth/AuthContext';
import { ErrorBanner } from '../components/ui';

const demoAccounts = [
  { username: 'manager', password: 'Manager123!', label: 'Manager' },
  { username: 'supervisor', password: 'Supervisor123!', label: 'Supervisor' },
  { username: 'crew', password: 'Crew123!', label: 'Crew' },
];

export function LoginPage() {
  const { login, loading } = useAuth();
  const navigate = useNavigate();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<unknown>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      const user = await login(username, password);
      navigate(homeFor(user.role), { replace: true });
    } catch (err) {
      setError(err);
    }
  }

  return (
    <div className="login-page">
      <form className="card login-card" onSubmit={submit} aria-label="Sign in">
        <h1>ShiftOps</h1>
        <p className="muted">Restaurant operations for quick-service stores</p>
        <ErrorBanner error={error} />
        <label>
          Username
          <input value={username} onChange={(e) => setUsername(e.target.value)} autoComplete="username" required />
        </label>
        <label>
          Password
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
        </label>
        <button className="btn btn-primary" type="submit" disabled={loading}>
          {loading ? 'Signing in…' : 'Sign in'}
        </button>
        <div className="demo-accounts">
          <span className="muted small">Demo accounts:</span>
          {demoAccounts.map((a) => (
            <button key={a.username} type="button" className="btn btn-ghost btn-sm"
              onClick={() => { setUsername(a.username); setPassword(a.password); }}>
              {a.label}
            </button>
          ))}
        </div>
      </form>
    </div>
  );
}
