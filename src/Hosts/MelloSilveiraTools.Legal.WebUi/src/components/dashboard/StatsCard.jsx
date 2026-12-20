import React from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { cn } from '@/lib/utils';

export default function StatsCard({ title, value, icon: Icon, trend, className }) {
  return (
    <Card className={cn("overflow-hidden group hover:shadow-lg hover:shadow-primary/5 transition-all duration-300", className)}>
      <CardContent className="p-5">
        <div className="flex items-start justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-muted-foreground">{title}</p>
            <p className="text-3xl font-heading font-bold text-foreground mt-1">{value}</p>
            {trend && <p className="text-xs text-muted-foreground mt-1">{trend}</p>}
          </div>
          <div className="h-11 w-11 rounded-xl bg-primary/5 flex items-center justify-center group-hover:bg-primary/10 transition-colors">
            <Icon className="h-5 w-5 text-primary/60" />
          </div>
        </div>
      </CardContent>
    </Card>
  );
}
