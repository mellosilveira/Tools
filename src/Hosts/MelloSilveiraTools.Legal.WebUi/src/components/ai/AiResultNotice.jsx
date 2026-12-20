import React from 'react';
import { Scale } from 'lucide-react';
import { cn } from '@/lib/utils';
import { AI_DISCLAIMER, PROVIDER_BY_VALUE } from '@/lib/aiProviders';

export default function AiResultNotice({ provider, model, className }) {
  const providerLabel = PROVIDER_BY_VALUE[provider]?.label || provider;

  return (
    <div className={cn('rounded-lg border border-amber-500/30 bg-amber-500/10 p-2.5 flex gap-2', className)}>
      <Scale className="h-3.5 w-3.5 text-amber-600 dark:text-amber-400 flex-shrink-0 mt-0.5" />
      <div className="space-y-0.5">
        <p className="text-[11px] leading-relaxed text-amber-800 dark:text-amber-200">{AI_DISCLAIMER}</p>
        {providerLabel && (
          <p className="text-[10px] text-amber-700/70 dark:text-amber-300/60">
            Provedor: {providerLabel}{model ? ` · ${model}` : ''}
          </p>
        )}
      </div>
    </div>
  );
}
