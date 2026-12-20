import React from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { AlertTriangle } from 'lucide-react';
import { format } from 'date-fns';

export default function ExpiringDocumentsCard({ documents = [], onSelect }) {
  const expiring = documents
    .filter(doc => doc.expiry_date && new Date(doc.expiry_date) >= new Date())
    .sort((a, b) => new Date(a.expiry_date) - new Date(b.expiry_date))
    .slice(0, 4);

  return (
    <Card>
      <CardHeader className="pb-3">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          <AlertTriangle className="h-4 w-4 text-amber-500" /> Próximos Vencimentos
        </CardTitle>
      </CardHeader>
      <CardContent>
        {expiring.length === 0 ? (
          <p className="text-sm text-muted-foreground text-center py-10">Nenhum documento com vencimento próximo</p>
        ) : (
          <div className="space-y-2">
            {expiring.map(doc => (
              <div
                key={doc.id}
                className="p-3 rounded-lg bg-muted/50 cursor-pointer hover:bg-muted transition-colors"
                onClick={() => onSelect(doc)}
              >
                <p className="font-medium text-sm line-clamp-1">{doc.title}</p>
                <p className="text-[11px] text-amber-600 mt-0.5">
                  Vence em {format(new Date(doc.expiry_date), 'dd/MM/yyyy')}
                </p>
              </div>
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
