import React, { useCallback, useEffect, useState } from 'react';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  Loader2, Sparkles, Copy, MessageCircle, RefreshCw, CalendarPlus, AlertTriangle,
} from 'lucide-react';
import { toast } from 'sonner';
import { apiClient } from '@/api/entityClient';
import AiResultNotice from './AiResultNotice';
import AiNotConfigured from './AiNotConfigured';
import { AI_TASKS, ACT_TYPE_LABELS } from '@/lib/aiProviders';

export default function AiActionDialog({ open, onClose, taskType, resourceId, onUseSuggestion }) {
  const task = AI_TASKS[taskType] || { title: 'Assistente de IA', description: '' };
  const [loading, setLoading] = useState(false);
  const [payload, setPayload] = useState(null);
  const [error, setError] = useState(null);
  const [notConfigured, setNotConfigured] = useState(false);

  const run = useCallback(async () => {
    if (!resourceId) return;
    setLoading(true);
    setError(null);
    setPayload(null);
    setNotConfigured(false);
    try {
      const response = await apiClient.functions.invoke('aiGateway', {
        task_type: taskType,
        resource_id: resourceId,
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
      setError(err?.response?.data?.error || 'Não foi possível consultar a IA agora. Tente novamente.');
    } finally {
      setLoading(false);
    }
  }, [resourceId, taskType]);

  useEffect(() => {
    if (open) run();
  }, [open, run]);

  const copyText = async (text) => {
    try {
      await navigator.clipboard.writeText(text || '');
      toast.success('Copiado para a área de transferência');
    } catch {
      toast.error('Não foi possível copiar o texto');
    }
  };

  const data = payload?.data || {};
  const points = Array.isArray(data.summary_points) ? data.summary_points : [];
  const dates = Array.isArray(data.dates) ? data.dates : [];
  const attention = Array.isArray(data.attention_points) ? data.attention_points : [];

  return (
    <Dialog open={open} onOpenChange={(value) => { if (!value) onClose(); }}>
      <DialogContent className="max-w-xl max-h-[85vh] overflow-y-auto">
        <DialogHeader>
          <div className="flex items-center gap-2">
            <div className="h-8 w-8 rounded-lg bg-primary/10 flex items-center justify-center">
              <Sparkles className="h-4 w-4 text-primary" />
            </div>
            <div>
              <DialogTitle className="font-heading text-base">{task.title}</DialogTitle>
              <DialogDescription className="text-xs">{task.description}</DialogDescription>
            </div>
          </div>
        </DialogHeader>

        {loading && (
          <div className="py-10 flex flex-col items-center gap-2">
            <Loader2 className="h-5 w-5 animate-spin text-primary" />
            <p className="text-xs text-muted-foreground">Consultando o provedor de IA do escritório...</p>
          </div>
        )}

        {!loading && notConfigured && <AiNotConfigured compact />}

        {!loading && error && (
          <div className="rounded-lg border border-destructive/30 bg-destructive/5 p-3 flex gap-2">
            <AlertTriangle className="h-4 w-4 text-destructive flex-shrink-0 mt-0.5" />
            <p className="text-xs text-destructive leading-relaxed">{error}</p>
          </div>
        )}

        {!loading && payload && taskType === 'publication_analysis' && (
          <div className="space-y-3">
            <div className="flex flex-wrap items-center gap-1.5">
              <Badge variant="outline" className="text-[10px]">
                {ACT_TYPE_LABELS[data.act_type] || data.act_type || 'Ato não identificado'}
              </Badge>
              {Number(data.suggested_days) > 0 && (
                <Badge variant="outline" className="text-[10px] border-primary/30 text-primary">
                  Sugestão: {data.suggested_days} dias
                </Badge>
              )}
            </div>

            {points.length > 0 ? (
              <ul className="space-y-2">
                {points.map((point, index) => (
                  <li key={index} className="flex gap-2 text-[13px] leading-relaxed">
                    <span className="text-primary font-semibold flex-shrink-0">{index + 1}.</span>
                    <span>{point}</span>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="text-[13px] leading-relaxed whitespace-pre-wrap">{payload.text}</p>
            )}

            {data.next_step && (
              <div className="rounded-lg bg-muted/40 p-2.5">
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground font-medium">Próximo passo</p>
                <p className="text-[13px] mt-0.5">{data.next_step}</p>
              </div>
            )}

            {onUseSuggestion && (
              <Button size="sm" onClick={() => { onUseSuggestion(data); onClose(); }}>
                <CalendarPlus className="h-3.5 w-3.5 mr-1.5" /> Usar sugestão no prazo
              </Button>
            )}
          </div>
        )}

        {!loading && payload && taskType === 'movements_explain' && (
          <div className="space-y-3">
            <p className="text-[13px] leading-relaxed whitespace-pre-wrap rounded-lg border bg-muted/20 p-3">
              {payload.text}
            </p>
            <div className="flex flex-wrap gap-2">
              <Button size="sm" variant="outline" onClick={() => copyText(payload.text)}>
                <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar para WhatsApp
              </Button>
              <Button size="sm" variant="outline" asChild>
                <a
                  href={`https://wa.me/?text=${encodeURIComponent(payload.text || '')}`}
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  <MessageCircle className="h-3.5 w-3.5 mr-1.5" /> Abrir no WhatsApp
                </a>
              </Button>
            </div>
          </div>
        )}

        {!loading && payload && taskType === 'document_summary' && (
          <div className="space-y-3">
            {data.executive_summary ? (
              <div>
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground font-medium">Resumo executivo</p>
                <p className="text-[13px] leading-relaxed mt-1">{data.executive_summary}</p>
              </div>
            ) : (
              <p className="text-[13px] leading-relaxed whitespace-pre-wrap">{payload.text}</p>
            )}

            {dates.length > 0 && (
              <div>
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground font-medium">Datas e prazos citados</p>
                <ul className="mt-1 space-y-1">
                  {dates.map((item, index) => (
                    <li key={index} className="text-[13px] flex gap-1.5">
                      <span className="text-primary">•</span> {item}
                    </li>
                  ))}
                </ul>
              </div>
            )}

            {attention.length > 0 && (
              <div>
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground font-medium">Pontos de atenção</p>
                <ul className="mt-1 space-y-1">
                  {attention.map((item, index) => (
                    <li key={index} className="text-[13px] flex gap-1.5">
                      <span className="text-amber-500">•</span> {item}
                    </li>
                  ))}
                </ul>
              </div>
            )}

            <Button size="sm" variant="outline" onClick={() => copyText(payload.text)}>
              <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar análise
            </Button>
          </div>
        )}

        {!loading && payload && (
          <div className="space-y-2 pt-1">
            <AiResultNotice provider={payload.provider} model={payload.model_name} />
            <div className="flex items-center justify-between">
              <button
                onClick={run}
                className="text-[11px] font-medium text-primary hover:underline inline-flex items-center gap-1"
              >
                <RefreshCw className="h-3 w-3" /> Gerar novamente
              </button>
              <span className="text-[10px] text-muted-foreground">
                {payload.latency_ms ? `${(payload.latency_ms / 1000).toFixed(1)}s` : ''}
                {payload.masked ? ' · dados sensíveis mascarados' : ''}
              </span>
            </div>
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
