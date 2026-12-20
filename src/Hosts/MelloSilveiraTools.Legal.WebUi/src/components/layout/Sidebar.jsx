import React from 'react';
import { Link, useLocation } from 'react-router-dom';
import {
  LayoutDashboard, Scale, CalendarClock, Users, FileText, Upload, Search, Archive,
  ShieldAlert, Shield, ShieldCheck, ClipboardCheck, Settings, LogOut, Info,
  ChevronLeft, ChevronRight, BookOpen, Trophy, Route, RotateCcw, TrendingUp, ClipboardList, Wallet, Inbox, Wrench, Target,
  FileSignature, BarChart3,
} from 'lucide-react';
import { useAuth } from '@/lib/AuthContext';
import { cn } from '@/lib/utils';
import { Button } from '@/components/ui/button';
import { Tooltip, TooltipContent, TooltipTrigger, TooltipProvider } from '@/components/ui/tooltip';
import { useAccessControl } from '@/hooks/useAccessControl';
import { useWorkspace } from '@/hooks/useWorkspace';
import WorkspaceSwitcher from './WorkspaceSwitcher';

const LEGAL_SECTIONS = [
  {
    items: [
      { path: '/', icon: LayoutDashboard, label: 'Dashboard Jurídico', exact: true },
      { path: '/cases', icon: Scale, label: 'Processos e Casos' },
      { path: '/deadlines', icon: CalendarClock, label: 'Prazos e Audiências' },
      { path: '/publicacoes', icon: Inbox, label: 'Publicações (DJEN)' },
      { path: '/ferramentas', icon: Wrench, label: 'Ferramentas & Cálculos' },
      { path: '/financeiro', icon: Wallet, label: 'Financeiro', permission: 'canAccessFinance' },
      { path: '/clients', icon: Users, label: 'Clientes' },
      { path: '/atendimento', icon: Target, label: 'Atendimento (CRM)', permission: 'canAccessCrm' },
      { path: '/documents', icon: FileText, label: 'Cofre de Documentos' },
      { path: '/minutas', icon: FileSignature, label: 'Minutas & Contratos', permission: 'canAccessMinutas' },
      { path: '/tarefas', icon: ClipboardList, label: 'Tarefas da Equipe', permission: 'canAccessTasks' },
      { path: '/relatorios', icon: BarChart3, label: 'Relatórios & BI', permission: 'canAccessReports' },
    ],
  },
  {
    title: 'Cofre',
    items: [
      { path: '/upload', icon: Upload, label: 'Enviar Documento', permission: 'canCreateDocument' },
      { path: '/search', icon: Search, label: 'Busca' },
      { path: '/archived', icon: Archive, label: 'Arquivados' },
    ],
  },
  {
    title: 'Governança',
    items: [
      { path: '/approvals', icon: ClipboardCheck, label: 'Aprovações', permission: 'canManageProfessionalContent' },
      { path: '/access', icon: ShieldAlert, label: 'Controle de Acesso', permission: 'canManageProfessionalContent' },
      { path: '/audit', icon: Shield, label: 'Auditoria', permission: 'canManageProfessionalContent' },
      { path: '/roles', icon: ShieldCheck, label: 'Permissões', permission: 'canManageUsers' },
    ],
  },
];

const STUDY_SECTIONS = [
  {
    items: [
      { path: '/training', icon: BookOpen, label: 'Hub de Treino', exact: true },
      { path: '/training/session', icon: Trophy, label: 'Show do Milhão', exact: true },
      { path: '/training/trails', icon: Route, label: 'Trilhas de Estudo' },
      { path: '/training/review', icon: RotateCcw, label: 'Revisar Erros' },
    ],
  },
  {
    title: 'Progresso',
    items: [
      { path: '/training/dashboard', icon: TrendingUp, label: 'Resultados e Progresso' },
      { path: '/training/leaderboard', icon: Trophy, label: 'Ranking' },
    ],
  },
  {
    title: 'Administração',
    items: [
      { path: '/training/admin', icon: ClipboardList, label: 'Painel de Conteúdo', permission: 'canManageStudyContent' },
    ],
  },
];

export default function Sidebar({ collapsed, onToggle }) {
  const location = useLocation();
  const {
    canManageUsers, canManageProfessionalContent, canCreateDocument, canManageStudyContent, canAccessFinance,
    canAccessCrm, canAccessMinutas, canAccessTasks, canAccessReports,
  } = useAccessControl();
  const { active, trainingEnabled } = useWorkspace();
  const { logout } = useAuth();

  const permissions = { canManageUsers, canManageProfessionalContent, canCreateDocument, canManageStudyContent, canAccessFinance, canAccessCrm, canAccessMinutas, canAccessTasks, canAccessReports };
  const sections = active === 'estudos' && trainingEnabled ? STUDY_SECTIONS : LEGAL_SECTIONS;

  const isItemActive = (item) => {
    if (item.exact) return location.pathname === item.path;
    if (item.path === '/') return location.pathname === '/';
    return location.pathname === item.path || location.pathname.startsWith(`${item.path}/`);
  };

  const renderNavLink = (item) => {
    const isActive = isItemActive(item);
    const linkContent = (
      <Link
        to={item.path}
        className={cn(
          "flex items-center gap-3 rounded-lg text-sm font-medium transition-all duration-200 justify-center px-0 py-2.5",
          isActive
            ? "bg-sidebar-primary text-sidebar-primary-foreground shadow-lg shadow-sidebar-primary/20"
            : "text-sidebar-foreground/60 hover:text-sidebar-foreground hover:bg-sidebar-accent",
          !collapsed && "md:justify-start md:px-3"
        )}
      >
        <item.icon className="h-4 w-4 md:h-[18px] md:w-[18px] flex-shrink-0" />
        {!collapsed && <span className="hidden md:inline truncate">{item.label}</span>}
      </Link>
    );

    if (collapsed) {
      return (
        <Tooltip key={item.path}>
          <TooltipTrigger asChild>{linkContent}</TooltipTrigger>
          <TooltipContent side="right" className="font-body">{item.label}</TooltipContent>
        </Tooltip>
      );
    }
    return <React.Fragment key={item.path}>{linkContent}</React.Fragment>;
  };

  return (
    <TooltipProvider delayDuration={0}>
      <aside className={cn(
        "fixed left-0 top-0 h-screen bg-sidebar text-sidebar-foreground z-40 hidden md:flex md:flex-col transition-all duration-300 border-r border-sidebar-border w-[72px]",
        collapsed ? "md:w-[72px]" : "md:w-[260px]"
      )}>
        <div className={cn(
          "flex items-center gap-3 h-[72px] border-b border-sidebar-border justify-center px-0",
          !collapsed && "md:justify-start md:px-5"
        )}>
          <div className="h-9 w-9 rounded-lg bg-sidebar-primary flex items-center justify-center flex-shrink-0">
            <Scale className="h-5 w-5 text-sidebar-primary-foreground" />
          </div>
          {!collapsed && (
            <div className="overflow-hidden hidden md:block">
              <h1 className="font-heading text-lg font-semibold text-sidebar-foreground tracking-tight">LexVault</h1>
              <p className="text-[10px] uppercase tracking-[0.2em] text-sidebar-foreground/50">
                {active === 'estudos' ? 'Academia' : 'Gestão Jurídica'}
              </p>
            </div>
          )}
        </div>

        <WorkspaceSwitcher collapsed={collapsed} />

        <nav className="flex-1 py-3 px-3 overflow-y-auto space-y-3">
          {sections.map((section, index) => {
            const items = section.items.filter(item => !item.permission || permissions[item.permission]);
            if (items.length === 0) return null;
            return (
              <div key={section.title || `section-${index}`} className="space-y-1">
                {section.title && !collapsed && (
                  <p className="hidden md:block px-3 pb-1 text-[10px] uppercase tracking-[0.18em] text-sidebar-foreground/40">
                    {section.title}
                  </p>
                )}
                {items.map(renderNavLink)}
              </div>
            );
          })}
        </nav>

        <div className="px-3 pb-4 space-y-1">
          <Link
            to="/sobre"
            className={cn(
              "flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition-all duration-200 justify-center px-0 md:justify-start md:px-3",
              location.pathname === '/sobre'
                ? "bg-sidebar-primary text-sidebar-primary-foreground shadow-lg shadow-sidebar-primary/20"
                : "text-sidebar-foreground/60 hover:text-sidebar-foreground hover:bg-sidebar-accent"
            )}
          >
            <Info className="h-4 w-4 md:h-[18px] md:w-[18px] flex-shrink-0" />
            {!collapsed && <span className="hidden md:inline">Sobre</span>}
          </Link>
          <Link
            to="/settings"
            className={cn(
              "flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition-all duration-200 justify-center px-0 md:justify-start md:px-3",
              location.pathname === '/settings'
                ? "bg-sidebar-primary text-sidebar-primary-foreground shadow-lg shadow-sidebar-primary/20"
                : "text-sidebar-foreground/60 hover:text-sidebar-foreground hover:bg-sidebar-accent"
            )}
          >
            <Settings className="h-4 w-4 md:h-[18px] md:w-[18px] flex-shrink-0" />
            {!collapsed && <span className="hidden md:inline">Configurações</span>}
          </Link>
          <Button
            variant="ghost"
            size="sm"
            onClick={onToggle}
            className={cn(
              "w-full text-sidebar-foreground/50 hover:text-sidebar-foreground hover:bg-sidebar-accent hidden md:flex",
              collapsed && "justify-center px-0"
            )}
          >
            {collapsed ? <ChevronRight className="h-4 w-4" /> : <><ChevronLeft className="h-4 w-4 mr-2" /> Recolher</>}
          </Button>
          <Button
            variant="ghost"
            size="sm"
            onClick={() => logout()}
            className={cn(
              "w-full text-sidebar-foreground/50 hover:text-destructive hover:bg-destructive/10",
              collapsed && "justify-center px-0"
            )}
          >
            <LogOut className="h-4 w-4" />
            {!collapsed && <span className="ml-2">Sair</span>}
          </Button>
        </div>
      </aside>
    </TooltipProvider>
  );
}
