import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import type { LowStockItem, User } from '../api/types';
import { AuthProvider } from '../auth/AuthContext';
import { CashSummary } from '../components/CashSummary';
import { LowStockList } from '../components/LowStockList';
import { ProtectedRoute } from '../components/ProtectedRoute';

describe('<CashSummary />', () => {
  it('shows expected cash and a Short badge with icon and text, not colour alone', () => {
    render(<CashSummary openingFloat={300} cashSales={700} payouts={0} countedCash={980} />);
    expect(screen.getByTestId('expected-cash')).toHaveTextContent('$1,000.00');
    expect(screen.getByText(/Short/)).toHaveTextContent('-$20.00');
    expect(screen.getByText('✕')).toBeInTheDocument();
  });

  it('shows Balanced inside tolerance', () => {
    render(<CashSummary openingFloat={300} cashSales={700} payouts={0} countedCash={1002} />);
    expect(screen.getByText(/Balanced/)).toBeInTheDocument();
  });
});

describe('<LowStockList />', () => {
  const item = (over: Partial<LowStockItem>): LowStockItem => ({
    id: 1, name: 'Beef Patties', category: 'Patties', unit: 'each', parLevel: 600, currentCount: 300, shortfall: 300, ...over,
  });

  it('labels items under 25% of par as Critical and others as Low', () => {
    render(<LowStockList items={[item({ id: 1, name: 'Ketchup', parLevel: 8, currentCount: 1, shortfall: 7 }), item({ id: 2 })]} />);
    expect(screen.getByText('Ketchup')).toBeInTheDocument();
    expect(screen.getByText('Critical')).toBeInTheDocument();
    expect(screen.getByText('Low')).toBeInTheDocument();
    expect(screen.getByText(/short 300/)).toBeInTheDocument();
  });

  it('shows a friendly message when nothing is low', () => {
    render(<LowStockList items={[]} />);
    expect(screen.getByText(/at or above par/)).toBeInTheDocument();
  });
});

describe('<ProtectedRoute />', () => {
  function renderAt(path: string, user: User | null) {
    if (user) {
      localStorage.setItem('shiftops.token', 'fake-token');
      localStorage.setItem('shiftops.user', JSON.stringify(user));
    }
    render(
      <MemoryRouter initialEntries={[path]}>
        <AuthProvider>
          <Routes>
            <Route path="/login" element={<p>login page</p>} />
            <Route path="/tasks" element={<p>tasks page</p>} />
            <Route path="/orders" element={<ProtectedRoute roles={['Manager', 'Supervisor']}><p>orders page</p></ProtectedRoute>} />
          </Routes>
        </AuthProvider>
      </MemoryRouter>,
    );
  }

  it('sends signed-out users to the login page', () => {
    renderAt('/orders', null);
    expect(screen.getByText('login page')).toBeInTheDocument();
  });

  it('sends crew away from manager/supervisor pages to their tasks', () => {
    renderAt('/orders', { id: 3, username: 'crew', displayName: 'Sam', role: 'Crew' });
    expect(screen.getByText('tasks page')).toBeInTheDocument();
  });

  it('lets a supervisor through', () => {
    renderAt('/orders', { id: 2, username: 'supervisor', displayName: 'Jordan', role: 'Supervisor' });
    expect(screen.getByText('orders page')).toBeInTheDocument();
  });
});
