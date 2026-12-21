import React from 'react';
import { Link, useLocation } from 'react-router-dom';
import {
  LayoutDashboard, Scale, CalendarClock, Users, FileText, Settings,
  BookOpen, Trophy, Route, TrendingUp, Wallet, Inbox, Wrench, ClipboardList, BarChart3,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import WorkspaceSwitcher from './WorkspaceSwitcher';
import { useWorkspace } from '@/hooks/useWorkspace';
import { useAccessControl } from '@/hooks/useAccessControl';

const LEGAL_ITEMS = [
  { path: '/', icon: LayoutDashboard, label: 'Início', exact: true },
  { path: '/cases', icon: Scale, label: 'Casos' },
  { path: '/deadlines', icon: CalendarClock, label: 'Prazos' },
  { path: '/publicacoes', icon: Inbox, label: 'DJEN' },
  { path: '/ferramentas', icon: Wrench, label: 'Cálculos' },
  { path: '/financeiro', icon: Wallet, label: 'Financeiro', permission: 'canAccessFinance' },
  { path: '/tarefas', icon: ClipboardList, label: 'Tarefas', permission: 'canAccessTasks' },
  { path: '/relatorios', icon: BarChart3, label: 'BI', permission: 'canAccessReports' },
  { path: '/documents', icon: FileText, label: 'Cofre' },
  { path: '/settings', icon: Settings, label: 'Ajustes' },
];

const STUDY_ITEMS = [
  { path: '/training', icon: BookOpen, label: 'Hub', exact: true },
  { path: '/training/session', icon: Trophy, label: 'Jogar', exact: true },
  { path: '/training/trails', icon: Route, label: 'Trilhas' },
  { path: '/training/dashboard', icon: TrendingUp, label: 'Progresso' },
  { path: '/settings', icon: Settings, label: 'Ajustes' },
];

export default function BottomNav() {
  const location = useLocation();
  const { active, canStudy, canLegal } = useWorkspace();
  const { canAccessFinance, canAccessTasks, canAccessReports } = useAccessControl();
  const permissions = { canAccessFinance, canAccessTasks, canAccessReports };
  const items = (active === 'estudos' ? STUDY_ITEMS : LEGAL_ITEMS)
    .filter(item => !item.permission || permissions[item.permission]);

  return (
    <nav
      className="md:hidden fixed bottom-0 left-0 right-0 z-40 bg-card border-t select-none"
      style={{ paddingBottom: 'env(safe-area-inset-bottom)' }}
    >
      {canStudy && canLegal && (
        <div className="flex justify-center pt-1.5">
          <WorkspaceSwitcher variant="mobile" />
        </div>
      )}
      <div className="flex items-center justify-around overflow-x-auto">
        {items.map((item) => {
          const isActive = item.exact
            ? location.pathname === item.path
            : location.pathname === item.path || location.pathname.startsWith(`${item.path}/`);
          return (
            <Link
              key={item.path}
              to={item.path}
              className={cn(
                'flex flex-col items-center justify-center gap-1 py-2 px-1 flex-1 min-w-[56px] transition-colors',
                isActive ? 'text-primary' : 'text-muted-foreground'
              )}
            >
              <item.icon className="h-5 w-5" />
              <span className="text-[10px] font-medium">{item.label}</span>
            </Link>
          );
        })}
      </div>
    </nav>
  );
}
