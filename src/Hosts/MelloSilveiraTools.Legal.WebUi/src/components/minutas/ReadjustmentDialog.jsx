import React from 'react';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import MonetaryCalculator from '@/components/tools/MonetaryCalculator';
import { READJUSTMENT_INDEXES } from '@/lib/minutas';

export default function ReadjustmentDialog({ open, onClose, contract }) {
  const index = READJUSTMENT_INDEXES.find((item) => item.value === contract?.readjustment_index);

  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
      <DialogContent className="max-w-4xl max-h-[94vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>Simular reajuste — {contract?.title}</DialogTitle>
          <DialogDescription>
            Calculadora oficial com séries públicas do Banco Central, já preenchida com o índice {index?.label || ''} e a data inicial do contrato.
          </DialogDescription>
        </DialogHeader>
        <MonetaryCalculator
          initialCaseId={contract?.case_id || ''}
          initialIndex={index?.monetary || 'ipca'}
          initialStartDate={contract?.start_date || ''}
        />
      </DialogContent>
    </Dialog>
  );
}
