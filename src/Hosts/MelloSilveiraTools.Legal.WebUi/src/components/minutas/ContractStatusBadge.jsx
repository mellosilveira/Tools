import React from 'react';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import { LIFECYCLE } from '@/lib/minutas';

export default function ContractStatusBadge({ status, className }) {
  const config = LIFECYCLE[status] || LIFECYCLE.rascunho;
  return (
    <Badge variant="outline" className={cn('text-[10px] border whitespace-nowrap', config.className, className)}>
      {config.label}
    </Badge>
  );
}
