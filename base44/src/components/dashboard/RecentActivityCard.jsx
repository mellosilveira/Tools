import React from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Activity, FileText, Scale, UserPlus } from 'lucide-react';
import { format } from 'date-fns';

const ICONS = { document: FileText, case: Scale, client: UserPlus };

export default function RecentActivityCard({ items = [] }) {
  return (
    <Card>
      <CardHeader className="pb-3">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          <Activity className="h-4 w-4 text-primary/70" /> Atividade Recente
        </CardTitle>
      </CardHeader>
      <CardContent>
        {items.length === 0 ? (
          <p className="text-sm text-muted-foreground text-center py-10">Nenhuma atividade ainda</p>
        ) : (
          <div className="space-y-1">
            {items.map(item => {
              const Icon = ICONS[item.type] || FileText;
              return (
                <div key={`${item.type}-${item.id}`} className="flex items-center gap-3 p-2 rounded-lg hover:bg-muted/50 transition-colors">
                  <div className="h-7 w-7 rounded-md bg-primary/5 flex items-center justify-center flex-shrink-0">
                    <Icon className="h-3.5 w-3.5 text-primary/60" />
                  </div>
                  <div className="flex-1 min-w-0">
                    <p className="text-sm font-medium truncate">{item.title}</p>
                    <p className="text-[11px] text-muted-foreground truncate">
                      {item.subtitle} · {format(new Date(item.date), 'dd/MM HH:mm')}
                    </p>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
