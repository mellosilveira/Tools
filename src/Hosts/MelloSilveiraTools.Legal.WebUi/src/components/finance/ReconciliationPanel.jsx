import React, { useMemo, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { format, parseISO } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import {
  ArrowDownLeft,
  ArrowUpRight,
  Ban,
  Check,
  CheckCircle2,
  Copy,
  ExternalLink,
  FileUp,
  KeyRound,
  Landmark,
  Loader2,
  Plus,
  QrCode,
  RefreshCw,
  Repeat,
  Scale,
  SlidersHorizontal,
  Trash2,
  Webhook,
} from 'lucide-react';
import { toast } from 'sonner';
import { legalApi } from '@/api/legalApi';
import { useAccessControl } from '@/hooks/useAccessControl';
import { formatBRL, formatFinanceDate, isOpenTransaction, isRevenue } from '@/lib/finance';
import { cn } from '@/lib/utils';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';

const PROVIDER_META = {
  ofx: { label: 'OFX', className: 'bg-slate-100 text-slate-700 border-slate-200 dark:bg-slate-800 dark:text-slate-200 dark:border-slate-700' },
  stone: { label: 'Stone', className: 'bg-emerald-100 text-emerald-700 border-emerald-200 dark:bg-emerald-950 dark:text-emerald-300 dark:border-emerald-800' },
  open_finance: { label: 'Open Finance', className: 'bg-blue-100 text-blue-700 border-blue-200 dark:bg-blue-950 dark:text-blue-300 dark:border-blue-800' },
  manual: { label: 'Manual', className: 'bg-muted text-muted-foreground border-border' },
};

const ADJUSTMENT_REASONS = [
  { value: 'none', label: 'Sem motivo (exato)' },
  { value: 'juros_multa', label: 'Juros / Multa' },
  { value: 'tarifa_bancaria', label: 'Tarifa bancária' },
  { value: 'desconto', label: 'Desconto concedido' },
  { value: 'pagamento_parcial', label: 'Pagamento parcial' },
];

const SCORE_REASONS = {
  exact_external_charge_id: 'ID da cobrança exato',
  exact_amount_window_document: 'Valor + data (±3d) + CPF/CNPJ',
  exact_amount_window: 'Valor exato + data (±3d)',
  partial_or_close_amount: 'Valor próximo ou parcial',
  no_match: 'Sem correspondência direta',
};

const RAIL_LABELS = {
  pix: 'PIX',
  ted: 'TED',
  doc: 'DOC',
  boleto: 'Boleto',
  card: 'Cartão',
  ofx: 'OFX',
  internal: 'Interno',
  other: 'Outro',
};

const RECONCILIATION_STATUS_LABELS = {
  pending: 'Pendente',
  reconciled: 'Conciliado',
  partial: 'Parcial',
  ignored: 'Ignorado',
};

const WEBHOOK_STATUS_META = {
  pending: { label: 'Pendente', className: 'bg-amber-100 text-amber-700 border-amber-200' },
  processed: { label: 'Processado', className: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  failed: { label: 'Falhou', className: 'bg-red-100 text-red-700 border-red-200' },
};

function formatDateTime(value) {
  if (!value) return 'Nunca sincronizada';
  try {
    const date = typeof value === 'string' ? parseISO(value) : new Date(value);
    if (Number.isNaN(date.getTime())) return '—';
    return format(date, 'dd/MM/yyyy HH:mm', { locale: ptBR });
  } catch {
    return '—';
  }
}

function scoreBadgeClass(score) {
  if (score >= 90) return 'bg-emerald-100 text-emerald-700 border-emerald-200';
  if (score >= 75) return 'bg-blue-100 text-blue-700 border-blue-200';
  if (score >= 50) return 'bg-amber-100 text-amber-700 border-amber-200';
  return 'bg-muted text-muted-foreground border-border';
}

function roundCents(value) {
  return Math.round((Number(value) || 0) * 100) / 100;
}

export default function ReconciliationPanel({ transactions = [], agreements = [] }) {
  const queryClient = useQueryClient();
  const { isAdmin } = useAccessControl();

  const [selectedAccountId, setSelectedAccountId] = useState('all');
  const [syncingId, setSyncingId] = useState(null);
  const [processingInbox, setProcessingInbox] = useState(false);
  const [matchingKey, setMatchingKey] = useState(null);
  const [ignoringId, setIgnoringId] = useState(null);
  const [copiedKey, setCopiedKey] = useState(null);

  // Dialog states
  const [newAccountOpen, setNewAccountOpen] = useState(false);
  const [newAccountForm, setNewAccountForm] = useState({
    institution_name: '',
    account_label: '',
    provider: 'ofx',
    external_account_id: '',
    current_balance: '',
  });
  const [creatingAccount, setCreatingAccount] = useState(false);

  const [ofxAccount, setOfxAccount] = useState(null);
  const [ofxFile, setOfxFile] = useState(null);
  const [importingOfx, setImportingOfx] = useState(false);
  const [ofxSummary, setOfxSummary] = useState(null);

  const [connectionAccount, setConnectionAccount] = useState(null);
  const [connectionForm, setConnectionForm] = useState({
    provider: 'stone',
    credentials: '',
    certificate_reference: '',
  });
  const [savingConnection, setSavingConnection] = useState(false);

  const [adjustState, setAdjustState] = useState(null);
  const [adjustForm, setAdjustForm] = useState({
    financial_transaction_id: '',
    allocated_amount: '',
    adjustment_amount: '0',
    adjustment_reason: 'none',
  });
  const [submittingAdjust, setSubmittingAdjust] = useState(false);

  const [chargeDialogOpen, setChargeDialogOpen] = useState(false);
  const [chargeForm, setChargeForm] = useState({
    financial_transaction_id: '',
    payment_method: 'pix',
    provider: 'pagarme',
  });
  const [emittingCharge, setEmittingCharge] = useState(false);
  const [lastCharge, setLastCharge] = useState(null);

  const [subscriptionDialogOpen, setSubscriptionDialogOpen] = useState(false);
  const [subscriptionForm, setSubscriptionForm] = useState({
    fee_agreement_id: '',
    payment_method: 'pix',
    provider: 'pagarme',
    billing_cycles: '12',
  });
  const [emittingSubscription, setEmittingSubscription] = useState(false);
  const [lastSubscription, setLastSubscription] = useState(null);

  const [txHistoryFilter, setTxHistoryFilter] = useState('pending');

  const accountIdParam = selectedAccountId !== 'all' ? Number(selectedAccountId) : undefined;

  const { data: accounts = [], isLoading: loadingAccounts } = useQuery({
    queryKey: ['banking-accounts'],
    queryFn: () => legalApi.banking.listAccounts(),
  });

  const { data: candidateGroups = [], isLoading: loadingCandidates } = useQuery({
    queryKey: ['banking-candidates', selectedAccountId],
    queryFn: () => legalApi.banking.getCandidates(accountIdParam),
  });

  const { data: bankTransactions = [], isLoading: loadingBankTx } = useQuery({
    queryKey: ['banking-transactions', selectedAccountId, txHistoryFilter],
    queryFn: () =>
      legalApi.banking.listTransactions({
        bankAccountId: accountIdParam,
        status: txHistoryFilter === 'all' ? undefined : txHistoryFilter,
      }),
    enabled: txHistoryFilter !== 'pending',
  });

  const { data: webhooks = [], isLoading: loadingWebhooks } = useQuery({
    queryKey: ['banking-webhooks'],
    queryFn: () => legalApi.banking.listWebhooks(),
    enabled: isAdmin,
  });

  const openReceivables = useMemo(
    () => transactions.filter((tx) => isRevenue(tx) && isOpenTransaction(tx)),
    [transactions]
  );

  const openFinancialTransactions = useMemo(
    () => transactions.filter((tx) => isOpenTransaction(tx)),
    [transactions]
  );

  const monthlyAgreements = useMemo(
    () => agreements.filter((ag) => ag.billing_model === 'partido_mensal'),
    [agreements]
  );

  const accountsById = useMemo(() => {
    const map = new Map();
    for (const acc of accounts) {
      map.set(Number(acc.id), acc);
    }
    return map;
  }, [accounts]);

  const totalBalance = useMemo(
    () => accounts.reduce((acc, item) => acc + (Number(item.current_balance) || 0), 0),
    [accounts]
  );

  const invalidateBanking = () => {
    queryClient.invalidateQueries({ queryKey: ['banking-accounts'] });
    queryClient.invalidateQueries({ queryKey: ['banking-candidates'] });
    queryClient.invalidateQueries({ queryKey: ['banking-transactions'] });
    queryClient.invalidateQueries({ queryKey: ['banking-webhooks'] });
    queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
  };

  const handleCopy = async (text, key) => {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      setCopiedKey(key);
      toast.success('Copiado para a área de transferência');
      setTimeout(() => setCopiedKey((curr) => (curr === key ? null : curr)), 2000);
    } catch {
      toast.error('Não foi possível copiar automaticamente');
    }
  };

  const handleCreateAccount = async (e) => {
    e.preventDefault();
    if (!newAccountForm.institution_name.trim() || !newAccountForm.account_label.trim()) {
      toast.error('Informe a instituição e o nome da conta');
      return;
    }
    setCreatingAccount(true);
    try {
      const balanceRaw = String(newAccountForm.current_balance).replace(',', '.').trim();
      const parsedBalance = balanceRaw ? Number(balanceRaw) : null;
      await legalApi.banking.createAccount({
        institution_name: newAccountForm.institution_name.trim(),
        account_label: newAccountForm.account_label.trim(),
        provider: newAccountForm.provider,
        external_account_id: newAccountForm.external_account_id.trim() || null,
        current_balance: Number.isFinite(parsedBalance) ? parsedBalance : null,
      });
      toast.success('Conta bancária cadastrada');
      setNewAccountOpen(false);
      setNewAccountForm({
        institution_name: '',
        account_label: '',
        provider: 'ofx',
        external_account_id: '',
        current_balance: '',
      });
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Erro ao cadastrar conta bancária');
    } finally {
      setCreatingAccount(false);
    }
  };

  const handleDeleteAccount = async (account) => {
    if (!confirm(`Remover a conta "${account.account_label}"?`)) return;
    try {
      await legalApi.banking.deleteAccount(account.id);
      toast.success('Conta bancária removida');
      if (String(selectedAccountId) === String(account.id)) {
        setSelectedAccountId('all');
      }
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Erro ao remover conta bancária');
    }
  };

  const handleSyncAccount = async (account) => {
    setSyncingId(account.id);
    try {
      const summary = await legalApi.banking.syncAccount(account.id);
      toast.success(
        `Sincronização concluída: ${summary?.imported_count ?? 0} novo(s), ${summary?.skipped_count ?? 0} ignorado(s). Saldo: ${formatBRL(summary?.balance ?? 0)}`
      );
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Falha ao sincronizar conta bancária');
    } finally {
      setSyncingId(null);
    }
  };

  const handleImportOfx = async () => {
    if (!ofxAccount || !ofxFile) {
      toast.error('Selecione um arquivo .ofx');
      return;
    }
    setImportingOfx(true);
    try {
      const summary = await legalApi.banking.importOfx(ofxAccount.id, ofxFile);
      setOfxSummary(summary);
      toast.success(
        `OFX importado: ${summary?.imported_count ?? 0} novo(s) de ${summary?.total_parsed ?? 0} lançamento(s)`
      );
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Erro ao importar arquivo OFX');
    } finally {
      setImportingOfx(false);
    }
  };

  const handleSaveConnection = async (e) => {
    e.preventDefault();
    if (!connectionAccount || !connectionForm.credentials.trim()) {
      toast.error('Informe as credenciais do provedor');
      return;
    }
    setSavingConnection(true);
    try {
      await legalApi.banking.saveConnection(connectionAccount.id, {
        provider: connectionForm.provider,
        credentials: connectionForm.credentials.trim(),
        certificate_reference: connectionForm.certificate_reference.trim() || null,
      });
      toast.success('Credenciais criptografadas e salvas com sucesso');
      setConnectionAccount(null);
      setConnectionForm({ provider: 'stone', credentials: '', certificate_reference: '' });
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Erro ao salvar credenciais');
    } finally {
      setSavingConnection(false);
    }
  };

  const handleProcessInbox = async () => {
    setProcessingInbox(true);
    try {
      const summary = await legalApi.banking.processInbox();
      toast.success(
        `Webhooks processados: ${summary?.processed_count ?? 0} | Conciliados auto: ${summary?.auto_reconciled_count ?? 0} | Falhas: ${summary?.failed_count ?? 0}`
      );
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Erro ao processar fila de webhooks');
    } finally {
      setProcessingInbox(false);
    }
  };

  const openAdjustDialog = (group, candidate = null) => {
    const bankAmount = roundCents(Math.abs(group.amount));
    const finAmount = candidate ? roundCents(Math.abs(candidate.amount)) : bankAmount;
    const diff = roundCents(finAmount - bankAmount);
    const defaultReason =
      diff === 0
        ? 'none'
        : diff > 0
          ? 'desconto'
          : 'juros_multa';

    setAdjustState({ group, candidate });
    setAdjustForm({
      financial_transaction_id: candidate ? String(candidate.financial_transaction_id) : '',
      allocated_amount: bankAmount.toFixed(2),
      adjustment_amount: diff.toFixed(2),
      adjustment_reason: defaultReason,
    });
  };

  const handleOneClickMatch = async (group, candidate) => {
    const bankAmount = roundCents(Math.abs(group.amount));
    const finAmount = roundCents(Math.abs(candidate.amount));

    if (bankAmount !== finAmount) {
      openAdjustDialog(group, candidate);
      return;
    }

    const key = `${group.bank_transaction_id}-${candidate.financial_transaction_id}`;
    setMatchingKey(key);
    try {
      await legalApi.banking.matchReconciliation({
        allocations: [
          {
            bank_transaction_id: Number(group.bank_transaction_id),
            financial_transaction_id: Number(candidate.financial_transaction_id),
            allocated_amount: bankAmount,
            adjustment_amount: 0,
            adjustment_reason: null,
          },
        ],
      });
      toast.success('Conciliação realizada com sucesso');
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Não foi possível conciliar este lançamento');
    } finally {
      setMatchingKey(null);
    }
  };

  const handleSubmitAdjustment = async (e) => {
    e.preventDefault();
    if (!adjustState?.group) return;
    const finId = Number(adjustForm.financial_transaction_id);
    if (!finId) {
      toast.error('Selecione um lançamento financeiro');
      return;
    }
    const allocated = roundCents(String(adjustForm.allocated_amount).replace(',', '.'));
    const adjustment = roundCents(String(adjustForm.adjustment_amount).replace(',', '.'));
    if (allocated <= 0) {
      toast.error('O valor alocado deve ser maior que zero');
      return;
    }
    setSubmittingAdjust(true);
    try {
      await legalApi.banking.matchReconciliation({
        allocations: [
          {
            bank_transaction_id: Number(adjustState.group.bank_transaction_id),
            financial_transaction_id: finId,
            allocated_amount: allocated,
            adjustment_amount: adjustment,
            adjustment_reason: adjustForm.adjustment_reason === 'none' ? null : adjustForm.adjustment_reason,
          },
        ],
      });
      toast.success(
        adjustForm.adjustment_reason === 'pagamento_parcial'
          ? 'Pagamento parcial conciliado com sucesso'
          : 'Conciliação com ajuste realizada'
      );
      setAdjustState(null);
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Falha na validação da conciliação');
    } finally {
      setSubmittingAdjust(false);
    }
  };

  const handleIgnoreTransaction = async (bankTransactionId) => {
    if (!confirm('Ignorar este lançamento bancário na fila de conciliação?')) return;
    setIgnoringId(bankTransactionId);
    try {
      await legalApi.banking.ignoreTransaction(bankTransactionId);
      toast.success('Lançamento bancário ignorado');
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Erro ao ignorar lançamento');
    } finally {
      setIgnoringId(null);
    }
  };

  const handleEmitCharge = async (e) => {
    e.preventDefault();
    if (!chargeForm.financial_transaction_id) {
      toast.error('Selecione um título em aberto');
      return;
    }
    setEmittingCharge(true);
    try {
      const result = await legalApi.banking.createCharge(Number(chargeForm.financial_transaction_id), {
        payment_method: chargeForm.payment_method,
        provider: chargeForm.provider || 'pagarme',
      });
      setLastCharge(result);
      toast.success(`Cobrança ${chargeForm.payment_method.toUpperCase()} emitida via Pagar.me`);
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Falha ao emitir cobrança');
    } finally {
      setEmittingCharge(false);
    }
  };

  const handleCreateSubscription = async (e) => {
    e.preventDefault();
    if (!subscriptionForm.fee_agreement_id) {
      toast.error('Selecione um contrato de partido mensal');
      return;
    }
    setEmittingSubscription(true);
    try {
      const cycles = Number(subscriptionForm.billing_cycles);
      const result = await legalApi.banking.createSubscription(Number(subscriptionForm.fee_agreement_id), {
        payment_method: subscriptionForm.payment_method,
        provider: subscriptionForm.provider || 'pagarme',
        billing_cycles: Number.isFinite(cycles) && cycles > 0 ? cycles : null,
      });
      setLastSubscription(result);
      toast.success('Assinatura recorrente criada via Pagar.me');
      invalidateBanking();
    } catch (err) {
      toast.error(err?.message || 'Falha ao criar assinatura recorrente');
    } finally {
      setEmittingSubscription(false);
    }
  };

  const selectedAdjustFinancial = useMemo(() => {
    const id = Number(adjustForm.financial_transaction_id);
    if (!id) return null;
    if (adjustState?.candidate && Number(adjustState.candidate.financial_transaction_id) === id) {
      return adjustState.candidate;
    }
    return openFinancialTransactions.find((tx) => Number(tx.id) === id) || null;
  }, [adjustForm.financial_transaction_id, adjustState, openFinancialTransactions]);

  const effectiveAdjustTotal = roundCents(
    roundCents(String(adjustForm.allocated_amount).replace(',', '.')) +
      roundCents(String(adjustForm.adjustment_amount).replace(',', '.'))
  );

  const selectedChargeTx = useMemo(
    () => openReceivables.find((tx) => String(tx.id) === String(chargeForm.financial_transaction_id)) || null,
    [openReceivables, chargeForm.financial_transaction_id]
  );

  return (
    <div className="space-y-6">
      {/* KPI / Summary Strip */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
        <Card>
          <CardContent className="p-4 flex items-center justify-between">
            <div>
              <p className="text-xs text-muted-foreground">Saldo consolidado</p>
              <p className="font-heading text-xl font-bold mt-0.5">{formatBRL(totalBalance)}</p>
            </div>
            <div className="h-9 w-9 rounded-lg bg-primary/10 flex items-center justify-center text-primary">
              <Landmark className="h-4 w-4" />
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardContent className="p-4 flex items-center justify-between">
            <div>
              <p className="text-xs text-muted-foreground">Pendentes de conciliação</p>
              <p className="font-heading text-xl font-bold mt-0.5">{candidateGroups.length}</p>
            </div>
            <div className="h-9 w-9 rounded-lg bg-amber-100 flex items-center justify-center text-amber-700">
              <Scale className="h-4 w-4" />
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardContent className="p-4 flex items-center justify-between">
            <div>
              <p className="text-xs text-muted-foreground">Títulos a receber abertos</p>
              <p className="font-heading text-xl font-bold mt-0.5">{openReceivables.length}</p>
            </div>
            <div className="h-9 w-9 rounded-lg bg-emerald-100 flex items-center justify-center text-emerald-700">
              <QrCode className="h-4 w-4" />
            </div>
          </CardContent>
        </Card>
      </div>

      {/* Section 1: Bank Accounts & Connections */}
      <Card>
        <CardHeader className="pb-3">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div>
              <CardTitle className="font-heading text-lg flex items-center gap-2">
                <Landmark className="h-4 w-4 text-primary" />
                Contas Bancárias &amp; Conexões
              </CardTitle>
              <CardDescription>
                Integração OFX (1.x/2.x), Stone e Pagar.me V5 com credenciais criptografadas
              </CardDescription>
            </div>
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" size="sm" onClick={() => setChargeDialogOpen(true)}>
                <QrCode className="h-4 w-4 mr-1.5" />
                Emitir PIX / Boleto
              </Button>
              {monthlyAgreements.length > 0 && (
                <Button variant="outline" size="sm" onClick={() => setSubscriptionDialogOpen(true)}>
                  <Repeat className="h-4 w-4 mr-1.5" />
                  Assinatura Mensal
                </Button>
              )}
              <Button size="sm" onClick={() => setNewAccountOpen(true)}>
                <Plus className="h-4 w-4 mr-1.5" />
                Nova Conta
              </Button>
            </div>
          </div>
        </CardHeader>
        <CardContent>
          {loadingAccounts ? (
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3">
              <Skeleton className="h-32 rounded-xl" />
              <Skeleton className="h-32 rounded-xl" />
            </div>
          ) : accounts.length === 0 ? (
            <div className="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground">
              Nenhuma conta bancária cadastrada. Clique em <strong>Nova Conta</strong> para conectar Stone, Open Finance ou importar extratos OFX.
            </div>
          ) : (
            <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-3">
              {accounts.map((account) => {
                const providerMeta = PROVIDER_META[account.provider] || PROVIDER_META.manual;
                const isSyncing = syncingId === account.id;
                return (
                  <div
                    key={account.id}
                    className="rounded-xl border bg-card p-4 flex flex-col justify-between gap-3 transition-colors hover:border-primary/40"
                  >
                    <div className="space-y-1.5">
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <p className="font-medium truncate">{account.account_label}</p>
                          <p className="text-xs text-muted-foreground truncate">{account.institution_name}</p>
                        </div>
                        <Badge variant="outline" className={cn('shrink-0 text-[11px]', providerMeta.className)}>
                          {providerMeta.label}
                        </Badge>
                      </div>
                      <p className="font-heading text-lg font-bold pt-1">
                        {formatBRL(account.current_balance)}
                      </p>
                      <p className="text-[11px] text-muted-foreground">
                        Última sincronização: {formatDateTime(account.last_synced_at)}
                      </p>
                    </div>

                    <div className="flex flex-wrap items-center gap-1.5 pt-2 border-t">
                      <Button
                        variant="outline"
                        size="sm"
                        className="h-8 text-xs"
                        disabled={isSyncing}
                        onClick={() => handleSyncAccount(account)}
                      >
                        {isSyncing ? (
                          <Loader2 className="h-3.5 w-3.5 mr-1 animate-spin" />
                        ) : (
                          <RefreshCw className="h-3.5 w-3.5 mr-1" />
                        )}
                        Sincronizar
                      </Button>
                      <Button
                        variant="outline"
                        size="sm"
                        className="h-8 text-xs"
                        onClick={() => {
                          setOfxAccount(account);
                          setOfxFile(null);
                          setOfxSummary(null);
                        }}
                      >
                        <FileUp className="h-3.5 w-3.5 mr-1" />
                        Importar OFX
                      </Button>
                      {isAdmin && (
                        <Button
                          variant="ghost"
                          size="sm"
                          className="h-8 text-xs px-2"
                          title="Configurar credenciais da conexão"
                          onClick={() => {
                            setConnectionAccount(account);
                            setConnectionForm({
                              provider: account.provider === 'manual' ? 'stone' : account.provider,
                              credentials: '',
                              certificate_reference: '',
                            });
                          }}
                        >
                          <KeyRound className="h-3.5 w-3.5" />
                        </Button>
                      )}
                      <Button
                        variant="ghost"
                        size="sm"
                        className="h-8 text-xs px-2 text-destructive hover:text-destructive ml-auto"
                        title="Remover conta"
                        onClick={() => handleDeleteAccount(account)}
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </Button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </CardContent>
      </Card>

      {/* Last Generated Charge Banner */}
      {lastCharge && (
        <Card className="border-emerald-200 bg-emerald-50/40 dark:bg-emerald-950/20 dark:border-emerald-900">
          <CardHeader className="pb-2">
            <div className="flex items-start justify-between gap-2">
              <div>
                <CardTitle className="font-heading text-base flex items-center gap-2 text-emerald-800 dark:text-emerald-300">
                  <CheckCircle2 className="h-4 w-4" />
                  Última cobrança emitida ({String(lastCharge.provider || 'pagarme').toUpperCase()})
                </CardTitle>
                <CardDescription>
                  ID externo: <span className="font-mono text-xs">{lastCharge.external_charge_id}</span> · Valor:{' '}
                  <strong>{formatBRL(lastCharge.amount)}</strong> · Status:{' '}
                  <Badge variant="outline" className="ml-1 text-[11px]">{lastCharge.status}</Badge>
                </CardDescription>
              </div>
              <Button variant="ghost" size="sm" onClick={() => setLastCharge(null)}>Fechar</Button>
            </div>
          </CardHeader>
          <CardContent className="space-y-3">
            {lastCharge.pix_copy_paste && (
              <div className="space-y-1">
                <Label className="text-xs">PIX Copia e Cola</Label>
                <div className="flex gap-2">
                  <Input readOnly value={lastCharge.pix_copy_paste} className="font-mono text-xs bg-background" />
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => handleCopy(lastCharge.pix_copy_paste, 'pix')}
                  >
                    {copiedKey === 'pix' ? <Check className="h-4 w-4 mr-1 text-emerald-600" /> : <Copy className="h-4 w-4 mr-1" />}
                    {copiedKey === 'pix' ? 'Copiado' : 'Copiar'}
                  </Button>
                </div>
              </div>
            )}
            {lastCharge.boleto_barcode && (
              <div className="space-y-1">
                <Label className="text-xs">Código de Barras do Boleto</Label>
                <div className="flex gap-2">
                  <Input readOnly value={lastCharge.boleto_barcode} className="font-mono text-xs bg-background" />
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => handleCopy(lastCharge.boleto_barcode, 'boleto')}
                  >
                    {copiedKey === 'boleto' ? <Check className="h-4 w-4 mr-1 text-emerald-600" /> : <Copy className="h-4 w-4 mr-1" />}
                    {copiedKey === 'boleto' ? 'Copiado' : 'Copiar'}
                  </Button>
                </div>
              </div>
            )}
            <div className="flex flex-wrap gap-2">
              {lastCharge.boleto_url && (
                <Button variant="outline" size="sm" asChild>
                  <a href={lastCharge.boleto_url} target="_blank" rel="noreferrer">
                    <ExternalLink className="h-3.5 w-3.5 mr-1.5" />
                    Abrir Boleto
                  </a>
                </Button>
              )}
              {lastCharge.payment_link_url && (
                <Button variant="outline" size="sm" asChild>
                  <a href={lastCharge.payment_link_url} target="_blank" rel="noreferrer">
                    <ExternalLink className="h-3.5 w-3.5 mr-1.5" />
                    Link de Pagamento
                  </a>
                </Button>
              )}
            </div>
          </CardContent>
        </Card>
      )}

      {/* Last Generated Subscription Banner */}
      {lastSubscription && (
        <Card className="border-blue-200 bg-blue-50/40 dark:bg-blue-950/20 dark:border-blue-900">
          <CardContent className="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
            <div className="text-sm">
              <p className="font-medium text-blue-800 dark:text-blue-300 flex items-center gap-2">
                <Repeat className="h-4 w-4" />
                Assinatura recorrente criada ({lastSubscription.external_subscription_id})
              </p>
              <p className="text-xs text-muted-foreground mt-0.5">
                Valor mensal: <strong>{formatBRL(lastSubscription.amount)}</strong> · Próximo vencimento:{' '}
                {formatFinanceDate(lastSubscription.next_billing_date)} · Status: {lastSubscription.status}
              </p>
            </div>
            <div className="flex items-center gap-2">
              {lastSubscription.payment_link_url && (
                <Button variant="outline" size="sm" asChild>
                  <a href={lastSubscription.payment_link_url} target="_blank" rel="noreferrer">
                    <ExternalLink className="h-3.5 w-3.5 mr-1.5" />
                    Checkout
                  </a>
                </Button>
              )}
              <Button variant="ghost" size="sm" onClick={() => setLastSubscription(null)}>Fechar</Button>
            </div>
          </CardContent>
        </Card>
      )}

      {/* Section 2: Reconciliation Queue (Previsto vs. Realizado) */}
      <Card>
        <CardHeader className="pb-3">
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
            <div>
              <CardTitle className="font-heading text-lg flex items-center gap-2">
                <Scale className="h-4 w-4 text-primary" />
                Fila de Conciliação (Previsto vs. Realizado)
              </CardTitle>
              <CardDescription>
                Sugestões ranqueadas com conciliação em 1 clique, ajuste manual exato em centavos e processamento de webhooks
              </CardDescription>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              <Select value={selectedAccountId} onValueChange={setSelectedAccountId}>
                <SelectTrigger className="w-[190px] h-9">
                  <SelectValue placeholder="Filtrar conta" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">Todas as contas</SelectItem>
                  {accounts.map((acc) => (
                    <SelectItem key={acc.id} value={String(acc.id)}>
                      {acc.account_label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              <Select value={txHistoryFilter} onValueChange={setTxHistoryFilter}>
                <SelectTrigger className="w-[165px] h-9">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="pending">Fila pendente</SelectItem>
                  <SelectItem value="reconciled">Conciliados</SelectItem>
                  <SelectItem value="partial">Parciais</SelectItem>
                  <SelectItem value="ignored">Ignorados</SelectItem>
                  <SelectItem value="all">Todos os extratos</SelectItem>
                </SelectContent>
              </Select>
              <Button variant="outline" size="sm" className="h-9" onClick={handleProcessInbox} disabled={processingInbox}>
                {processingInbox ? (
                  <Loader2 className="h-4 w-4 mr-1.5 animate-spin" />
                ) : (
                  <Webhook className="h-4 w-4 mr-1.5" />
                )}
                Processar Webhooks
              </Button>
            </div>
          </div>
        </CardHeader>
        <CardContent>
          {txHistoryFilter === 'pending' ? (
            loadingCandidates ? (
              <div className="space-y-3">
                <Skeleton className="h-24 rounded-xl" />
                <Skeleton className="h-24 rounded-xl" />
              </div>
            ) : candidateGroups.length === 0 ? (
              <div className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
                <CheckCircle2 className="h-8 w-8 mx-auto mb-2 text-emerald-500/80" />
                Nenhum lançamento bancário pendente de conciliação.
              </div>
            ) : (
              <div className="space-y-3">
                {candidateGroups.map((group) => {
                  const isCredit = group.direction === 'credit';
                  const account = accountsById.get(Number(group.bank_account_id));
                  const candidates = Array.isArray(group.candidates) ? group.candidates : [];
                  return (
                    <div
                      key={group.bank_transaction_id}
                      className="rounded-xl border bg-card overflow-hidden"
                    >
                      <div className="p-4 flex flex-col lg:flex-row lg:items-center justify-between gap-3 bg-muted/30 border-b">
                        <div className="flex items-start gap-3 min-w-0">
                          <div
                            className={cn(
                              'h-9 w-9 rounded-lg shrink-0 flex items-center justify-center',
                              isCredit ? 'bg-emerald-100 text-emerald-700' : 'bg-red-100 text-red-700'
                            )}
                          >
                            {isCredit ? <ArrowDownLeft className="h-4 w-4" /> : <ArrowUpRight className="h-4 w-4" />}
                          </div>
                          <div className="min-w-0 space-y-0.5">
                            <div className="flex flex-wrap items-center gap-2">
                              <span className="font-medium text-sm truncate">
                                {group.description || group.counterparty_name || 'Lançamento bancário'}
                              </span>
                              {group.payment_rail && (
                                <Badge variant="secondary" className="text-[10px]">
                                  {RAIL_LABELS[group.payment_rail] || group.payment_rail.toUpperCase()}
                                </Badge>
                              )}
                              {group.external_charge_id && (
                                <Badge variant="outline" className="font-mono text-[10px]">
                                  {group.external_charge_id}
                                </Badge>
                              )}
                            </div>
                            <p className="text-xs text-muted-foreground">
                              {formatDateTime(group.occurred_at)}
                              {account ? ` · ${account.account_label}` : ''}
                              {group.counterparty_name ? ` · ${group.counterparty_name}` : ''}
                              {group.counterparty_document ? ` (${group.counterparty_document})` : ''}
                            </p>
                          </div>
                        </div>

                        <div className="flex flex-wrap items-center gap-2 shrink-0">
                          <span
                            className={cn(
                              'font-heading font-bold text-base mr-2',
                              isCredit ? 'text-emerald-700 dark:text-emerald-400' : 'text-red-700 dark:text-red-400'
                            )}
                          >
                            {isCredit ? '+' : '-'} {formatBRL(group.amount)}
                          </span>
                          <Button
                            variant="outline"
                            size="sm"
                            className="h-8 text-xs"
                            onClick={() => openAdjustDialog(group, candidates[0] || null)}
                          >
                            <SlidersHorizontal className="h-3.5 w-3.5 mr-1" />
                            Ajustar
                          </Button>
                          <Button
                            variant="ghost"
                            size="sm"
                            className="h-8 text-xs text-muted-foreground hover:text-destructive"
                            disabled={ignoringId === group.bank_transaction_id}
                            onClick={() => handleIgnoreTransaction(group.bank_transaction_id)}
                          >
                            {ignoringId === group.bank_transaction_id ? (
                              <Loader2 className="h-3.5 w-3.5 mr-1 animate-spin" />
                            ) : (
                              <Ban className="h-3.5 w-3.5 mr-1" />
                            )}
                            Ignorar
                          </Button>
                        </div>
                      </div>

                      {candidates.length === 0 ? (
                        <div className="px-4 py-3 text-xs text-muted-foreground">
                          Nenhuma sugestão automática encontrada. Use <strong>Ajustar</strong> para vincular manualmente a um título em aberto.
                        </div>
                      ) : (
                        <div className="overflow-x-auto">
                          <Table>
                            <TableHeader>
                              <TableRow>
                                <TableHead className="w-[110px]">Compatibilidade</TableHead>
                                <TableHead>Título sugerido</TableHead>
                                <TableHead>Cliente / Motivo</TableHead>
                                <TableHead className="w-[110px]">Vencimento</TableHead>
                                <TableHead className="text-right w-[120px]">Valor título</TableHead>
                                <TableHead className="text-right w-[220px]">Ação</TableHead>
                              </TableRow>
                            </TableHeader>
                            <TableBody>
                              {candidates.map((candidate) => {
                                const key = `${group.bank_transaction_id}-${candidate.financial_transaction_id}`;
                                const isMatching = matchingKey === key;
                                const exactMatch = roundCents(Math.abs(group.amount)) === roundCents(Math.abs(candidate.amount));
                                return (
                                  <TableRow key={candidate.financial_transaction_id}>
                                    <TableCell>
                                      <Badge variant="outline" className={cn('font-semibold text-[11px]', scoreBadgeClass(candidate.score))}>
                                        {candidate.score}%
                                      </Badge>
                                    </TableCell>
                                    <TableCell className="font-medium text-sm">
                                      {candidate.description}
                                    </TableCell>
                                    <TableCell className="text-xs text-muted-foreground">
                                      <div>{candidate.client_name || '—'}</div>
                                      <div className="text-[11px]">
                                        {SCORE_REASONS[candidate.reason] || candidate.reason}
                                      </div>
                                    </TableCell>
                                    <TableCell className="text-xs">
                                      {formatFinanceDate(candidate.due_date)}
                                    </TableCell>
                                    <TableCell className="text-right font-medium text-sm">
                                      {formatBRL(candidate.amount)}
                                    </TableCell>
                                    <TableCell className="text-right">
                                      <div className="flex items-center justify-end gap-1.5">
                                        <Button
                                          size="sm"
                                          className="h-7 text-xs"
                                          disabled={isMatching}
                                          onClick={() => handleOneClickMatch(group, candidate)}
                                        >
                                          {isMatching ? (
                                            <Loader2 className="h-3 w-3 mr-1 animate-spin" />
                                          ) : (
                                            <Check className="h-3 w-3 mr-1" />
                                          )}
                                          {exactMatch ? 'Conciliar (1-clique)' : 'Conciliar c/ ajuste'}
                                        </Button>
                                      </div>
                                    </TableCell>
                                  </TableRow>
                                );
                              })}
                            </TableBody>
                          </Table>
                        </div>
                      )}
                    </div>
                  );
                })}
              </div>
            )
          ) : loadingBankTx ? (
            <Skeleton className="h-40 rounded-xl" />
          ) : bankTransactions.length === 0 ? (
            <div className="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground">
              Nenhum lançamento encontrado para este filtro.
            </div>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Data</TableHead>
                  <TableHead>Conta</TableHead>
                  <TableHead>Descrição / Contraparte</TableHead>
                  <TableHead>Canal</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead className="text-right">Valor</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {bankTransactions.map((tx) => {
                  const isCredit = tx.direction === 'credit';
                  const acc = accountsById.get(Number(tx.bank_account_id));
                  return (
                    <TableRow key={tx.id}>
                      <TableCell className="text-xs whitespace-nowrap">{formatDateTime(tx.occurred_at)}</TableCell>
                      <TableCell className="text-xs">{acc?.account_label || `#${tx.bank_account_id}`}</TableCell>
                      <TableCell className="text-sm">
                        <div className="font-medium">{tx.description || '—'}</div>
                        {tx.counterparty_name && (
                          <div className="text-xs text-muted-foreground">{tx.counterparty_name}</div>
                        )}
                      </TableCell>
                      <TableCell>
                        <Badge variant="secondary" className="text-[10px]">
                          {RAIL_LABELS[tx.payment_rail] || tx.payment_rail || '—'}
                        </Badge>
                      </TableCell>
                      <TableCell>
                        <Badge variant="outline" className="text-[11px]">
                          {RECONCILIATION_STATUS_LABELS[tx.reconciliation_status] || tx.reconciliation_status}
                        </Badge>
                      </TableCell>
                      <TableCell className={cn('text-right font-medium text-sm', isCredit ? 'text-emerald-700' : 'text-red-700')}>
                        {isCredit ? '+' : '-'} {formatBRL(tx.amount)}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>

      {/* Admin Webhook Inbox Overview */}
      {isAdmin && (
        <Card>
          <CardHeader className="pb-3">
            <CardTitle className="font-heading text-base flex items-center gap-2">
              <Webhook className="h-4 w-4 text-primary" />
              Eventos de Webhook (Admin)
            </CardTitle>
            <CardDescription>Auditoria de entrada idempotente de eventos Stone e Pagar.me V5</CardDescription>
          </CardHeader>
          <CardContent>
            {loadingWebhooks ? (
              <Skeleton className="h-24 rounded-xl" />
            ) : webhooks.length === 0 ? (
              <p className="text-sm text-muted-foreground">Nenhum webhook recebido até o momento.</p>
            ) : (
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Recebido em</TableHead>
                    <TableHead>Provedor</TableHead>
                    <TableHead>Evento</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead className="text-right">Tentativas</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {webhooks.slice(0, 10).map((evt) => {
                    const meta = WEBHOOK_STATUS_META[evt.status] || WEBHOOK_STATUS_META.pending;
                    return (
                      <TableRow key={evt.id}>
                        <TableCell className="text-xs whitespace-nowrap">{formatDateTime(evt.received_at)}</TableCell>
                        <TableCell className="text-xs uppercase font-medium">{evt.provider}</TableCell>
                        <TableCell className="text-xs font-mono">{evt.event_type}</TableCell>
                        <TableCell>
                          <Badge variant="outline" className={cn('text-[11px]', meta.className)}>
                            {meta.label}
                          </Badge>
                        </TableCell>
                        <TableCell className="text-right text-xs">{evt.attempts ?? 0}</TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            )}
          </CardContent>
        </Card>
      )}

      {/* Dialog: New Bank Account */}
      <Dialog open={newAccountOpen} onOpenChange={setNewAccountOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading">Nova conta bancária</DialogTitle>
            <DialogDescription>Cadastre uma conta para importação OFX ou sincronização automática.</DialogDescription>
          </DialogHeader>
          <form onSubmit={handleCreateAccount} className="space-y-4">
            <div className="space-y-1.5">
              <Label>Nome / Apelido da conta</Label>
              <Input
                placeholder="Ex.: Stone Principal"
                value={newAccountForm.account_label}
                onChange={(e) => setNewAccountForm((prev) => ({ ...prev, account_label: e.target.value }))}
                required
              />
            </div>
            <div className="space-y-1.5">
              <Label>Instituição financeira</Label>
              <Input
                placeholder="Ex.: Stone Pagamentos / Itaú / Banco do Brasil"
                value={newAccountForm.institution_name}
                onChange={(e) => setNewAccountForm((prev) => ({ ...prev, institution_name: e.target.value }))}
                required
              />
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label>Provedor</Label>
                <Select
                  value={newAccountForm.provider}
                  onValueChange={(value) => setNewAccountForm((prev) => ({ ...prev, provider: value }))}
                >
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="ofx">OFX (Arquivo)</SelectItem>
                    <SelectItem value="stone">Stone (API)</SelectItem>
                    <SelectItem value="open_finance">Open Finance</SelectItem>
                    <SelectItem value="manual">Manual</SelectItem>
                  </SelectContent>
                </Select>
              </div>
              <div className="space-y-1.5">
                <Label>Saldo inicial (opcional)</Label>
                <Input
                  type="number"
                  step="0.01"
                  placeholder="0.00"
                  value={newAccountForm.current_balance}
                  onChange={(e) => setNewAccountForm((prev) => ({ ...prev, current_balance: e.target.value }))}
                />
              </div>
            </div>
            <div className="space-y-1.5">
              <Label>ID externo da conta (opcional)</Label>
              <Input
                placeholder="Ex.: acc_123456"
                value={newAccountForm.external_account_id}
                onChange={(e) => setNewAccountForm((prev) => ({ ...prev, external_account_id: e.target.value }))}
              />
            </div>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setNewAccountOpen(false)}>Cancelar</Button>
              <Button type="submit" disabled={creatingAccount}>
                {creatingAccount && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Salvar conta
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog: Import OFX */}
      <Dialog open={!!ofxAccount} onOpenChange={(next) => { if (!next && !importingOfx) setOfxAccount(null); }}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading flex items-center gap-2">
              <FileUp className="h-4 w-4 text-primary" />
              Importar extrato OFX
            </DialogTitle>
            <DialogDescription>
              Conta selecionada: <strong>{ofxAccount?.account_label}</strong> (suporta OFX 1.x SGML e 2.x XML).
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-4 py-2">
            <label className="flex flex-col items-center justify-center gap-2 rounded-lg border border-dashed p-6 cursor-pointer hover:bg-accent/40 transition-colors">
              <FileUp className="h-6 w-6 text-muted-foreground" />
              <span className="text-sm text-muted-foreground text-center">
                {ofxFile ? ofxFile.name : 'Clique para selecionar um arquivo .ofx'}
              </span>
              <input
                type="file"
                accept=".ofx,.OFX,text/plain,application/x-ofx"
                className="hidden"
                onChange={(e) => {
                  setOfxFile(e.target.files?.[0] || null);
                  setOfxSummary(null);
                }}
              />
            </label>
            {ofxSummary && (
              <div className="rounded-lg bg-emerald-50 dark:bg-emerald-950/30 border border-emerald-200 dark:border-emerald-900 p-3 text-xs space-y-1">
                <p className="font-medium text-emerald-800 dark:text-emerald-300">Resumo da importação ({ofxSummary.format})</p>
                <p>Lidos: {ofxSummary.total_parsed} · Novos: {ofxSummary.imported_count} · Duplicados ignorados: {ofxSummary.skipped_count}</p>
                {ofxSummary.updated_balance !== null && ofxSummary.updated_balance !== undefined && (
                  <p>Saldo atualizado: <strong>{formatBRL(ofxSummary.updated_balance)}</strong></p>
                )}
              </div>
            )}
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setOfxAccount(null)} disabled={importingOfx}>Fechar</Button>
            <Button onClick={handleImportOfx} disabled={!ofxFile || importingOfx}>
              {importingOfx && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              Importar arquivo
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Dialog: Connection Credentials (Admin) */}
      <Dialog open={!!connectionAccount} onOpenChange={(next) => { if (!next && !savingConnection) setConnectionAccount(null); }}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading flex items-center gap-2">
              <KeyRound className="h-4 w-4 text-primary" />
              Credenciais da conexão
            </DialogTitle>
            <DialogDescription>
              Conta: <strong>{connectionAccount?.account_label}</strong>. Armazenado com criptografia AES-256-GCM e nunca exibido em texto claro.
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={handleSaveConnection} className="space-y-4">
            <div className="space-y-1.5">
              <Label>Provedor</Label>
              <Select
                value={connectionForm.provider}
                onValueChange={(value) => setConnectionForm((prev) => ({ ...prev, provider: value }))}
              >
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  <SelectItem value="stone">Stone</SelectItem>
                  <SelectItem value="open_finance">Open Finance</SelectItem>
                  <SelectItem value="ofx">OFX</SelectItem>
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-1.5">
              <Label>Credenciais / Token (JSON ou API Key)</Label>
              <Input
                type="password"
                placeholder="Cole o token ou JSON de credenciais"
                value={connectionForm.credentials}
                onChange={(e) => setConnectionForm((prev) => ({ ...prev, credentials: e.target.value }))}
                required
              />
            </div>
            <div className="space-y-1.5">
              <Label>Referência do certificado mTLS (opcional)</Label>
              <Input
                placeholder="Ex.: cert-stone-prod"
                value={connectionForm.certificate_reference}
                onChange={(e) => setConnectionForm((prev) => ({ ...prev, certificate_reference: e.target.value }))}
              />
            </div>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setConnectionAccount(null)}>Cancelar</Button>
              <Button type="submit" disabled={savingConnection}>
                {savingConnection && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Salvar credenciais
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog: Manual Adjustment Reconciliation */}
      <Dialog open={!!adjustState} onOpenChange={(next) => { if (!next && !submittingAdjust) setAdjustState(null); }}>
        <DialogContent className="max-w-lg">
          <DialogHeader>
            <DialogTitle className="font-heading flex items-center gap-2">
              <SlidersHorizontal className="h-4 w-4 text-primary" />
              Conciliação com ajuste
            </DialogTitle>
            <DialogDescription>
              Lançamento bancário: <strong>{adjustState?.group?.description || 'Extrato'}</strong> ·{' '}
              <strong>{formatBRL(adjustState?.group?.amount)}</strong>
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={handleSubmitAdjustment} className="space-y-4">
            <div className="space-y-1.5">
              <Label>Título financeiro (em aberto)</Label>
              <Select
                value={adjustForm.financial_transaction_id}
                onValueChange={(value) => {
                  const tx = openFinancialTransactions.find((item) => String(item.id) === String(value));
                  const bankAmount = roundCents(Math.abs(adjustState?.group?.amount || 0));
                  const finAmount = tx ? roundCents(Math.abs(tx.amount)) : bankAmount;
                  const diff = roundCents(finAmount - bankAmount);
                  setAdjustForm((prev) => ({
                    ...prev,
                    financial_transaction_id: value,
                    allocated_amount: bankAmount.toFixed(2),
                    adjustment_amount: diff.toFixed(2),
                    adjustment_reason: diff === 0 ? 'none' : diff > 0 ? 'desconto' : 'juros_multa',
                  }));
                }}
              >
                <SelectTrigger><SelectValue placeholder="Selecione o título..." /></SelectTrigger>
                <SelectContent>
                  {openFinancialTransactions.map((tx) => (
                    <SelectItem key={tx.id} value={String(tx.id)}>
                      {tx.description} — {formatBRL(tx.amount)} ({formatFinanceDate(tx.due_date)})
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label>Valor alocado (R$)</Label>
                <Input
                  type="number"
                  step="0.01"
                  value={adjustForm.allocated_amount}
                  onChange={(e) => setAdjustForm((prev) => ({ ...prev, allocated_amount: e.target.value }))}
                  required
                />
              </div>
              <div className="space-y-1.5">
                <Label>Valor do ajuste (R$)</Label>
                <Input
                  type="number"
                  step="0.01"
                  value={adjustForm.adjustment_amount}
                  onChange={(e) => setAdjustForm((prev) => ({ ...prev, adjustment_amount: e.target.value }))}
                />
              </div>
            </div>

            <div className="space-y-1.5">
              <Label>Motivo do ajuste</Label>
              <Select
                value={adjustForm.adjustment_reason}
                onValueChange={(value) => setAdjustForm((prev) => ({ ...prev, adjustment_reason: value }))}
              >
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {ADJUSTMENT_REASONS.map((reason) => (
                    <SelectItem key={reason.value} value={reason.value}>
                      {reason.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="rounded-lg border bg-muted/40 p-3 text-xs space-y-1">
              <div className="flex justify-between">
                <span className="text-muted-foreground">Total efetivo (alocado + ajuste):</span>
                <span className="font-semibold">{formatBRL(effectiveAdjustTotal)}</span>
              </div>
              {selectedAdjustFinancial && (
                <div className="flex justify-between">
                  <span className="text-muted-foreground">Valor do título selecionado:</span>
                  <span className="font-semibold">{formatBRL(selectedAdjustFinancial.amount)}</span>
                </div>
              )}
            </div>

            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setAdjustState(null)}>Cancelar</Button>
              <Button type="submit" disabled={submittingAdjust}>
                {submittingAdjust && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Confirmar conciliação
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog: Emit PIX / Boleto Charge (Pagar.me V5) */}
      <Dialog open={chargeDialogOpen} onOpenChange={(next) => { if (!next && !emittingCharge) setChargeDialogOpen(false); }}>
        <DialogContent className="max-w-lg">
          <DialogHeader>
            <DialogTitle className="font-heading flex items-center gap-2">
              <QrCode className="h-4 w-4 text-primary" />
              Emitir cobrança (Pagar.me V5)
            </DialogTitle>
            <DialogDescription>
              Gere um PIX Copia e Cola, Boleto ou cobrança em cartão vinculada a um título a receber em aberto.
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={handleEmitCharge} className="space-y-4">
            <div className="space-y-1.5">
              <Label>Título a receber em aberto</Label>
              <Select
                value={chargeForm.financial_transaction_id}
                onValueChange={(value) => setChargeForm((prev) => ({ ...prev, financial_transaction_id: value }))}
              >
                <SelectTrigger><SelectValue placeholder="Selecione um título..." /></SelectTrigger>
                <SelectContent>
                  {openReceivables.length === 0 ? (
                    <SelectItem value="none" disabled>Nenhum título a receber em aberto</SelectItem>
                  ) : (
                    openReceivables.map((tx) => (
                      <SelectItem key={tx.id} value={String(tx.id)}>
                        {tx.description} — {formatBRL(tx.amount)} ({formatFinanceDate(tx.due_date)})
                      </SelectItem>
                    ))
                  )}
                </SelectContent>
              </Select>
              {selectedChargeTx && (
                <p className="text-[11px] text-muted-foreground">
                  Cliente: {selectedChargeTx.client_name || 'Não informado'} · Valor: {formatBRL(selectedChargeTx.amount)}
                </p>
              )}
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label>Forma de pagamento</Label>
                <Select
                  value={chargeForm.payment_method}
                  onValueChange={(value) => setChargeForm((prev) => ({ ...prev, payment_method: value }))}
                >
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="pix">PIX</SelectItem>
                    <SelectItem value="boleto">Boleto</SelectItem>
                    <SelectItem value="cartao">Cartão</SelectItem>
                  </SelectContent>
                </Select>
              </div>
              <div className="space-y-1.5">
                <Label>Provedor</Label>
                <Select
                  value={chargeForm.provider}
                  onValueChange={(value) => setChargeForm((prev) => ({ ...prev, provider: value }))}
                >
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="pagarme">Pagar.me V5</SelectItem>
                  </SelectContent>
                </Select>
              </div>
            </div>

            {lastCharge && (
              <div className="rounded-lg border border-emerald-200 bg-emerald-50/50 dark:bg-emerald-950/30 dark:border-emerald-900 p-3 space-y-2.5">
                <p className="text-xs font-medium text-emerald-800 dark:text-emerald-300">
                  Cobrança gerada: <span className="font-mono">{lastCharge.external_charge_id}</span>
                </p>
                {lastCharge.pix_copy_paste && (
                  <div className="space-y-1">
                    <Label className="text-[11px]">PIX Copia e Cola</Label>
                    <div className="flex gap-2">
                      <Input readOnly value={lastCharge.pix_copy_paste} className="font-mono text-xs h-8 bg-background" />
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        className="h-8"
                        onClick={() => handleCopy(lastCharge.pix_copy_paste, 'dlg-pix')}
                      >
                        {copiedKey === 'dlg-pix' ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : <Copy className="h-3.5 w-3.5" />}
                      </Button>
                    </div>
                  </div>
                )}
                {lastCharge.boleto_barcode && (
                  <div className="space-y-1">
                    <Label className="text-[11px]">Código de Barras do Boleto</Label>
                    <div className="flex gap-2">
                      <Input readOnly value={lastCharge.boleto_barcode} className="font-mono text-xs h-8 bg-background" />
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        className="h-8"
                        onClick={() => handleCopy(lastCharge.boleto_barcode, 'dlg-boleto')}
                      >
                        {copiedKey === 'dlg-boleto' ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : <Copy className="h-3.5 w-3.5" />}
                      </Button>
                    </div>
                  </div>
                )}
              </div>
            )}

            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setChargeDialogOpen(false)}>Fechar</Button>
              <Button type="submit" disabled={emittingCharge || !chargeForm.financial_transaction_id}>
                {emittingCharge && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Gerar cobrança
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog: Create Subscription (partido_mensal) */}
      <Dialog open={subscriptionDialogOpen} onOpenChange={(next) => { if (!next && !emittingSubscription) setSubscriptionDialogOpen(false); }}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading flex items-center gap-2">
              <Repeat className="h-4 w-4 text-primary" />
              Assinatura recorrente (Partido Mensal)
            </DialogTitle>
            <DialogDescription>
              Cria uma assinatura automática no Pagar.me V5 vinculada ao contrato mensal selecionado.
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={handleCreateSubscription} className="space-y-4">
            <div className="space-y-1.5">
              <Label>Contrato de partido mensal</Label>
              <Select
                value={subscriptionForm.fee_agreement_id}
                onValueChange={(value) => setSubscriptionForm((prev) => ({ ...prev, fee_agreement_id: value }))}
              >
                <SelectTrigger><SelectValue placeholder="Selecione o contrato..." /></SelectTrigger>
                <SelectContent>
                  {monthlyAgreements.map((ag) => (
                    <SelectItem key={ag.id} value={String(ag.id)}>
                      {ag.title || ag.client_name || `Contrato #${ag.id}`} — {formatBRL(ag.total_value)}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label>Forma de pagamento</Label>
                <Select
                  value={subscriptionForm.payment_method}
                  onValueChange={(value) => setSubscriptionForm((prev) => ({ ...prev, payment_method: value }))}
                >
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="pix">PIX</SelectItem>
                    <SelectItem value="boleto">Boleto</SelectItem>
                    <SelectItem value="cartao">Cartão</SelectItem>
                  </SelectContent>
                </Select>
              </div>
              <div className="space-y-1.5">
                <Label>Ciclos (meses)</Label>
                <Input
                  type="number"
                  min="1"
                  max="120"
                  value={subscriptionForm.billing_cycles}
                  onChange={(e) => setSubscriptionForm((prev) => ({ ...prev, billing_cycles: e.target.value }))}
                />
              </div>
            </div>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setSubscriptionDialogOpen(false)}>Cancelar</Button>
              <Button type="submit" disabled={emittingSubscription || !subscriptionForm.fee_agreement_id}>
                {emittingSubscription && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Criar assinatura
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  );
}
