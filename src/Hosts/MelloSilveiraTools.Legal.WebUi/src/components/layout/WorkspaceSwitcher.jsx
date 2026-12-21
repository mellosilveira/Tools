import React from 'react';
import { Building2, GraduationCap } from 'lucide-react';
import { cn } from '@/lib/utils';
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip';
import { useWorkspace } from '@/hooks/useWorkspace';

const WORKSPACES = [
  { key: 'juridico', label: 'Jurídico', icon: Building2 },
  { key: 'estudos', label: 'Estudos', icon: GraduationCap },
];

export default function WorkspaceSwitcher({ collapsed = false, variant = 'sidebar' }) {
  const { active, canStudy, canLegal, switchWorkspace } = useWorkspace();

  if (!canStudy || !canLegal) return null;

  if (variant === 'mobile') {
    return (
      <div className="flex items-center gap-1 rounded-lg bg-muted p-0.5">
        {WORKSPACES.map(({ key, label, icon: Icon }) => (
          <button
            key={key}
            onClick={() => switchWorkspace(key)}
            className={cn(
              'flex items-center gap-1 px-2 py-1 rounded-md text-[10px] font-semibold transition-colors',
              active === key ? 'bg-background shadow-sm text-foreground' : 'text-muted-foreground'
            )}
          >
            <Icon className="h-3 w-3" /> {label}
          </button>
        ))}
      </div>
    );
  }

  if (collapsed) {
    return (
      <div className="flex flex-col items-center gap-1 py-2">
        {WORKSPACES.map(({ key, label, icon: Icon }) => (
          <Tooltip key={key}>
            <TooltipTrigger asChild>
              <button
                onClick={() => switchWorkspace(key)}
                className={cn(
                  'h-9 w-9 rounded-lg flex items-center justify-center transition-colors',
                  active === key
                    ? 'bg-sidebar-primary text-sidebar-primary-foreground'
                    : 'text-sidebar-foreground/50 hover:text-sidebar-foreground hover:bg-sidebar-accent'
                )}
              >
                <Icon className="h-4 w-4" />
              </button>
            </TooltipTrigger>
            <TooltipContent side="right" className="font-body">{label}</TooltipContent>
          </Tooltip>
        ))}
      </div>
    );
  }

  return (
    <div className="px-3 pt-3">
      <div className="grid grid-cols-2 gap-1 rounded-lg bg-sidebar-accent/60 p-1">
        {WORKSPACES.map(({ key, label, icon: Icon }) => (
          <button
            key={key}
            onClick={() => switchWorkspace(key)}
            className={cn(
              'flex flex-col items-center gap-1 rounded-md py-2 text-[10px] font-semibold uppercase tracking-wide transition-colors',
              active === key
                ? 'bg-sidebar-primary text-sidebar-primary-foreground shadow-sm'
                : 'text-sidebar-foreground/55 hover:text-sidebar-foreground'
            )}
          >
            <Icon className="h-3.5 w-3.5" />
            {label}
          </button>
        ))}
      </div>
    </div>
  );
}
