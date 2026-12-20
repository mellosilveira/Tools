import React from 'react';
import { ChevronLeft, ChevronRight, CalendarClock, User, AlertTriangle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { LIFECYCLE, LIFECYCLE_ORDER, DOC_TYPES, contractDaysToExpire } from '@/lib/minutas';

const docTypeLabel = (value) => DOC_TYPES.find((item) => item.value === value)?.label || 'Minuta';

export default function ContractKanban({ contracts, onSelect, onStatusChange }) {
  const columnItems = (status) => contracts
    .filter((contract) => contract.lifecycle_status === status)
    .sort((a, b) => String(b.updated_at || b.created_date || '').localeCompare(String(a.updated_at || a.created_date || '')));

  const move = (contract, direction) => {
    const index = LIFECYCLE_ORDER.indexOf(contract.lifecycle_status);
    const next = LIFECYCLE_ORDER[index + direction];
    if (!next) return;
    onStatusChange?.(contract, next);
  };

  return (
    <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-5 gap-3">
      {LIFECYCLE_ORDER.map((status, columnIndex) => {
        const items = columnItems(status);
        return (
          <div key={status} className="rounded-xl border bg-muted/20 p-2 space-y-2 min-h-[180px]">
            <div className="flex items-center justify-between px-1.5 py-1">
              <span className="text-[11px] font-semibold uppercase tracking-wider text-muted-foreground">
                {LIFECYCLE[status].label}
              </span>
              <span className="text-[11px] text-muted-foreground">{items.length}</span>
            </div>

            {items.length === 0 ? (
              <div className="py-8 text-center text-[11px] text-muted-foreground/70">Nenhum item</div>
            ) : items.map((contract) => {
              const days = contractDaysToExpire(contract);
              const expiring = days !== null && days >= 0 && days <= 30;
              return (
                <div
                  key={contract.id}
                  className="rounded-lg border bg-card p-2.5 space-y-1.5 cursor-pointer hover:shadow-sm transition-shadow"
                  onClick={() => onSelect?.(contract)}
                >
                  <p className="text-xs font-medium leading-snug line-clamp-2">{contract.title}</p>
                  <p className="text-[10px] text-muted-foreground flex items-center gap-1 truncate">
                    <User className="h-3 w-3 flex-shrink-0" /> {contract.client_name || 'Sem cliente'}
                  </p>
                  <p className="text-[10px] text-muted-foreground truncate">{docTypeLabel(contract.doc_type)}</p>
                  {contract.expiration_date && (
                    <p className={cn('text-[10px] flex items-center gap-1', expiring ? 'text-amber-600 font-medium' : 'text-muted-foreground')}>
                      {expiring ? <AlertTriangle className="h-3 w-3" /> : <CalendarClock className="h-3 w-3" />}
                      {new Date(`${String(contract.expiration_date).slice(0, 10)}T12:00:00`).toLocaleDateString('pt-BR')}
                    </p>
                  )}
                  <div className="flex items-center justify-between pt-1">
                    <Button
                      variant="ghost"
                      size="icon"
                      className="h-6 w-6"
                      disabled={columnIndex === 0}
                      onClick={(event) => { event.stopPropagation(); move(contract, -1); }}
                    >
                      <ChevronLeft className="h-3.5 w-3.5" />
                    </Button>
                    <Button
                      variant="ghost"
                      size="icon"
                      className={cn('h-6 w-6', columnIndex === LIFECYCLE_ORDER.length - 1 && 'invisible')}
                      onClick={(event) => { event.stopPropagation(); move(contract, 1); }}
                    >
                      <ChevronRight className="h-3.5 w-3.5" />
                    </Button>
                  </div>
                </div>
              );
            })}
          </div>
        );
      })}
    </div>
  );
}
