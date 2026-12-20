import React from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { cn } from '@/lib/utils';

export default function ReportKpi({ label, value, hint, icon: Icon, tone = 'default' }) {
  const tones = {
    default: 'text-foreground',
    positive: 'text-emerald-600',
    warning: 'text-amber-600',
    danger: 'text-red-600',
    primary: 'text-primary',
  };

  return (
    <Card>
      <CardContent className="p-4 space-y-1">
        <div className="flex items-center justify-between gap-2">
          <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">{label}</p>
          {Icon && <Icon className="h-4 w-4 text-muted-foreground/50" />}
        </div>
        <p className={cn('font-heading text-2xl font-bold leading-tight', tones[tone])}>{value}</p>
        {hint && <p className="text-[11px] text-muted-foreground">{hint}</p>}
      </CardContent>
    </Card>
  );
}
