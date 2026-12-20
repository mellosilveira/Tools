import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { MessageCircle, Pencil, UserPlus, ArrowRight } from 'lucide-react';
import { LEAD_ORIGINS, LEAD_STAGES, LEAD_STAGE_ORDER, LEAD_STAGE_STYLES, formatLeadValue } from '@/lib/crm';
import { cn } from '@/lib/utils';

export default function LeadList({ leads, onEdit, onConvert, onWhatsApp, onStageChange }) {
  return (
    <div className="rounded-xl border bg-card divide-y">
      {leads.map(lead => (
        <div key={lead.id} className="p-3 flex flex-wrap items-center gap-3">
          <div className="min-w-0 flex-1">
            <p className="text-sm font-medium truncate">{lead.name}</p>
            <p className="text-[11px] text-muted-foreground truncate">
              {[lead.practice_area, LEAD_ORIGINS[lead.origin], lead.phone].filter(Boolean).join(' · ')}
            </p>
          </div>

          <span className="text-xs font-medium text-foreground/80 w-28">{formatLeadValue(lead.estimated_value)}</span>

          <Badge variant="outline" className={cn('text-[10px] border', LEAD_STAGE_STYLES[lead.stage])}>
            {LEAD_STAGES[lead.stage] || 'Lead'}
          </Badge>

          <Select value={lead.stage} onValueChange={value => onStageChange(lead, value)}>
            <SelectTrigger className="h-8 w-[150px] text-xs"><SelectValue /></SelectTrigger>
            <SelectContent>
              {LEAD_STAGE_ORDER.map(value => (
                <SelectItem key={value} value={value}>{LEAD_STAGES[value]}</SelectItem>
              ))}
            </SelectContent>
          </Select>

          <div className="flex items-center gap-1">
            <Button size="sm" variant="ghost" className="h-8 px-2" onClick={() => onWhatsApp(lead)} title="WhatsApp">
              <MessageCircle className="h-3.5 w-3.5" />
            </Button>
            <Button size="sm" variant="ghost" className="h-8 px-2" onClick={() => onEdit(lead)} title="Editar">
              <Pencil className="h-3.5 w-3.5" />
            </Button>
            <Button
              size="sm"
              variant="outline"
              className="h-8 text-xs"
              onClick={() => onConvert(lead)}
              disabled={!!lead.converted_client_id}
            >
              {lead.converted_client_id
                ? <><ArrowRight className="h-3.5 w-3.5 mr-1" /> Convertido</>
                : <><UserPlus className="h-3.5 w-3.5 mr-1" /> Converter</>}
            </Button>
          </div>
        </div>
      ))}
    </div>
  );
}
