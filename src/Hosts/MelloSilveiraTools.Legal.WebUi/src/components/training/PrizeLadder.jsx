import React, { useRef, useEffect } from 'react';
import { cn } from '@/lib/utils';
import { Lock } from 'lucide-react';

function niceRound(n) {
  if (n >= 1000000) return Math.round(n / 100000) * 100000;
  if (n >= 100000) return Math.round(n / 10000) * 10000;
  if (n >= 10000) return Math.round(n / 1000) * 1000;
  if (n >= 1000) return Math.round(n / 100) * 100;
  return Math.round(n);
}

function buildPrizeLadder(numLevels) {
  if (numLevels < 2) numLevels = 2;
  const ladder = [];
  const safeHaven1 = Math.max(1, Math.floor(numLevels * 0.5));
  for (let i = 1; i <= numLevels; i++) {
    const exponent = numLevels === 1 ? 1 : (i - 1) / (numLevels - 1);
    const rawPrize = 1000 * Math.pow(1000, exponent);
    ladder.push({
      level: i,
      prize: niceRound(rawPrize),
      safeHaven: i === safeHaven1 || i === numLevels,
    });
  }
  return ladder;
}

export function generatePrizeLadder(numLevels) {
  return buildPrizeLadder(numLevels).reverse();
}

export function getPrizeForLevel(level, numLevels = 10) {
  return buildPrizeLadder(numLevels).find(p => p.level === level)?.prize || 0;
}

export function getSafeHavenPrize(correctCount, numLevels = 10) {
  if (correctCount >= numLevels) return getPrizeForLevel(numLevels, numLevels);
  const safeHaven1 = Math.max(1, Math.floor(numLevels * 0.5));
  if (correctCount >= safeHaven1) return getPrizeForLevel(safeHaven1, numLevels);
  return 0;
}

export function formatPrize(value) {
  return `R$ ${value.toLocaleString('pt-BR')}`;
}

export const PRIZE_LADDER = generatePrizeLadder(10);

export default function PrizeLadder({ ladder = PRIZE_LADDER, currentLevel = 0, wonLevel = 0, maxHeight }) {
  const currentRef = useRef(null);

  useEffect(() => {
    currentRef.current?.scrollIntoView({ block: 'center' });
  }, [currentLevel]);

  return (
    <div className="space-y-0.5 overflow-y-auto" style={maxHeight ? { maxHeight } : undefined}>
      {ladder.map((item) => {
        const isCurrent = item.level === currentLevel;
        const isPassed = item.level < currentLevel;
        const isWon = item.level <= wonLevel && wonLevel > 0;
        return (
          <div
            key={item.level}
            ref={isCurrent ? currentRef : null}
            className={cn(
              'flex items-center justify-between px-3 py-1.5 rounded-md text-xs font-medium transition-all duration-300',
              isCurrent && 'bg-gradient-to-r from-amber-400 to-amber-500 text-amber-950 shadow-md shadow-amber-500/30 scale-[1.03]',
              !isCurrent && (isPassed || isWon) && 'text-green-600 opacity-50',
              !isCurrent && !isPassed && !isWon && 'text-muted-foreground/60',
              item.safeHaven && !isCurrent && !isPassed && !isWon && 'border-l-2 border-amber-400/50'
            )}
          >
            <div className="flex items-center gap-1.5">
              {item.safeHaven && <Lock className="h-3 w-3" />}
              <span className="w-4 text-center">{item.level}</span>
            </div>
            <span className={cn(isCurrent && 'font-bold')}>
              {formatPrize(item.prize)}
            </span>
          </div>
        );
      })}
    </div>
  );
}
