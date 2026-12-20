import React, { useCallback, useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Loader2, AlertTriangle, CheckCircle2, FileText, Wand2 } from 'lucide-react';
import { toast } from 'sonner';
import AiNotConfigured from '@/components/ai/AiNotConfigured';
import { restoreMaskedValues } from '@/lib/minutas';

const TITLES = {
  minuta_review: 'Revisão de cláusulas e riscos',
  minuta_rewrite: 'Ajuste de redação jurídica',
};

const List = ({ title, items, tone = 'muted' }) => {
  if (!items?.length) return null;
  const toneClass = tone === 'warn' ? 'border-amber-200 bg-amber-50/60' : 'border-border bg-muted/30';
  return (
    <div className={`rounded-lg border p-3 space-y-1.5 ${toneClass}`}>
      <p className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">{title}</p>
      <ul className="space-y-1">
        {items.map((item, index) => (
          <li key={index} className="text-sm leading-relaxed flex gap-2">
            <span className="text-primary/60">•</span>
            <span>{item}</span>
          </li>
        ))}
      </ul>
    </div>
  );
};

export default function MinutaAiDialog({ open, onClose, taskType, contract, content, onApply }) {
  const [loading, setLoading] = useState(false);
  const [payload, setPayload] = useState(null);
  const [error, setError] = useState(null);
  const [notConfigured, setNotConfigured] = useState(false);

  const run = useCallback(async () => {
    if (!content?.trim()) {
      setError('Gere ou escreva o texto da minuta antes de usar a IA.');
      return;
    }
    setLoading(true);
    setError(null);
    setPayload(null);
    setNotConfigured(false);
    try {
      const response = await apiClient.functions.invoke('aiGateway', {
        task_type: taskType,
        resource_id: contract?.id || '',
        title: contract?.title || 'Minuta',
        content,
        confidentiality_level: contract?.confidentiality_level || 'interno',
      });
      const data = response.data || {};
      if (data.code === 'not_configured') {
        setNotConfigured(true);
        return;
      }
      if (!data.ok) {
        setError(data.error || 'Não foi possível concluir a análise.');
        return;
      }
      setPayload(data);
    } catch (err) {
      setError(err?.response?.data?.error || 'Não foi possível consultar a IA configurada agora.');
    } finally {
      setLoading(false);
    }
  }, [content, contract?.id, contract?.title, contract?.confidentiality_level, taskType]);

  useEffect(() => {
    if (open) run();
  }, [open, run]);

  const review = payload?.data || null;
  const rewritten = String(payload?.text || '').trim();

  const applyRewrite = () => {
    if (!rewritten) return;
    onApply?.(restoreMaskedValues(rewritten, content));
    toast.success('Texto atualizado com a sugestão da IA');
    onClose?.();
  };

  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
      <DialogContent className="max-w-2xl max-h-[92vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>{TITLES[taskType] || 'Assistente de IA'}</DialogTitle>
          <DialogDescription>
            Executado exclusivamente pelo provedor configurado pelo escritório (BYOK) · aviso OAB 001/2024: a revisão final é sempre do advogado responsável.
          </DialogDescription>
        </DialogHeader>

        {loading && (
          <div className="py-14 text-center space-y-3">
            <Loader2 className="h-6 w-6 animate-spin text-primary mx-auto" />
            <p className="text-sm text-muted-foreground">Analisando a minuta...</p>
          </div>
        )}

        {!loading && notConfigured && <AiNotConfigured />}

        {!loading && error && (
          <div className="rounded-lg border border-amber-200 bg-amber-50/60 p-3 flex gap-2">
            <AlertTriangle className="h-4 w-4 text-amber-600 flex-shrink-0 mt-0.5" />
            <p className="text-sm text-amber-800">{error}</p>
          </div>
        )}

        {!loading && payload && taskType === 'minuta_review' && (
          <div className="space-y-3">
            <List title="Riscos identificados" items={review?.risks} tone="warn" />
            <List title="Cláusulas ausentes" items={review?.missing_clauses} />
            <List title="Sugestões" items={review?.suggestions} />
            {!review && (
              <div className="rounded-lg border bg-muted/30 p-3">
                <p className="text-sm whitespace-pre-wrap">{payload.text}</p>
              </div>
            )}
            <div className="flex items-center justify-between gap-2 pt-1">
              <Badge variant="outline" className="text-[10px]">
                {payload.provider} · {payload.model_name} · {payload.latency_ms}ms
              </Badge>
              <Button variant="outline" onClick={run}>Executar novamente</Button>
            </div>
          </div>
        )}

        {!loading && payload && taskType === 'minuta_rewrite' && (
          <div className="space-y-3">
            <div className="rounded-lg border bg-muted/20 p-3 max-h-[46vh] overflow-y-auto">
              <p className="text-sm whitespace-pre-wrap font-serif leading-relaxed">{rewritten}</p>
            </div>
            <div className="flex items-center justify-between gap-2">
              <Badge variant="outline" className="text-[10px]">
                {payload.provider} · {payload.model_name}
              </Badge>
              <div className="flex gap-2">
                <Button variant="outline" onClick={run}>
                  <FileText className="h-4 w-4 mr-1.5" /> Refazer
                </Button>
                <Button onClick={applyRewrite}>
                  <Wand2 className="h-4 w-4 mr-1.5" /> Aplicar ao texto
                </Button>
              </div>
            </div>
            <p className="text-[11px] text-muted-foreground flex items-start gap-1.5">
              <CheckCircle2 className="h-3.5 w-3.5 text-primary/60 flex-shrink-0 mt-0.5" />
              Confira nomes, valores e cláusulas antes de salvar — a sugestão não substitui a revisão profissional.
              {payload.masked && ' CPF/CNPJ e e-mails foram mascarados no envio e restaurados automaticamente ao aplicar.'}
            </p>
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
