import React from 'react';
import { cn } from '@/lib/utils';
import { TEMPLATE_VARIABLES } from '@/lib/minutas';

export default function VariableChips({ onInsert, className }) {
  return (
    <div className={cn('flex flex-wrap gap-1.5', className)}>
      {TEMPLATE_VARIABLES.map((variable) => (
        <button
          key={variable.token}
          type="button"
          title={`Inserir ${variable.token}`}
          onClick={() => onInsert(variable.token)}
          className="text-[11px] font-mono px-2 py-1 rounded-md border border-border bg-muted/40 text-muted-foreground hover:text-primary hover:border-primary/40 hover:bg-primary/5 transition-colors"
        >
          {variable.token}
        </button>
      ))}
    </div>
  );
}
