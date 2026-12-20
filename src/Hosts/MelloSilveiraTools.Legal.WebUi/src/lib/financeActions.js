import { addDays, format } from 'date-fns';
import { apiClient } from '@/api/entityClient';
import { legalApi } from '@/api/legalApi';
import { toDate } from '@/lib/finance';

export async function createAgreementWithInstallments(payload) {
  return legalApi.finance.createAgreementWithInstallments(payload);
}

export async function settleTransaction(transactionId, payload = {}) {
  return legalApi.finance.settleTransaction(transactionId, payload);
}

export async function createReimbursement(transaction, currentUser) {
  const baseDate = toDate(transaction?.paid_at || transaction?.due_date) || new Date();
  return apiClient.entities.FinancialTransaction.create({
    company_id: transaction?.company_id || currentUser?.company_id || undefined,
    client_id: transaction?.client_id || undefined,
    case_id: transaction?.case_id || undefined,
    transaction_type: 'reembolso_custa',
    category: 'reembolso',
    description: `Reembolso de custa — ${transaction?.description || ''}`.trim(),
    amount: Number(transaction?.amount) || 0,
    due_date: format(addDays(baseDate, 30), 'yyyy-MM-dd'),
    status: 'pendente',
    is_reimbursable: false,
    created_by_user_id: currentUser?.id || undefined,
  });
}

export async function billTimeEntries(entries, _currentUser, { groupByCase = true, dueDate, category } = {}) {
  const ids = (entries || []).map((entry) => Number(entry.id)).filter((id) => Number.isFinite(id) && id > 0);
  if (ids.length === 0) {
    return { transactions: [], total: 0 };
  }

  const result = await legalApi.finance.billTimeEntries({
    timeEntryIds: ids,
    groupByCase,
    dueDate: dueDate || undefined,
    category: category || undefined,
  });

  const transactions = result?.transactions || result?.createdTransactions || [];
  const total = result?.totalBilledAmount ?? result?.total_billed_amount ?? 0;

  return {
    transaction: transactions[0] || result,
    transactions,
    total,
    ...result,
  };
}

export async function logFinancialAction() {
  // Financial mutations emit server-side transactional audit logs automatically.
  return { ok: true };
}
