import React from 'react';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Printer } from 'lucide-react';
import { paragraphsOf } from '@/lib/minutas';

export default function PrintPreviewDialog({ open, onClose, contract, content, companyName }) {
  const lines = paragraphsOf(content);

  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
      <DialogContent className="max-w-4xl max-h-[94vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>Visualização para impressão</DialogTitle>
          <DialogDescription>
            Folha A4 com margens jurídicas. Use “Imprimir” e escolha “Salvar como PDF” no destino.
          </DialogDescription>
        </DialogHeader>

        <div className="flex justify-end">
          <Button onClick={() => window.print()}>
            <Printer className="h-4 w-4 mr-1.5" /> Imprimir / Salvar PDF
          </Button>
        </div>

        <div className="overflow-x-auto bg-muted/30 p-3 rounded-lg">
          <div
            className="minuta-print-sheet bg-white text-black mx-auto shadow-sm"
            style={{ width: '210mm', maxWidth: '100%', minHeight: '297mm', padding: '30mm 20mm 20mm 30mm' }}
          >
            <div className="mb-6 pb-2 border-b border-black/15 flex items-center justify-between text-[10px] uppercase tracking-wider text-black/50">
              <span>{companyName || 'Escritório'}</span>
              <span>{contract?.title || 'Minuta'}</span>
            </div>
            <div style={{ fontFamily: '"Times New Roman", Times, serif', fontSize: '12pt', lineHeight: 1.6 }}>
              {lines.map((line, index) => (
                <p key={index} style={{ margin: '0 0 8pt 0', textAlign: 'justify', minHeight: '1em' }}>
                  {line || '\u00a0'}
                </p>
              ))}
            </div>
            <div className="mt-8 pt-2 border-t border-black/15 text-[10px] text-black/50 flex items-center justify-between">
              <span>Documento gerado pelo sistema do escritório</span>
              <span>{contract?.client_name || ''}</span>
            </div>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  );
}
