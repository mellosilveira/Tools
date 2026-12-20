import React from 'react';
import { Navigate } from 'react-router-dom';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import {
  Cpu, ExternalLink, KeyRound, ShieldCheck, ScrollText, CheckCircle2, AlertCircle, Sparkles,
} from 'lucide-react';
import BackHeader from '@/components/layout/BackHeader';
import AiProviderForm from '@/components/ai/AiProviderForm';
import { useAiProvider } from '@/hooks/useAiProvider';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  FREE_PROVIDER_CARDS, PROVIDER_BY_VALUE, CONFIDENTIALITY_LABELS, AI_DISCLAIMER,
} from '@/lib/aiProviders';

const MANAGER_ROLES = ['admin', 'admin_profissional'];

export default function AiSettings() {
  const { role, canAccessProfessional, isLoading: loadingAccess } = useAccessControl();
  const { config, isLoading, refetch } = useAiProvider();

  if (loadingAccess) return null;
  if (!canAccessProfessional) return <Navigate to="/training" replace />;

  const canManage = MANAGER_ROLES.includes(role);
  const providerLabel = PROVIDER_BY_VALUE[config?.provider]?.label || config?.provider;

  return (
    <div className="space-y-6 max-w-3xl">
      <BackHeader title="Inteligência Artificial" backPath="/settings" />

      <div>
        <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
          <Cpu className="h-6 w-6 text-primary" /> Inteligência Artificial
        </h1>
        <p className="text-sm text-muted-foreground mt-1">
          O escritório escolhe o provedor, o modelo e a chave. Nenhuma chamada passa pela IA nativa da plataforma.
        </p>
      </div>

      <Card>
        <CardContent className="p-4 flex items-start gap-3">
          {isLoading ? (
            <p className="text-sm text-muted-foreground">Verificando configuração...</p>
          ) : config?.configured ? (
            <>
              <CheckCircle2 className="h-5 w-5 text-emerald-600 flex-shrink-0 mt-0.5" />
              <div className="space-y-1">
                <p className="text-sm font-medium">IA ativa · {providerLabel}</p>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Badge variant="outline" className="text-[10px] font-mono">{config.model_name}</Badge>
                  <Badge variant="outline" className="text-[10px]">
                    Sigilo até {CONFIDENTIALITY_LABELS[config.max_allowed_confidentiality]}
                  </Badge>
                  {config.api_key_last4 && (
                    <Badge variant="outline" className="text-[10px]">Chave ••••{config.api_key_last4}</Badge>
                  )}
                </div>
              </div>
            </>
          ) : (
            <>
              <AlertCircle className="h-5 w-5 text-amber-500 flex-shrink-0 mt-0.5" />
              <div>
                <p className="text-sm font-medium">IA ainda não configurada</p>
                <p className="text-xs text-muted-foreground">
                  Escolha um provedor gratuito ou conecte sua própria chave para liberar as análises.
                </p>
              </div>
            </>
          )}
        </CardContent>
      </Card>

      <div>
        <p className="text-[11px] uppercase tracking-[0.18em] text-muted-foreground font-medium mb-2">
          Chaves gratuitas — comece sem custo
        </p>
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
          {FREE_PROVIDER_CARDS.map((provider) => (
            <a
              key={provider.value}
              href={provider.keyUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="rounded-xl border bg-card p-3 hover:border-primary/40 transition-colors group"
            >
              <div className="flex items-center justify-between gap-2">
                <p className="text-sm font-medium">{provider.label}</p>
                <ExternalLink className="h-3.5 w-3.5 text-muted-foreground group-hover:text-primary" />
              </div>
              <p className="text-[11px] text-muted-foreground mt-1 leading-relaxed">{provider.hint}</p>
              <p className="text-[10px] font-mono text-primary/80 mt-1.5 truncate">{provider.defaultModel}</p>
            </a>
          ))}
        </div>
      </div>

      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-base flex items-center gap-2">
            <KeyRound className="h-4 w-4" /> Provedor e chave (BYOK)
          </CardTitle>
        </CardHeader>
        <CardContent>
          {canManage ? (
            <AiProviderForm config={config} onSaved={refetch} />
          ) : (
            <p className="text-sm text-muted-foreground">
              Apenas administradores do escritório (admin e admin profissional) podem alterar o provedor e a chave.
              As análises de IA seguem disponíveis conforme a política definida.
            </p>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardContent className="p-4 space-y-3">
          <div className="flex items-start gap-2">
            <ShieldCheck className="h-4 w-4 text-primary flex-shrink-0 mt-0.5" />
            <div>
              <p className="text-sm font-medium">Proteções aplicadas no servidor</p>
              <ul className="text-[11px] text-muted-foreground mt-1 space-y-1 list-disc pl-4">
                <li>Permissão do usuário e nível de sigilo do registro são validados antes de montar o contexto.</li>
                <li>Conteúdo acima do sigilo permitido é bloqueado antes de qualquer requisição externa.</li>
                <li>CPF, CNPJ e e-mails são mascarados quando a opção está ativa.</li>
                <li>Cada uso é registrado no Log de Auditoria com usuário, provedor, modelo e recurso — sem gravar a chave.</li>
              </ul>
            </div>
          </div>
          <div className="flex items-start gap-2">
            <ScrollText className="h-4 w-4 text-primary flex-shrink-0 mt-0.5" />
            <p className="text-[11px] text-muted-foreground leading-relaxed">{AI_DISCLAIMER}</p>
          </div>
          <div className="flex items-start gap-2">
            <Sparkles className="h-4 w-4 text-primary flex-shrink-0 mt-0.5" />
            <p className="text-[11px] text-muted-foreground leading-relaxed">
              Disponível em: Publicações (DJEN), aba Andamentos do processo e detalhe do documento no Cofre.
            </p>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
