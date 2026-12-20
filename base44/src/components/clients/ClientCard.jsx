import React from 'react';
import { Link } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Building2, User, Mail, Phone, ChevronRight, Briefcase } from 'lucide-react';
import { PERSON_TYPE_LABELS, CLIENT_STATUS } from '@/lib/legalLabels';
import { cn } from '@/lib/utils';

export default function ClientCard({ client, caseCount = 0 }) {
  const status = CLIENT_STATUS[client.status] || CLIENT_STATUS.ativo;
  const Icon = client.person_type === 'PJ' ? Building2 : User;

  return (
    <Link to={`/clients/${client.id}`} className="block group">
      <Card className="h-full transition-all duration-300 group-hover:shadow-lg group-hover:shadow-primary/5 group-hover:border-primary/20">
        <CardContent className="p-5 space-y-3">
          <div className="flex items-start justify-between gap-3">
            <div className="flex items-start gap-3 min-w-0">
              <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
                <Icon className="h-5 w-5 text-primary/70" />
              </div>
              <div className="min-w-0">
                <p className="font-heading font-semibold text-sm text-foreground truncate">{client.name}</p>
                <p className="text-[11px] text-muted-foreground">
                  {PERSON_TYPE_LABELS[client.person_type] || '—'} {client.document_number ? `· ${client.document_number}` : ''}
                </p>
              </div>
            </div>
            <ChevronRight className="h-4 w-4 text-muted-foreground/40 group-hover:text-primary transition-colors flex-shrink-0" />
          </div>

          <div className="flex items-center gap-2 flex-wrap">
            <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
            {caseCount > 0 && (
              <span className="inline-flex items-center gap-1 text-[11px] text-muted-foreground">
                <Briefcase className="h-3 w-3" /> {caseCount} processo{caseCount !== 1 ? 's' : ''}
              </span>
            )}
          </div>

          <div className="space-y-1 text-xs text-muted-foreground">
            {client.email && <p className="flex items-center gap-1.5 truncate"><Mail className="h-3 w-3 flex-shrink-0" /> {client.email}</p>}
            {client.phone && <p className="flex items-center gap-1.5 truncate"><Phone className="h-3 w-3 flex-shrink-0" /> {client.phone}</p>}
          </div>
        </CardContent>
      </Card>
    </Link>
  );
}
