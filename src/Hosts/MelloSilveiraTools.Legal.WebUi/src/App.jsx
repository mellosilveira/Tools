import { Toaster } from "@/components/ui/toaster";
import { QueryClientProvider } from '@tanstack/react-query';
import { queryClientInstance } from '@/lib/query-client';
import { BrowserRouter as Router, Route, Routes, Navigate } from 'react-router-dom';
import PageNotFound from './lib/PageNotFound';
import { AuthProvider, useAuth } from '@/lib/AuthContext';
import UserNotRegisteredError from '@/components/UserNotRegisteredError';
import ProtectedRoute from '@/components/ProtectedRoute';

import Login from '@/pages/Login';
import Register from '@/pages/Register';
import ForgotPassword from '@/pages/ForgotPassword';
import ResetPassword from '@/pages/ResetPassword';
import Mfa from '@/pages/Mfa';
import OAuthCallback from '@/pages/OAuthCallback';

import AppLayout from '@/components/layout/AppLayout';
import Dashboard from '@/pages/Dashboard';
import Documents from '@/pages/Documents';
import UploadDocument from '@/pages/UploadDocument';
import SearchDocuments from '@/pages/SearchDocuments';
import ArchivedDocuments from '@/pages/ArchivedDocuments';
import AccessManagement from '@/pages/AccessManagement';
import AuditLogs from '@/pages/AuditLogs';
import PendingApprovals from '@/pages/PendingApprovals';
import Clients from '@/pages/Clients';
import ClientDetail from '@/pages/ClientDetail';
import LegalCases from '@/pages/LegalCases';
import LegalCaseDetail from '@/pages/LegalCaseDetail';
import Settings from '@/pages/Settings';
import RoleManagement from '@/pages/RoleManagement';
import About from '@/pages/About';
import Deadlines from '@/pages/Deadlines';
import Financeiro from '@/pages/Financeiro';
import Publicacoes from '@/pages/Publicacoes';
import Ferramentas from '@/pages/Ferramentas';
import AiSettings from '@/pages/AiSettings';
import Atendimento from '@/pages/Atendimento';
import MinutasContratos from '@/pages/MinutasContratos';
import Tarefas from '@/pages/Tarefas';
import RelatoriosBI from '@/pages/RelatoriosBI';
import ContractDetail from '@/pages/ContractDetail';
import ClientPortal from '@/pages/ClientPortal';
import TrainingHub from '@/pages/training/TrainingHub';
import TrainingSession from '@/pages/training/TrainingSession';
import TrainingResults from '@/pages/training/TrainingResults';
import TrainingDashboard from '@/pages/training/TrainingDashboard';
import Leaderboard from '@/pages/training/Leaderboard';
import StudyTrails from '@/pages/training/StudyTrails';
import ReviewErrors from '@/pages/training/ReviewErrors';
import AdminQuestions from '@/pages/training/AdminQuestions';

function normalizeRouterBasename(rawBase) {
  const value = (rawBase || '/legal').trim();
  if (!value || value === '/') return '/';
  const withLeading = value.startsWith('/') ? value : `/${value}`;
  return withLeading.replace(/\/+$/, '');
}

const routerBasename = normalizeRouterBasename(import.meta.env.VITE_BASE_PATH || '/legal');

const AuthenticatedApp = () => {
  const { isLoadingAuth, isLoadingPublicSettings, authError, modules } = useAuth();
  const enableTraining = Boolean(modules?.enableTraining);

  if (isLoadingPublicSettings || isLoadingAuth) {
    return (
      <div className="fixed inset-0 flex items-center justify-center bg-background">
        <div className="w-8 h-8 border-4 border-muted border-t-primary rounded-full animate-spin"></div>
      </div>
    );
  }

  if (authError?.type === 'user_not_registered') {
    return <UserNotRegisteredError />;
  }

  return (
    <Routes>
      <Route path="/login" element={<Login />} />
      <Route path="/register" element={<Register />} />
      <Route path="/forgot-password" element={<ForgotPassword />} />
      <Route path="/reset-password" element={<ResetPassword />} />
      <Route path="/mfa" element={<Mfa />} />
      <Route path="/oauth/callback" element={<OAuthCallback />} />
      <Route path="/oauth/callback/:provider" element={<OAuthCallback />} />
      <Route element={<ProtectedRoute unauthenticatedElement={<Navigate to="/login" replace />} />}>
        <Route path="/portal" element={<ClientPortal />} />
        <Route element={<AppLayout />}>
          <Route path="/" element={<Dashboard />} />
          <Route path="/atendimento" element={<Atendimento />} />
          <Route path="/documents" element={<Documents />} />
          <Route path="/minutas" element={<MinutasContratos />} />
          <Route path="/minutas/:id" element={<ContractDetail />} />
          <Route path="/tarefas" element={<Tarefas />} />
          <Route path="/relatorios" element={<RelatoriosBI />} />
          <Route path="/upload" element={<UploadDocument />} />
          <Route path="/search" element={<SearchDocuments />} />
          <Route path="/archived" element={<ArchivedDocuments />} />
          <Route path="/clients" element={<Clients />} />
          <Route path="/clients/:id" element={<ClientDetail />} />
          <Route path="/cases" element={<LegalCases />} />
          <Route path="/cases/:id" element={<LegalCaseDetail />} />
          <Route path="/deadlines" element={<Deadlines />} />
          <Route path="/financeiro" element={<Financeiro />} />
          <Route path="/publicacoes" element={<Publicacoes />} />
          <Route path="/ferramentas" element={<Ferramentas />} />
          <Route path="/ai-settings" element={<AiSettings />} />
          {enableTraining ? (
            <>
              <Route path="/training" element={<TrainingHub />} />
              <Route path="/training/session" element={<TrainingSession />} />
              <Route path="/training/results" element={<TrainingResults />} />
              <Route path="/training/dashboard" element={<TrainingDashboard />} />
              <Route path="/training/leaderboard" element={<Leaderboard />} />
              <Route path="/training/trails" element={<StudyTrails />} />
              <Route path="/training/review" element={<ReviewErrors />} />
              <Route path="/training/admin" element={<AdminQuestions />} />
            </>
          ) : (
            <Route path="/training/*" element={<Navigate to="/" replace />} />
          )}
          <Route path="/settings" element={<Settings />} />
          <Route path="/sobre" element={<About />} />
          <Route path="/roles" element={<RoleManagement />} />
          <Route path="/approvals" element={<PendingApprovals />} />
          <Route path="/access" element={<AccessManagement />} />
          <Route path="/audit" element={<AuditLogs />} />
        </Route>
      </Route>
      <Route path="*" element={<PageNotFound />} />
    </Routes>
  );
};

function App() {
  return (
    <AuthProvider>
      <QueryClientProvider client={queryClientInstance}>
        <Router basename={routerBasename}>
          <AuthenticatedApp />
        </Router>
        <Toaster />
      </QueryClientProvider>
    </AuthProvider>
  );
}

export default App;
