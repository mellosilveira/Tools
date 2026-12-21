import React from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { Calendar, User, Hash } from 'lucide-react';
import ConfidentialityBadge from './ConfidentialityBadge';
import StatusBadge from './StatusBadge';
import CategoryIcon from './CategoryIcon';

const categoryLabels = {
  contrato: 'Contrato', procuração: 'Procuração', petição: 'Petição',
  parecer: 'Parecer', notificação: 'Notificação', certidão: 'Certidão',
  escritura: 'Escritura', acordo: 'Acordo', sentença: 'Sentença',
  recurso: 'Recurso', outro: 'Outro',
};

export default function DocumentCard({ document, onClick }) {
  return (
    <Card
      className="group cursor-pointer hover:shadow-lg hover:shadow-primary/5 transition-all duration-300 hover:-translate-y-0.5 border-border/60"
      onClick={() => onClick?.(document)}
    >
      <CardContent className="p-5">
        <div className="flex items-start justify-between mb-3">
          <div className="flex items-center gap-2.5">
            <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center group-hover:bg-primary/10 transition-colors">
              <CategoryIcon category={document.category} className="h-5 w-5 text-primary/70" />
            </div>
            <div>
              <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">
                {categoryLabels[document.category] || document.category}
              </p>
              <h3 className="font-heading font-semibold text-foreground leading-tight line-clamp-1">
                {document.title}
              </h3>
            </div>
          </div>
          <ConfidentialityBadge level={document.confidentiality} />
        </div>

        {document.description && (
          <p className="text-sm text-muted-foreground line-clamp-2 mb-3 leading-relaxed">
            {document.description}
          </p>
        )}

        <div className="flex items-center gap-4 text-xs text-muted-foreground mb-3">
          {document.client_name && (
            <span className="flex items-center gap-1">
              <User className="h-3 w-3" /> {document.client_name}
            </span>
          )}
          {document.case_number && (
            <span className="flex items-center gap-1">
              <Hash className="h-3 w-3" /> {document.case_number}
            </span>
          )}
          <span className="flex items-center gap-1">
            <Calendar className="h-3 w-3" />
            {format(new Date(document.created_date), "dd MMM yyyy", { locale: ptBR })}
          </span>
        </div>

        <div className="flex items-center justify-between">
          <StatusBadge status={document.status} />
          {document.tags?.length > 0 && (
            <div className="flex gap-1">
              {document.tags.slice(0, 2).map(tag => (
                <span key={tag} className="text-[10px] px-2 py-0.5 bg-muted rounded-full text-muted-foreground">
                  {tag}
                </span>
              ))}
              {document.tags.length > 2 && (
                <span className="text-[10px] px-2 py-0.5 bg-muted rounded-full text-muted-foreground">
                  +{document.tags.length - 2}
                </span>
              )}
            </div>
          )}
        </div>
      </CardContent>
    </Card>
  );
}
