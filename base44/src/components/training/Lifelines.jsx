import React from 'react';
import { cn } from '@/lib/utils';
import { Scissors, SkipForward, LogOut } from 'lucide-react';
import { formatPrize } from './PrizeLadder';

export default function Lifelines({ lifelines, onFifty, onSkip, onWalkAway, disabled, isObjetiva, walkAwayPrize }) {
  return (
    <div className="flex items-start gap-3 justify-center flex-wrap">
      <button
        onClick={onFifty}
        disabled={disabled || !isObjetiva || lifelines.fifty}
        className={cn(
          'flex flex-col items-center gap-1 px-4 py-2 rounded-xl border-2 transition-all',
          lifelines.fifty || !isObjetiva
            ? 'border-muted opacity-40 cursor-not-allowed'
            : 'border-amber-400/50 hover:bg-amber-50 hover:border-amber-400'
        )}
      >
        <Scissors className="h-5 w-5 text-amber-500" />
        <span className="text-[10px] font-medium">50:50</span>
      </button>

      <button
        onClick={onSkip}
        disabled={disabled || lifelines.skip}
        className={cn(
          'flex flex-col items-center gap-1 px-4 py-2 rounded-xl border-2 transition-all',
          lifelines.skip
            ? 'border-muted opacity-40 cursor-not-allowed'
            : 'border-blue-400/50 hover:bg-blue-50 hover:border-blue-400'
        )}
      >
        <SkipForward className="h-5 w-5 text-blue-500" />
        <span className="text-[10px] font-medium">Pular</span>
      </button>

      <div className="flex flex-col items-center">
        <button
          onClick={onWalkAway}
          disabled={disabled}
          className={cn(
            'flex flex-col items-center gap-1 px-4 py-2 rounded-xl border-2 transition-all',
            'border-red-400/50 hover:bg-red-50 hover:border-red-400'
          )}
        >
          <LogOut className="h-5 w-5 text-red-500" />
          <span className="text-[10px] font-medium">Parar</span>
        </button>
        {walkAwayPrize > 0 && (
          <span className="text-[10px] text-muted-foreground mt-1">{formatPrize(walkAwayPrize)}</span>
        )}
      </div>
    </div>
  );
}
