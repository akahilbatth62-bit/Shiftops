import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from '../App';
import { AuthProvider } from '../auth/AuthContext';

function renderApp() {
  render(
    <MemoryRouter initialEntries={['/login']}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </MemoryRouter>,
  );
}

const json = (status: number, body: unknown) =>
  Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));

describe('Login flow', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('shows the API error message for bad credentials', async () => {
    vi.stubGlobal('fetch', vi.fn(() => json(401, { title: 'Authentication failed', detail: 'Invalid username or password.' })));
    renderApp();

    await userEvent.type(screen.getByLabelText('Username'), 'manager');
    await userEvent.type(screen.getByLabelText('Password'), 'wrong');
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid username or password.');
    expect(localStorage.getItem('shiftops.token')).toBeNull();
  });

  it('stores the token and takes crew to their task list', async () => {
    const fetchMock = vi.fn((url: string) => {
      if (url === '/api/auth/login') {
        return json(200, { token: 'jwt-123', expiresAtUtc: '2030-01-01T00:00:00Z', user: { id: 4, username: 'crew', displayName: 'Sam Patel', role: 'Crew' } });
      }
      return json(200, [{ id: 1, phase: 'Opening', description: 'Calibrate probe thermometers', sortOrder: 1 }]);
    });
    vi.stubGlobal('fetch', fetchMock);
    renderApp();

    await userEvent.click(screen.getByRole('button', { name: 'Crew' })); // demo account shortcut
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByText('Calibrate probe thermometers')).toBeInTheDocument();
    expect(localStorage.getItem('shiftops.token')).toBe('jwt-123');
    // Subsequent API calls carry the bearer token.
    const [, init] = fetchMock.mock.calls[1] as unknown as [string, RequestInit];
    expect((init.headers as Record<string, string>).Authorization).toBe('Bearer jwt-123');
    // Crew don't see manager navigation.
    expect(screen.queryByRole('link', { name: 'Orders' })).not.toBeInTheDocument();
  });
});
