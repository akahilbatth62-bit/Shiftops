import { Navigate, Route, Routes } from 'react-router-dom';
import { homeFor, useAuth } from './auth/AuthContext';
import { Layout } from './components/Layout';
import { ProtectedRoute } from './components/ProtectedRoute';
import { DashboardPage } from './pages/DashboardPage';
import { InventoryPage } from './pages/InventoryPage';
import { LoginPage } from './pages/LoginPage';
import { NewShiftReportPage } from './pages/NewShiftReportPage';
import { OrdersPage } from './pages/OrdersPage';
import { ShiftReportsPage } from './pages/ShiftReportsPage';
import { TasksPage } from './pages/TasksPage';
import { WastePage } from './pages/WastePage';

const leads = ['Manager', 'Supervisor'] as const;

export function App() {
  const { user } = useAuth();
  return (
    <Routes>
      <Route path="/login" element={user ? <Navigate to={homeFor(user.role)} replace /> : <LoginPage />} />
      <Route element={<ProtectedRoute><Layout /></ProtectedRoute>}>
        <Route index element={<ProtectedRoute roles={[...leads]}><DashboardPage /></ProtectedRoute>} />
        <Route path="inventory" element={<ProtectedRoute roles={[...leads]}><InventoryPage /></ProtectedRoute>} />
        <Route path="waste" element={<WastePage />} />
        <Route path="orders" element={<ProtectedRoute roles={[...leads]}><OrdersPage /></ProtectedRoute>} />
        <Route path="shift-reports" element={<ProtectedRoute roles={[...leads]}><ShiftReportsPage /></ProtectedRoute>} />
        <Route path="shift-reports/new" element={<ProtectedRoute roles={[...leads]}><NewShiftReportPage /></ProtectedRoute>} />
        <Route path="tasks" element={<TasksPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
