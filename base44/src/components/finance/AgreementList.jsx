import React, { useMemo, useState } from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { FileSignature, Pencil, Plus } from 'lucide-react';
import AgreementForm from './AgreementForm';
import { AGREEMENT_STATUS, BILLING_MODELS, formatBRL, formatFinanceDate, isRevenue } from '@/lib/finance';
import { cn } from '@/lib/utils';

export default function AgreementList({ agreements = [], transactions = [] }) {
  const [editing, setEditing] = useState(null);
  const [creating, setCreating] = useState(false);

  const statsByAgreement = useMemo(() => {
    const map = {};
    transactions.forEach(transaction => {
      if (!transaction.fee_agreement_id) return;
      const bucket = map[transaction.fee_agreement_id] || { total: 0, paid: 0, count: 0, paidCount: 0 };
      if (isRevenue(transaction) && transaction.status !== 'cancelado') {
        bucket.total += Number(transaction.amount) || 0;
        bucket.count += 1;
        if (transaction.status === 'pago') {
          bucket.paid += Number(transaction.amount) || 0;
          bucket.paidCount += 1;
        }
      }
      map[transaction.fee_agreement_id] = bucket;
    });
    return map;
  }, [transactions]);

  return (
    <div className="space-y-3">
      <div className="flex justify-end">
        <Button size="sm" onClick={() => setCreating(true)}>
          <Plus className="h-4 w-4 mr-2" /> Novo contrato
        </Button>
      </div>

      {agreements.length === 0 ? (
        <Card>
          <CardContent className="py-14 text-center">
            <FileSignature className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
            <p className="text-sm text-muted-foreground">Nenhum contrato de honorários cadastrado</p>
          </CardContent>
        </Card>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-3">
          {agreements.map(agreement => {
            const status = AGREEMENT_STATUS[agreement.status] || AGREEMENT_STATUS.ativo;
            const stats = statsByAgreement[agreement.id] || { total: 0, paid: 0, count: 0, paidCount: 0 };
            return (
              <Card key={agreement.id} className="p-4 space-y-2">
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="text-sm font-semibold truncate">{agreement.title}</p>
                    <p className="text-[11px] text-muted-foreground truncate">
                      {agreement.client_name || 'Cliente'} {agreement.case_title ? `· ${agreement.case_title}` : ''}
                    </p>
                  </div>
                  <Badge variant="outline" className={cn('text-[10px] border flex-shrink-0', status.className)}>{status.label}</Badge>
                </div>
                <div className="flex items-baseline justify-between">
                  <span className="font-heading text-lg font-bold">{formatBRL(agreement.total_value)}</span>
                  <span className="text-[11px] text-muted-foreground">{BILLING_MODELS[agreement.billing_model]}</span>
                </div>
                <div className="text-[11px] text-muted-foreground">
                  {stats.count > 0
                    ? `${stats.paidCount}/${stats.count} parcelas pagas · recebido ${formatBRL(stats.paid)}`
                    : `Sem parcelas geradas${agreement.first_due_date ? ` · 1º venc. ${formatFinanceDate(agreement.first_due_date)}` : ''}`}
                </div>
                <div className="flex justify-end">
                  <Button size="sm" variant="ghost" onClick={() => setEditing(agreement)}>
                    <Pencil className="h-3.5 w-3.5 mr-1.5" /> Editar
                  </Button>
                </div>
              </Card>
            );
          })}
        </div>
      )}

      <Dialog open={creating} onOpenChange={setCreating}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Novo contrato de honorários</DialogTitle></DialogHeader>
          <AgreementForm onDone={() => setCreating(false)} onCancel={() => setCreating(false)} />
        </DialogContent>
      </Dialog>

      <Dialog open={!!editing} onOpenChange={(open) => { if (!open) setEditing(null); }}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Editar contrato</DialogTitle></DialogHeader>
          {editing && <AgreementForm agreement={editing} onDone={() => setEditing(null)} onCancel={() => setEditing(null)} />}
        </DialogContent>
      </Dialog>
    </div>
  );
}
