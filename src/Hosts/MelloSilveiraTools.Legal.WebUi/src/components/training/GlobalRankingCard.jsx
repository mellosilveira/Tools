import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Skeleton } from '@/components/ui/skeleton';
import { Button } from '@/components/ui/button';
import { Trophy, Zap, Crown, Medal, ChevronRight } from 'lucide-react';
import { cn } from '@/lib/utils';

const MEDAL_STYLES = [
  'bg-gradient-to-br from-amber-400 to-amber-600',
  'bg-gradient-to-br from-slate-300 to-slate-500',
  'bg-gradient-to-br from-orange-400 to-orange-700',
];

export default function GlobalRankingCard() {
  const navigate = useNavigate();

  const { data: currentUser } = useQuery({ queryKey: ['me'], queryFn: () => apiClient.auth.me() });

  const { data: allProgress = [], isLoading } = useQuery({
    queryKey: ['global-ranking-progress'],
    queryFn: () => apiClient.entities.UserProgress.list('-session_date', 500),
  });

  const { data: users = [] } = useQuery({
    queryKey: ['users-list-ranking'],
    queryFn: () => apiClient.entities.User.list(),
  });

  const byUser = {};
  allProgress.forEach(p => {
    const uid = p.user_id;
    if (!byUser[uid]) {
      byUser[uid] = { user_id: uid, user_name: p.user_name || '', xp: 0, correct: 0, answered: 0 };
    }
    byUser[uid].xp += p.xp_earned || 0;
    byUser[uid].correct += p.questions_correct || 0;
    byUser[uid].answered += p.questions_answered || 0;
  });

  users.forEach(u => {
    if (byUser[u.id] && !byUser[u.id].user_name) {
      byUser[u.id].user_name = u.full_name || u.email || 'Usuário';
    }
  });

  const ranking = Object.values(byUser)
    .map(u => ({ ...u, displayName: u.user_name || 'Usuário' }))
    .sort((a, b) => b.xp - a.xp || b.correct - a.correct);

  const top5 = ranking.slice(0, 5);
  const myRank = ranking.findIndex(u => u.user_id === currentUser?.id);
  const myData = myRank >= 0 ? ranking[myRank] : null;

  if (isLoading) {
    return <Skeleton className="h-72 rounded-xl" />;
  }

  if (ranking.length === 0) {
    return null;
  }

  return (
    <div className="bg-card rounded-xl border overflow-hidden">
      <div className="px-5 py-3.5 border-b flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Trophy className="h-4 w-4 text-amber-500" />
          <h3 className="font-heading font-semibold text-sm">Ranking Global</h3>
          <span className="text-xs text-muted-foreground">{ranking.length} membros</span>
        </div>
        <Button
          variant="ghost"
          size="sm"
          onClick={() => navigate('/training/leaderboard')}
          className="text-xs gap-1 h-7"
        >
          Ver completo <ChevronRight className="h-3 w-3" />
        </Button>
      </div>

      <div className="divide-y">
        {top5.map((user, idx) => {
          const isMe = user.user_id === currentUser?.id;
          return (
            <div
              key={user.user_id}
              className={cn(
                'flex items-center gap-3 px-5 py-2.5 text-sm transition-colors',
                isMe ? 'bg-primary/5' : 'hover:bg-muted/30',
              )}
            >
              {idx < 3 ? (
                <div className={cn('flex-shrink-0 h-8 w-8 rounded-full flex items-center justify-center', MEDAL_STYLES[idx])}>
                  {idx === 0 ? <Crown className="h-4 w-4 text-white" /> : <Medal className="h-4 w-4 text-white" />}
                </div>
              ) : (
                <span className="flex-shrink-0 w-8 text-center font-bold text-muted-foreground">{idx + 1}º</span>
              )}
              <div className="flex-1 min-w-0">
                <p className="font-medium truncate">
                  {user.displayName}
                  {isMe && <span className="text-xs text-primary ml-2">(Você)</span>}
                </p>
                <p className="text-[11px] text-muted-foreground">{user.correct} acertos</p>
              </div>
              <div className="flex items-center gap-1 flex-shrink-0">
                <Zap className="h-3.5 w-3.5 text-amber-500" />
                <span className="font-bold text-amber-600">{user.xp.toLocaleString('pt-BR')}</span>
              </div>
            </div>
          );
        })}
      </div>

      {myData && myRank >= 5 && (
        <div className="px-5 py-2.5 border-t bg-muted/30 flex items-center justify-between text-sm">
          <span className="text-xs text-muted-foreground">
            Sua posição: <span className="font-bold text-primary">{myRank + 1}º</span> de {ranking.length}
          </span>
          <div className="flex items-center gap-1">
            <Zap className="h-3.5 w-3.5 text-amber-500" />
            <span className="font-bold text-amber-600">{myData.xp.toLocaleString('pt-BR')}</span>
          </div>
        </div>
      )}
    </div>
  );
}
