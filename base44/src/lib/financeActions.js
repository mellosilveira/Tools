import { base44 } from '@/api/base44Client';
import { addDays, format } from 'date-fns';
import { entryAmount } from '@/lib/finance';

export async function createReimbursement(transaction, currentUser) {
  return base44.entities.FinancialTransaction.create({
    company_id: currentUser?.company_id || '',
    client_id: transaction.client_id || '',
    client_name: transaction.client_name || '',
    case_id: transaction.case_id || '',
    case_title: transaction.case_title || '',
    transaction_type: 'reembolso_custa',
    category: 'Custas Judiciais',
    description: `Reembolso de custa — ${transaction.description}`,
    amount: Number(transaction.amount) || 0,
    due_date: format(addDays(new Date(), 30), 'yyyy-MM-dd'),
    status: 'pendente',
    is_reimbursable: false,
    created_by_user_id: currentUser?.id || '',
    created_by_name: currentUser?.full_name || '',
    created_at: new Date().toISOString(),
  });
}

export async function billTimeEntries(entries, currentUser) {
  const total = entries.reduce((sum, entry) => sum + entryAmount(entry), 0);
  const first = entries[0];

  const transaction = await base44.entities.FinancialTransaction.create({
    company_id: currentUser?.company_id || '',
    client_id: first?.client_id || '',
    client_name: first?.client_name || '',
    case_id: first?.case_id || '',
    case_title: first?.case_title || '',
    transaction_type: 'receita_honorario',
    category: 'Honorários Iniciais',
    description: `Horas faturadas — ${entries.length} apontamento${entries.length !== 1 ? 's' : ''}${first?.case_title ? ` · ${first.case_title}` : ''}`,
    amount: Math.round(total * 100) / 100,
    due_date: format(addDays(new Date(), 15), 'yyyy-MM-dd'),
    status: 'pendente',
    is_reimbursable: false,
    created_by_user_id: currentUser?.id || '',
    created_by_name: currentUser?.full_name || '',
    created_at: new Date().toISOString(),
  });

  await base44.entities.TimeEntry.bulkUpdate(
    entries.map(entry => ({ id: entry.id, billing_status: 'faturado' }))
  );

  return { transaction, total };
}

export async function logFinancialAction(action, title, currentUser, referenceId = '') {
  await base44.entities.AuditLog.create({
    action,
    document_id: referenceId || 'financeiro',
    document_title: title,
    document_confidentiality: 'interno',
    user_id: currentUser?.id || 'unknown',
    user_name: currentUser?.full_name || '',
    user_email: currentUser?.email || '',
    company_id: currentUser?.company_id || '',
  });
}
