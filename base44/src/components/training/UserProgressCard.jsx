import React from 'react';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { TrendingUp, Award, Clock } from 'lucide-react';

export default function UserProgressCard({ progress }) {
  const recent = [...progress].slice(0, 5);

  const bySubject = progress.reduce((acc, p) => {
    if (!p.subject) return acc;
    if (!acc[p.subject]) acc[p.subject] = { answered: 0, correct: 0 };
    acc[p.subject].answered += p.questions_answered || 0;
    acc[p.subject].correct += p.questions_correct || 0;
    return acc;
  }, {});

  const subjectStats = Object.entries(bySubject)
    .map(([subject, s]) => ({ subject, ...s, accuracy: s.answered > 0 ? Math.round((s.correct / s.answered) * 100) : 0 }))
    .sort((a, b) => b.answered - a.answered)
    .slice(0, 5);

  return (
    <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
      {/* Recent sessions */}
      <div className="bg-card rounded-xl border p-5">
        <div className="flex items-center gap-2 mb-4">
          <Clock className="h-4 w-4 text-primary" />
          <h3 className="font-heading font-semibold text-sm">Sessões Recentes</h3>
        </div>
        <div className="space-y-2.5">
          {recent.map(p => (
            <div key={p.id} className="flex items-center justify-between text-sm">
              <div className="flex-1 min-w-0">
                <p className="truncate font-medium text-xs">{p.exam_name || p.subject || 'Sessão de treino'}</p>
                <p className="text-[11px] text-muted-foreground">
                  {format(new Date(p.session_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}
                </p>
              </div>
              <div className="flex items-center gap-2 flex-shrink-0 ml-3">
                <span className="text-xs text-muted-foreground">{p.questions_correct}/{p.questions_answered}</span>
                <span className="text-xs font-bold text-amber-600">+{p.xp_earned} XP</span>
              </div>
            </div>
          ))}
        </div>
      </div>

      {/* By subject */}
      {subjectStats.length > 0 && (
        <div className="bg-card rounded-xl border p-5">
          <div className="flex items-center gap-2 mb-4">
            <TrendingUp className="h-4 w-4 text-primary" />
            <h3 className="font-heading font-semibold text-sm">Desempenho por Disciplina</h3>
          </div>
          <div className="space-y-3">
            {subjectStats.map(s => (
              <div key={s.subject}>
                <div className="flex items-center justify-between text-xs mb-1">
                  <span className="font-medium truncate">{s.subject}</span>
                  <span className={`font-bold ${s.accuracy >= 70 ? 'text-green-600' : s.accuracy >= 50 ? 'text-amber-600' : 'text-red-500'}`}>
                    {s.accuracy}%
                  </span>
                </div>
                <div className="h-1.5 bg-muted rounded-full overflow-hidden">
                  <div
                    className={`h-full rounded-full transition-all ${s.accuracy >= 70 ? 'bg-green-500' : s.accuracy >= 50 ? 'bg-amber-500' : 'bg-red-400'}`}
                    style={{ width: `${s.accuracy}%` }}
                  />
                </div>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
