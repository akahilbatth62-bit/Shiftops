import { useState } from 'react';
import { NavLink, Outlet } from 'react-router-dom';
import type { Role } from '../api/types';
import { useAuth } from '../auth/AuthContext';

const links: { to: string; label: string; roles: Role[] }[] = [
  { to: '/', label: 'Dashboard', roles: ['Manager', 'Supervisor'] },
  { to: '/inventory', label: 'Inventory', roles: ['Manager', 'Supervisor'] },
  { to: '/waste', label: 'Waste', roles: ['Manager', 'Supervisor', 'Crew'] },
  { to: '/orders', label: 'Orders', roles: ['Manager', 'Supervisor'] },
  { to: '/shift-reports', label: 'Shift reports', roles: ['Manager', 'Supervisor'] },
  { to: '/tasks', label: 'Tasks', roles: ['Manager', 'Supervisor', 'Crew'] },
];

export function Layout() {
  const { user, logout } = useAuth();
  const [open, setOpen] = useState(false);
  if (!user) return null;

  return (
    <div className="shell">
      <header className="topbar">
        <button className="menu-btn" aria-label="Toggle menu" onClick={() => setOpen((o) => !o)}>☰</button>
        <span className="brand">ShiftOps</span>
        <div className="topbar-user">
          <span>{user.displayName}</span>
          <span className={`role role-${user.role.toLowerCase()}`}>{user.role}</span>
          <button className="btn btn-ghost" onClick={logout}>Sign out</button>
        </div>
      </header>
      <nav className={`sidebar ${open ? 'open' : ''}`} aria-label="Main">
        {links.filter((l) => l.roles.includes(user.role)).map((l) => (
          <NavLink key={l.to} to={l.to} end={l.to === '/'} onClick={() => setOpen(false)}>
            {l.label}
          </NavLink>
        ))}
      </nav>
      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}
