import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  MessageCircle, Pencil, UserPlus, Phone, Building2, User, ArrowRight,
} from 'lucide-react';
import { LEAD_ORIGINS, LEAD_STAGES, formatLeadValue } from '@/lib/crm';

export default function LeadCard({ lead, onEdit, onConvert, onWhatsApp, compact = false }) {
  const Icon = lead.person_type === 'PJ' ? Building2 : User;
  const converted = !!lead.converted_client_id;

  return (
    <div className="rounded-xl border bg-card p-3 space-y-2">
      <div className="flex items-start justify-between gap-2">
        <div className="flex items-start gap-2 min-w-0">
          <div className="h-8 w-8 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
            <Icon className="h-4 w-4 text-primary/70" />
          </div>
          <div className="min-w-0">
            <p className="text-sm font-medium leading-snug truncate">{lead.name}</p>
            <p className="text-[11px] text-muted-foreground truncate">
              {[lead.practice_area, LEAD_ORIGINS[lead.origin]].filter(Boolean).join(' · ')}
            </p>
          </div>
        </div>
        <Badge variant="outline" className="text-[10px] flex-shrink-0">
          {LEAD_STAGES[lead.stage] || 'Lead'}
        </Badge>
      </div>

      {!compact && lead.summary && (
        <p className="text-xs text-muted-foreground line-clamp-2">{lead.summary}</p>
      )}

      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px] text-muted-foreground">
        <span className="font-medium text-foreground/80">{formatLeadValue(lead.estimated_value)}</span>
        {lead.phone && <span className="flex items-center gap-1"><Phone className="h-3 w-3" />{lead.phone}</span>}
        {lead.responsible_name && <span className="truncate max-w-[140px]">{lead.responsible_name}</span>}
      </div>

      <div className="flex flex-wrap items-center gap-1 pt-1">
        <Button size="sm" variant="ghost" className="h-7 px-2" onClick={() => onWhatsApp(lead)} title="Conversar no WhatsApp">
          <MessageCircle className="h-3.5 w-3.5" />
        </Button>
        <Button size="sm" variant="ghost" className="h-7 px-2" onClick={() => onEdit(lead)} title="Editar lead">
          <Pencil className="h-3.5 w-3.5" />
        </Button>
        <Button
          size="sm"
          variant={converted ? 'ghost' : 'outline'}
          className="h-7 px-2 text-xs ml-auto"
          onClick={() => onConvert(lead)}
          disabled={converted}
        >
          {converted
            ? <><ArrowRight className="h-3.5 w-3.5 mr-1" /> Convertido</>
            : <><UserPlus className="h-3.5 w-3.5 mr-1" /> Converter</>}
        </Button>
      </div>
    </div>
  );
}
