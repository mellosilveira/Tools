import React, { useState } from 'react';
import { Outlet, Navigate, useLocation } from 'react-router-dom';
import Sidebar from './Sidebar';
import BottomNav from './BottomNav';
import { cn } from '@/lib/utils';
import { useAccessControl } from '@/hooks/useAccessControl';

const STUDY_ONLY_ROLES = ['admin_estudos', 'estudante'];
const SHARED_PATHS = ['/settings', '/sobre'];
const CLIENT_PORTAL_ROLE = 'convidado';

export default function AppLayout() {
  const [collapsed, setCollapsed] = useState(false);
  const { role } = useAccessControl();
  const location = useLocation();

  const isStudyOnly = STUDY_ONLY_ROLES.includes(role);
  const isStudyRoute = location.pathname.startsWith('/training');
  const isSharedRoute = SHARED_PATHS.includes(location.pathname);

  if (role === CLIENT_PORTAL_ROLE) {
    return <Navigate to="/portal" replace />;
  }

  if (isStudyOnly && !isStudyRoute && !isSharedRoute) {
    return <Navigate to="/training" replace />;
  }

  return (
    <div className="min-h-screen bg-background">
      <Sidebar collapsed={collapsed} onToggle={() => setCollapsed(!collapsed)} />
      <main className={cn(
        "transition-all duration-300 min-h-screen",
        collapsed ? "md:ml-[72px]" : "md:ml-[260px]"
      )}>
        <div className="p-4 md:p-6 lg:p-8 max-w-[1400px] mx-auto pb-24 md:pb-8">
          <Outlet />
        </div>
      </main>
      <BottomNav />
    </div>
  );
}
