import React, { useEffect, useState } from 'react';
import { base44 } from '@/api/base44Client';
import { useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Loader2, Upload, CircleCheck } from 'lucide-react';
import { useAccessControl } from '@/hooks/useAccessControl';
import { format } from 'date-fns';
import { PAYMENT_METHODS, formatBRL, toDate } from '@/lib/finance';
import { logFinancialAction } from '@/lib/financeActions';
import { toast } from 'sonner';

export default function PaymentDialog({ transaction, open, onClose }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [paidDate, setPaidDate] = useState('');
  const [method, setMethod] = useState('pix');
  const [file, setFile] = useState(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    setPaidDate(format(new Date(), 'yyyy-MM-dd'));
    setMethod(transaction?.payment_method || 'pix');
    setFile(null);
  }, [open, transaction]);

  const handleClose = () => {
    if (saving) return;
    onClose();
  };

  const handleSubmit = async () => {
    if (!transaction || !paidDate) {
      toast.error('Informe a data do pagamento');
      return;
    }
    setSaving(true);
    try {
      let receiptId = transaction.receipt_document_id || '';

      if (file) {
        const { file_uri } = await base44.integrations.Core.UploadPrivateFile({ file });
        const document = await base44.entities.Document.create({
          title: `Comprovante — ${transaction.description}`,
          description: `Comprovante de ${transaction.transaction_type === 'despesa_operacional' || transaction.transaction_type === 'despesa_custa_processual' ? 'pagamento de despesa' : 'recebimento'} lançado no financeiro.`,
          category: 'outro',
          confidentiality: 'interno',
          status: 'em_revisão',
          client_id: transaction.client_id || '',
          client_name: transaction.client_name || '',
          case_id: transaction.case_id || '',
          case_number: transaction.case_title || '',
          file_url: file_uri,
          file_name: file.name,
          tags: ['financeiro', 'comprovante'],
          responsible: currentUser?.full_name || '',
          company_id: currentUser?.company_id || '',
          company_name: currentUser?.company_name || '',
        });
        receiptId = document.id;
      }

      const paidAt = toDate(paidDate);
      await base44.entities.FinancialTransaction.update(transaction.id, {
        status: 'pago',
        paid_at: paidAt ? paidAt.toISOString() : new Date().toISOString(),
        payment_method: method,
        ...(receiptId ? { receipt_document_id: receiptId } : {}),
      });

      await logFinancialAction(
        'baixa_financeira',
        `Baixa financeira: ${transaction.description}`,
        currentUser,
        transaction.id
      );

      queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
      queryClient.invalidateQueries({ queryKey: ['documents'] });
      queryClient.invalidateQueries({ queryKey: ['audit-logs'] });
      toast.success('Baixa registrada');
      onClose();
    } catch {
      toast.error('Não foi possível registrar a baixa');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(next) => { if (!next) handleClose(); }}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <CircleCheck className="h-4 w-4 text-emerald-600" /> Dar baixa
          </DialogTitle>
          <DialogDescription>
            {transaction?.description} · {formatBRL(transaction?.amount)}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-2">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div className="space-y-2">
              <Label>Data do pagamento</Label>
              <Input type="date" value={paidDate} onChange={e => setPaidDate(e.target.value)} />
            </div>
            <div className="space-y-2">
              <Label>Forma de pagamento</Label>
              <Select value={method} onValueChange={setMethod}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {Object.entries(PAYMENT_METHODS).map(([value, label]) => (
                    <SelectItem key={value} value={value}>{label}</SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
          </div>

          <div className="space-y-2">
            <Label>Comprovante (opcional)</Label>
            <label className="flex items-center gap-2 h-10 px-3 rounded-md border border-input bg-background text-sm cursor-pointer hover:bg-accent/40 transition-colors">
              <Upload className="h-4 w-4 text-muted-foreground" />
              <span className="truncate text-muted-foreground">{file ? file.name : 'Selecionar arquivo'}</span>
              <input type="file" className="hidden" onChange={e => setFile(e.target.files?.[0] || null)} />
            </label>
            <p className="text-[11px] text-muted-foreground">
              O comprovante é guardado no Cofre de Documentos vinculado ao cliente e ao processo, com registro na auditoria.
            </p>
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={handleClose} disabled={saving}>Cancelar</Button>
          <Button onClick={handleSubmit} disabled={saving}>
            {saving && <Loader2 className="h-4 w-4 mr-2 animate-spin" />} Confirmar baixa
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
