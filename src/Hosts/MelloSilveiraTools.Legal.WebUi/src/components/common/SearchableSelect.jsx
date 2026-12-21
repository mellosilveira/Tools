import React, { useMemo, useState } from 'react';
import { Check, ChevronsUpDown, Search, X } from 'lucide-react';
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';

export default function SearchableSelect({
  items = [],
  value,
  onChange,
  placeholder = 'Selecione...',
  emptyText = 'Nenhum resultado',
  disabled = false,
  className,
}) {
  const [open, setOpen] = useState(false);
  const [term, setTerm] = useState('');
  const selected = items.find(item => item.value === value);

  const filtered = useMemo(() => {
    const q = term.trim().toLowerCase();
    if (!q) return items;
    return items.filter(item => `${item.label} ${item.sublabel || ''}`.toLowerCase().includes(q));
  }, [items, term]);

  return (
    <Popover open={open} onOpenChange={(next) => { setOpen(next); if (!next) setTerm(''); }}>
      <PopoverTrigger asChild>
        <Button
          type="button"
          variant="outline"
          role="combobox"
          disabled={disabled}
          className={cn('w-full justify-between font-normal', !selected && 'text-muted-foreground', className)}
        >
          <span className="truncate">{selected ? selected.label : placeholder}</span>
          <ChevronsUpDown className="h-4 w-4 opacity-50 flex-shrink-0" />
        </Button>
      </PopoverTrigger>
      <PopoverContent className="p-0 w-[var(--radix-popover-trigger-width)] min-w-[240px]" align="start">
        <div className="flex items-center gap-2 border-b px-3 py-2">
          <Search className="h-3.5 w-3.5 text-muted-foreground" />
          <input
            autoFocus
            value={term}
            onChange={e => setTerm(e.target.value)}
            placeholder="Buscar..."
            className="flex-1 bg-transparent text-sm outline-none"
          />
        </div>
        <div className="max-h-64 overflow-y-auto py-1">
          {value && (
            <button
              type="button"
              onClick={() => { onChange(''); setOpen(false); }}
              className="flex w-full items-center gap-2 px-3 py-2 text-xs text-muted-foreground hover:bg-accent"
            >
              <X className="h-3 w-3" /> Limpar seleção
            </button>
          )}
          {filtered.length === 0 ? (
            <p className="px-3 py-6 text-center text-xs text-muted-foreground">{emptyText}</p>
          ) : (
            filtered.map(item => (
              <button
                key={item.value}
                type="button"
                onClick={() => { onChange(item.value); setOpen(false); }}
                className={cn(
                  'flex w-full items-start gap-2 px-3 py-2 text-left text-sm hover:bg-accent',
                  item.value === value && 'bg-accent/60'
                )}
              >
                <Check className={cn('h-3.5 w-3.5 mt-0.5 flex-shrink-0', item.value === value ? 'text-primary opacity-100' : 'opacity-0')} />
                <span className="min-w-0">
                  <span className="block truncate font-medium">{item.label}</span>
                  {item.sublabel && <span className="block truncate text-[11px] text-muted-foreground">{item.sublabel}</span>}
                </span>
              </button>
            ))
          )}
        </div>
      </PopoverContent>
    </Popover>
  );
}
