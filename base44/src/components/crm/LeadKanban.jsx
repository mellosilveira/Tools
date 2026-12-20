import React from 'react';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import LeadCard from './LeadCard';
import { LEAD_STAGES, LEAD_STAGE_ORDER, formatLeadValue } from '@/lib/crm';

export default function LeadKanban({ leads, onEdit, onConvert, onWhatsApp, onStageChange }) {
  return (
    <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
      {LEAD_STAGE_ORDER.map(stage => {
        const items = leads.filter(lead => lead.stage === stage);
        const total = items.reduce((sum, lead) => sum + (Number(lead.estimated_value) || 0), 0);
        return (
          <div key={stage} className="rounded-xl border bg-muted/20 p-2 space-y-2 min-h-[120px]">
            <div className="px-1">
              <div className="flex items-center justify-between gap-2">
                <p className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">{LEAD_STAGES[stage]}</p>
                <span className="text-[10px] rounded-full bg-background border px-1.5 py-0.5 text-muted-foreground">{items.length}</span>
              </div>
              {total > 0 && <p className="text-[10px] text-muted-foreground mt-0.5">{formatLeadValue(total)}</p>}
            </div>

            {items.map(lead => (
              <div key={lead.id} className="space-y-1">
                <LeadCard
                  lead={lead}
                  compact
                  onEdit={onEdit}
                  onConvert={onConvert}
                  onWhatsApp={onWhatsApp}
                />
                <Select value={lead.stage} onValueChange={value => onStageChange(lead, value)}>
                  <SelectTrigger className="h-7 text-[11px]">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {LEAD_STAGE_ORDER.map(value => (
                      <SelectItem key={value} value={value}>{LEAD_STAGES[value]}</SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
            ))}

            {items.length === 0 && (
              <p className="text-[11px] text-muted-foreground/70 text-center py-4">Nenhum lead</p>
            )}
          </div>
        );
      })}
    </div>
  );
}
