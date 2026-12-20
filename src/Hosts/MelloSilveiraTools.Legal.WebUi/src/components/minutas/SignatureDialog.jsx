import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Loader2, ExternalLink, MessageCircle, UploadCloud, Link2, ShieldCheck } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import WhatsAppDialog from '@/components/whatsapp/WhatsAppDialog';
import { GOVBR_ASSINADOR_URL } from '@/lib/minutas';

export default function SignatureDialog({ open, onClose, contract, client, onUpdated }) {
  const { currentUser } = useAccessControl();
  const [url, setUrl] = useState('');
  const [savingUrl, setSavingUrl] = useState(false);
  const [requesting, setRequesting] = useState(false);
  const [requestCreated, setRequestCreated] = useState(false);
  const [waOpen, setWaOpen] = useState(false);

  useEffect(() => {
    if (!open) return;
    setUrl(contract?.external_signature_url || '');
    setRequestCreated(false);
  }, [open, contract?.external_signature_url]);

  const saveExternalUrl = async () => {
    if (!url.trim()) {
      toast.error('Cole o link de assinatura da plataforma utilizada');
      return;
    }
    setSavingUrl(true);
    try {
      await apiClient.entities.ContractDocument.update(contract.id, {
        external_signature_url: url.trim(),
        signature_method: 'link_externo',
        updated_at: new Date().toISOString(),
      });
      toast.success('Link de assinatura salvo');
      onUpdated?.();
    } catch {
      toast.error('Não foi possível salvar o link');
    } finally {
      setSavingUrl(false);
    }
  };

  const requestSignedCopy = async () => {
    setRequesting(true);
    try {
      await apiClient.entities.DocumentRequest.create({
        company_id: currentUser?.company_id || '',
        client_id: contract.client_id,
        client_name: contract.client_name || client?.name || '',
        case_id: contract.case_id || '',
        case_title: contract.case_title || '',
        title: `Devolver assinado: ${contract.title}`,
        instructions: 'Baixe o documento, assine gratuitamente no Assinador GOV.BR (conta Prata ou Ouro) e envie o PDF assinado por aqui.',
        status: 'pendente',
        created_by_user_id: currentUser?.id || '',
        created_by_name: currentUser?.full_name || '',
        created_at: new Date().toISOString(),
      });
      setRequestCreated(true);
      toast.success('Solicitação criada no Portal do Cliente');
    } catch {
      toast.error('Não foi possível criar a solicitação no Portal');
    } finally {
      setRequesting(false);
    }
  };

  return (
    <>
      <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
        <DialogContent className="max-w-xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Preparar para assinatura</DialogTitle>
            <DialogDescription>
              Assinatura eletrônica gratuita nos termos da Lei nº 14.063/2020, com conta GOV.BR nível Prata ou Ouro.
            </DialogDescription>
          </DialogHeader>

          <div className="space-y-4">
            <div className="rounded-lg border bg-muted/20 p-3 space-y-2">
              <p className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">Passo a passo</p>
              <ol className="text-sm space-y-1.5 list-decimal list-inside text-foreground/90">
                <li>Na tela da minuta, use “Imprimir / PDF” e salve o documento em PDF.</li>
                <li>Abra o Assinador Eletrônico GOV.BR e entre com sua conta Prata ou Ouro.</li>
                <li>Assine o PDF, baixe o arquivo assinado e arquive no Cofre pelo botão “Arquivar PDF Assinado”.</li>
              </ol>
              <Button asChild size="sm" className="mt-1">
                <a href={GOVBR_ASSINADOR_URL} target="_blank" rel="noreferrer">
                  <ShieldCheck className="h-3.5 w-3.5 mr-1.5" /> Abrir Assinador GOV.BR
                  <ExternalLink className="h-3 w-3 ml-1.5" />
                </a>
              </Button>
            </div>

            <div className="space-y-1.5">
              <Label className="flex items-center gap-1.5">
                <Link2 className="h-3.5 w-3.5 text-muted-foreground" /> Link de plataforma externa (opcional)
              </Label>
              <div className="flex gap-2">
                <Input
                  value={url}
                  onChange={(event) => setUrl(event.target.value)}
                  placeholder="https://app.clicksign.com/... ou zapsign/docusign"
                />
                <Button variant="outline" onClick={saveExternalUrl} disabled={savingUrl}>
                  {savingUrl ? <Loader2 className="h-4 w-4 animate-spin" /> : 'Salvar'}
                </Button>
              </div>
              <p className="text-[11px] text-muted-foreground">
                Se o escritório já usa Clicksign, ZapSign ou DocuSign, cole aqui o link gerado por eles.
              </p>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
              <Button variant="outline" onClick={requestSignedCopy} disabled={requesting || requestCreated}>
                {requesting ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <UploadCloud className="h-4 w-4 mr-1.5" />}
                {requestCreated ? 'Solicitação enviada ao Portal' : 'Solicitar devolução no Portal'}
              </Button>
              <Button variant="outline" onClick={() => setWaOpen(true)}>
                <MessageCircle className="h-4 w-4 mr-1.5" /> Enviar instruções no WhatsApp
              </Button>
            </div>

            <p className="text-[11px] text-muted-foreground">
              O cliente recebe a solicitação no Portal do Cliente e pode devolver o PDF assinado com segurança.
            </p>
          </div>
        </DialogContent>
      </Dialog>

      <WhatsAppDialog
        open={waOpen}
        onClose={() => setWaOpen(false)}
        client={client || { name: contract?.client_name }}
        legalCase={contract?.case_id ? { client_id: contract.client_id, title: contract.case_title } : null}
        defaultTemplate="documentos"
      />
    </>
  );
}
