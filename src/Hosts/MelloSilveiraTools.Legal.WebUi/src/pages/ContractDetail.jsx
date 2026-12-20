import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useParams } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import BackHeader from '@/components/layout/BackHeader';
import ContractEditorCard from '@/components/minutas/ContractEditorCard';
import ContractMetaCard from '@/components/minutas/ContractMetaCard';
import ContractStatusBadge from '@/components/minutas/ContractStatusBadge';
import MinutaAiDialog from '@/components/minutas/MinutaAiDialog';
import SignatureDialog from '@/components/minutas/SignatureDialog';
import ArchiveSignedDialog from '@/components/minutas/ArchiveSignedDialog';
import PrintPreviewDialog from '@/components/minutas/PrintPreviewDialog';
import ReadjustmentDialog from '@/components/minutas/ReadjustmentDialog';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  DOC_TYPES, SIGNATURE_METHODS, READJUSTMENT_INDEXES, downloadWordDoc, contractDaysToExpire,
} from '@/lib/minutas';
import { FileSignature, Archive, Calculator, ExternalLink, User, Scale, Loader2, Lock, Link2 } from 'lucide-react';
import { toast } from 'sonner';

const docTypeLabel = (value) => DOC_TYPES.find((item) => item.value === value)?.label || 'Minuta';
const signatureLabel = (value) => SIGNATURE_METHODS.find((item) => item.value === value)?.label || '—';
const indexLabel = (value) => READJUSTMENT_INDEXES.find((item) => item.value === value)?.label || '—';

const formatDate = (value) => {
  if (!value) return '—';
  const parts = String(value).slice(0, 10).split('-');
  return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : String(value);
};

export default function ContractDetail() {
  const { id } = useParams();
  const queryClient = useQueryClient();
  const { currentUser, canAccessMinutas, isLoading: loadingAccess } = useAccessControl();
  const [content, setContent] = useState('');
  const [saving, setSaving] = useState(false);
  const [metaSaving, setMetaSaving] = useState(false);
  const [printOpen, setPrintOpen] = useState(false);
  const [aiTask, setAiTask] = useState(null);
  const [signOpen, setSignOpen] = useState(false);
  const [archiveOpen, setArchiveOpen] = useState(false);
  const [readjustOpen, setReadjustOpen] = useState(false);

  const { data: contract, isLoading } = useQuery({
    queryKey: ['contract', id],
    queryFn: async () => {
      const rows = await apiClient.entities.ContractDocument.filter({ id });
      return rows[0] || null;
    },
    enabled: !!id,
  });

  const { data: client } = useQuery({
    queryKey: ['client', contract?.client_id],
    queryFn: async () => {
      const rows = await apiClient.entities.Client.filter({ id: contract.client_id });
      return rows[0] || null;
    },
    enabled: !!contract?.client_id,
  });

  const { data: legalCase } = useQuery({
    queryKey: ['case-for-minuta', contract?.case_id],
    queryFn: async () => {
      const rows = await apiClient.entities.LegalCase.filter({ id: contract.case_id });
      return rows[0] || null;
    },
    enabled: !!contract?.case_id,
  });

  useEffect(() => {
    if (contract?.id) setContent(contract.rendered_content || '');
  }, [contract?.id]);

  useEffect(() => {
    if (!isLoading && !contract) {
      const meta = document.createElement('meta');
      meta.name = 'prerender-status-code';
      meta.content = '404';
      document.head.appendChild(meta);
      return () => meta.remove();
    }
  }, [isLoading, contract]);

  const persist = async (patch, message) => {
    await apiClient.entities.ContractDocument.update(contract.id, {
      ...patch,
      updated_at: new Date().toISOString(),
    });
    queryClient.invalidateQueries({ queryKey: ['contract', id] });
    queryClient.invalidateQueries({ queryKey: ['contracts'] });
    if (message) toast.success(message);
  };

  const handleSave = async () => {
    setSaving(true);
    try {
      await persist({ rendered_content: content }, 'Minuta salva');
    } catch {
      toast.error('Não foi possível salvar a minuta');
    } finally {
      setSaving(false);
    }
  };

  const handleNewVersion = async () => {
    setSaving(true);
    try {
      await persist(
        { rendered_content: content, version_number: Number(contract.version_number || 1) + 1 },
        'Nova versão salva',
      );
    } catch {
      toast.error('Não foi possível salvar a nova versão');
    } finally {
      setSaving(false);
    }
  };

  const handleMetaSave = async (patch) => {
    setMetaSaving(true);
    try {
      await persist(patch, 'Dados do contrato atualizados');
    } catch {
      toast.error('Não foi possível salvar os dados do contrato');
    } finally {
      setMetaSaving(false);
    }
  };

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(content);
      toast.success('Texto copiado');
    } catch {
      toast.error('Não foi possível copiar o texto');
    }
  };

  const prepareSignature = async () => {
    if (contract.lifecycle_status !== 'aguardando_assinatura') {
      try {
        await persist({ lifecycle_status: 'aguardando_assinatura' }, 'Contrato aguardando assinatura');
      } catch {
        toast.error('Não foi possível atualizar a etapa do contrato');
      }
    }
    setSignOpen(true);
  };

  if (loadingAccess || isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-10 w-56" />
        <Skeleton className="h-24 rounded-xl" />
        <Skeleton className="h-96 rounded-xl" />
      </div>
    );
  }

  if (!canAccessMinutas) {
    return (
      <div className="py-24 text-center">
        <Lock className="h-10 w-10 text-muted-foreground/30 mx-auto mb-3" />
        <p className="font-heading text-lg font-semibold">Módulo restrito</p>
        <p className="text-sm text-muted-foreground mt-1">Seu perfil não tem acesso a minutas e contratos.</p>
      </div>
    );
  }

  if (!contract) {
    return (
      <div className="text-center py-24">
        <p className="font-heading text-lg font-semibold">Minuta não encontrada</p>
        <p className="text-sm text-muted-foreground mt-1">Este documento pode ter sido removido ou pertence a outro escritório.</p>
        <Button variant="outline" className="mt-4" asChild>
          <Link to="/minutas">Voltar para Minutas & Contratos</Link>
        </Button>
      </div>
    );
  }

  const days = contractDaysToExpire(contract);

  return (
    <div className="space-y-5">
      <BackHeader title="Minuta / Contrato" backPath="/minutas" />

      <div className="flex flex-col lg:flex-row lg:items-start justify-between gap-3">
        <div className="min-w-0">
          <h1 className="font-heading text-2xl font-bold">{contract.title}</h1>
          <div className="flex items-center gap-2 mt-1.5 flex-wrap">
            <ContractStatusBadge status={contract.lifecycle_status} />
            <Badge variant="outline" className="text-[10px]">{docTypeLabel(contract.doc_type)}</Badge>
            <Badge variant="outline" className="text-[10px] capitalize">{contract.confidentiality_level}</Badge>
            <span className="text-xs text-muted-foreground">v{contract.version_number || 1}</span>
            {days !== null && days >= 0 && days <= 30 && (
              <Badge variant="outline" className="text-[10px] border-amber-200 bg-amber-50 text-amber-700">
                vence em {days} dia(s)
              </Badge>
            )}
          </div>
          <div className="flex items-center gap-3 mt-2 flex-wrap text-xs text-muted-foreground">
            {client ? (
              <Link to={`/clients/${client.id}`} className="inline-flex items-center gap-1 hover:text-primary">
                <User className="h-3.5 w-3.5" /> {client.name}
              </Link>
            ) : (
              <span className="inline-flex items-center gap-1"><User className="h-3.5 w-3.5" /> {contract.client_name || 'Sem cliente'}</span>
            )}
            {legalCase && (
              <Link to={`/cases/${legalCase.id}`} className="inline-flex items-center gap-1 hover:text-primary">
                <Scale className="h-3.5 w-3.5" /> {legalCase.title}
              </Link>
            )}
            {contract.template_title && <span>Modelo: {contract.template_title}</span>}
          </div>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <div className="lg:col-span-2">
          <ContractEditorCard
            contract={contract}
            content={content}
            onChange={setContent}
            onSave={handleSave}
            onNewVersion={handleNewVersion}
            saving={saving}
            onPrint={() => setPrintOpen(true)}
            onDownload={() => downloadWordDoc({ title: contract.title, content })}
            onCopy={handleCopy}
            onOpenAi={(task) => setAiTask(task)}
          />
        </div>

        <div className="space-y-4">
          <Card>
            <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Ações</CardTitle></CardHeader>
            <CardContent className="space-y-2">
              <Button className="w-full" onClick={prepareSignature}>
                <FileSignature className="h-4 w-4 mr-1.5" /> Preparar para Assinatura
              </Button>
              <Button variant="outline" className="w-full" onClick={() => setArchiveOpen(true)}>
                <Archive className="h-4 w-4 mr-1.5" /> Arquivar PDF Assinado
              </Button>
              {contract.readjustment_index && contract.readjustment_index !== 'nenhum' && (
                <Button variant="outline" className="w-full" onClick={() => setReadjustOpen(true)}>
                  <Calculator className="h-4 w-4 mr-1.5" /> Simular Reajuste (BCB)
                </Button>
              )}
              {contract.external_signature_url && (
                <Button variant="outline" className="w-full" asChild>
                  <a href={contract.external_signature_url} target="_blank" rel="noreferrer">
                    <Link2 className="h-4 w-4 mr-1.5" /> Abrir link de assinatura
                  </a>
                </Button>
              )}
              {contract.final_vault_document_id && (
                <Button variant="ghost" className="w-full text-primary" asChild>
                  <Link to="/documents">
                    <ExternalLink className="h-4 w-4 mr-1.5" /> PDF assinado no Cofre
                  </Link>
                </Button>
              )}
              <div className="pt-2 border-t text-[11px] text-muted-foreground space-y-1">
                <p>Assinatura prevista: {signatureLabel(contract.signature_method)}</p>
                <p>Responsável: {contract.responsible_name || currentUser?.full_name || '—'}</p>
                <p>Vigência: {formatDate(contract.start_date)} → {formatDate(contract.expiration_date)}</p>
                <p>Reajuste: {indexLabel(contract.readjustment_index)}</p>
              </div>
            </CardContent>
          </Card>

          <ContractMetaCard contract={contract} onSave={handleMetaSave} saving={metaSaving} />
        </div>
      </div>

      <PrintPreviewDialog
        open={printOpen}
        onClose={() => setPrintOpen(false)}
        contract={contract}
        content={content}
        companyName={currentUser?.company_name || ''}
      />

      <MinutaAiDialog
        open={!!aiTask}
        onClose={() => setAiTask(null)}
        taskType={aiTask}
        contract={contract}
        content={content}
        onApply={(text) => setContent(text)}
      />

      <SignatureDialog
        open={signOpen}
        onClose={() => setSignOpen(false)}
        contract={contract}
        client={client}
        onUpdated={() => queryClient.invalidateQueries({ queryKey: ['contract', id] })}
      />

      <ArchiveSignedDialog
        open={archiveOpen}
        onClose={() => setArchiveOpen(false)}
        contract={contract}
        onDone={() => {
          queryClient.invalidateQueries({ queryKey: ['contract', id] });
          queryClient.invalidateQueries({ queryKey: ['contracts'] });
          queryClient.invalidateQueries({ queryKey: ['documents'] });
        }}
      />

      <ReadjustmentDialog
        open={readjustOpen}
        onClose={() => setReadjustOpen(false)}
        contract={contract}
      />
    </div>
  );
}
