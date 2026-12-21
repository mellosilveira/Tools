import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Skeleton } from '@/components/ui/skeleton';
import { Trophy, Zap, Target, Clock, Crown, Medal, TrendingUp } from 'lucide-react';
import { cn } from '@/lib/utils';
import { Navigate } from 'react-router-dom';
import { useAccessControl } from '@/hooks/useAccessControl';
import BackHeader from '@/components/layout/BackHeader';

const MEDAL_STYLES = [
  { bg: 'bg-gradient-to-br from-amber-400 to-amber-600', text: 'text-amber-700', ring: 'ring-amber-400', label: '1º' },
  { bg: 'bg-gradient-to-br from-slate-300 to-slate-500', text: 'text-slate-600', ring: 'ring-slate-400', label: '2º' },
  { bg: 'bg-gradient-to-br from-orange-400 to-orange-700', text: 'text-orange-700', ring: 'ring-orange-400', label: '3º' },
];

const formatTime = (s) => {
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  return h > 0 ? `${h}h${m > 0 ? ` ${m}min` : ''}` : m > 0 ? `${m}min` : `${s}s`;
};

export default function Leaderboard() {
  const { canAccessStudy, isLoading: loadingAccess, currentUser } = useAccessControl();

  const { data: allProgress = [], isLoading } = useQuery({
    queryKey: ['leaderboard-progress'],
    queryFn: () => apiClient.entities.UserProgress.list('-session_date', 500),
  });

  const { data: users = [] } = useQuery({
    queryKey: ['users-list'],
    queryFn: () => apiClient.entities.User.list(),
  });

  if (loadingAccess) return null;
  if (!canAccessStudy) return <Navigate to="/" replace />;

  // Aggregate by user_id
  const byUser = {};
  allProgress.forEach(p => {
    const uid = p.user_id;
    if (!byUser[uid]) {
      byUser[uid] = {
        user_id: uid,
        user_name: p.user_name || '',
        xp: 0,
        correct: 0,
        answered: 0,
        time: 0,
        sessions: 0,
      };
    }
    byUser[uid].xp += p.xp_earned || 0;
    byUser[uid].correct += p.questions_correct || 0;
    byUser[uid].answered += p.questions_answered || 0;
    byUser[uid].time += p.time_spent_seconds || 0;
    byUser[uid].sessions += 1;
  });

  // Fill in user names from User entity if not in progress
  users.forEach(u => {
    if (byUser[u.id] && !byUser[u.id].user_name) {
      byUser[u.id].user_name = u.full_name || u.email || 'Usuário';
    }
  });

  const ranking = Object.values(byUser)
    .map(u => ({
      ...u,
      accuracy: u.answered > 0 ? Math.round((u.correct / u.answered) * 100) : 0,
      displayName: u.user_name || 'Usuário',
    }))
    .sort((a, b) => b.xp - a.xp || b.correct - a.correct);

  const top3 = ranking.slice(0, 3);
  const rest = ranking.slice(3);
  const myRank = ranking.findIndex(u => u.user_id === currentUser?.id);

  if (isLoading) return (
    <div className="space-y-6 max-w-4xl">
      <Skeleton className="h-8 w-48" />
      <div className="grid grid-cols-3 gap-4">
        {[...Array(3)].map((_, i) => <Skeleton key={i} className="h-40 rounded-2xl" />)}
      </div>
      <div className="space-y-2">{[...Array(5)].map((_, i) => <Skeleton key={i} className="h-16 rounded-xl" />)}</div>
    </div>
  );

  return (
    <div className="space-y-6 max-w-4xl">
      <BackHeader title="Ranking" backPath="/training" />
      {/* Header */}
      <div>
        <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
          <Trophy className="h-6 w-6 text-amber-500" /> Ranking de Usuários
        </h1>
        <p className="text-sm text-muted-foreground mt-1">Competição saudável: veja quem está se destacando nos treinos</p>
      </div>

      {ranking.length === 0 ? (
        <div className="py-24 text-center bg-card rounded-2xl border">
          <Trophy className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="font-semibold text-muted-foreground">Nenhuma sessão registrada ainda</p>
          <p className="text-sm text-muted-foreground/60 mt-1">As pontuações aparecerão aqui quando os usuários começarem a treinar</p>
        </div>
      ) : (
        <>
          {/* Podium - Top 3 */}
          {top3.length > 0 && (
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
              {/* Reorder for podium: 2nd, 1st, 3rd on desktop */}
              {[1, 0, 2].filter(i => top3[i]).map(realIdx => {
                const user = top3[realIdx];
                const style = MEDAL_STYLES[realIdx];
                const isFirst = realIdx === 0;
                return (
                  <div
                    key={user.user_id}
                    className={cn(
                      'bg-card rounded-2xl border-2 p-5 flex flex-col items-center text-center transition-all',
                      isFirst ? 'sm:order-2 sm:-mt-4 sm:scale-105 border-amber-300 shadow-lg shadow-amber-100' : 'border-border/60',
                      realIdx === 1 && 'sm:order-1',
                      realIdx === 2 && 'sm:order-3',
                    )}
                  >
                    <div className={cn(
                      'h-14 w-14 rounded-full flex items-center justify-center mb-3 ring-4 ring-offset-2 ring-offset-card',
                      style.bg, style.ring,
                    )}>
                      {isFirst ? <Crown className="h-7 w-7 text-white" /> : <Medal className="h-7 w-7 text-white" />}
                    </div>
                    <p className={cn('text-xs font-bold mb-1', style.text)}>{style.label} Lugar</p>
                    <p className="font-heading font-semibold text-sm truncate max-w-full">{user.displayName}</p>
                    <p className="text-2xl font-bold font-heading text-amber-600 mt-2">{user.xp.toLocaleString('pt-BR')}</p>
                    <p className="text-[11px] text-muted-foreground">XP Total</p>
                    <div className="flex items-center gap-3 mt-3 text-[11px] text-muted-foreground">
                      <span className="flex items-center gap-1"><Target className="h-3 w-3" />{user.accuracy}%</span>
                      <span className="flex items-center gap-1"><Zap className="h-3 w-3" />{user.correct} acertos</span>
                    </div>
                  </div>
                );
              })}
            </div>
          )}

          {/* My position highlight */}
          {myRank >= 0 && (
            <div className="bg-primary/5 border-2 border-primary/20 rounded-xl p-4 flex items-center justify-between">
              <div className="flex items-center gap-3">
                <span className="flex-shrink-0 h-10 w-10 rounded-full bg-primary text-primary-foreground flex items-center justify-center text-sm font-bold">
                  {myRank + 1}º
                </span>
                <div>
                  <p className="font-semibold text-sm">Sua posição</p>
                  <p className="text-xs text-muted-foreground">{ranking[myRank].displayName}</p>
                </div>
              </div>
              <div className="flex items-center gap-4 text-sm">
                <span className="font-bold text-amber-600">{ranking[myRank].xp.toLocaleString('pt-BR')} XP</span>
                <span className="text-muted-foreground hidden sm:inline">{ranking[myRank].accuracy}% acerto</span>
              </div>
            </div>
          )}

          {/* Full ranking list */}
          <div className="bg-card rounded-2xl border overflow-hidden">
            <div className="px-5 py-3.5 border-b flex items-center gap-2">
              <TrendingUp className="h-4 w-4 text-primary" />
              <h3 className="font-heading font-semibold text-sm">Classificação Geral</h3>
            </div>
            <div className="divide-y">
              {rest.map((user, idx) => {
                const position = idx + 4;
                const isMe = user.user_id === currentUser?.id;
                return (
                  <div
                    key={user.user_id}
                    className={cn(
                      'flex items-center gap-4 px-5 py-3.5 text-sm transition-colors',
                      isMe ? 'bg-primary/5' : 'hover:bg-muted/30',
                    )}
                  >
                    <span className="flex-shrink-0 w-8 text-center font-bold text-muted-foreground">{position}º</span>
                    <div className="h-9 w-9 rounded-full bg-muted flex items-center justify-center text-xs font-bold text-muted-foreground flex-shrink-0">
                      {user.displayName.charAt(0).toUpperCase()}
                    </div>
                    <div className="flex-1 min-w-0">
                      <p className="font-medium truncate">
                        {user.displayName}
                        {isMe && <span className="text-xs text-primary ml-2">(Você)</span>}
                      </p>
                      <div className="flex items-center gap-3 text-[11px] text-muted-foreground">
                        <span className="flex items-center gap-1"><Target className="h-3 w-3" />{user.correct}/{user.answered}</span>
                        <span className="flex items-center gap-1"><Clock className="h-3 w-3" />{formatTime(user.time)}</span>
                        <span>{user.sessions} sessõe{user.sessions !== 1 ? 's' : ''}</span>
                      </div>
                    </div>
                    <div className="flex items-center gap-1 flex-shrink-0">
                      <Zap className="h-3.5 w-3.5 text-amber-500" />
                      <span className="font-bold text-amber-600">{user.xp.toLocaleString('pt-BR')}</span>
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        </>
      )}
    </div>
  );
}
