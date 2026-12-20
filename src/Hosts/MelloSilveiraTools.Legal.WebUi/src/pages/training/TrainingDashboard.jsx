import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate, Navigate } from 'react-router-dom';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  AreaChart, Area, BarChart, Bar, RadarChart, Radar, PolarGrid, PolarAngleAxis,
  PieChart, Pie, Cell, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer, Legend
} from 'recharts';
import { format, subDays, startOfDay, parseISO } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Zap, Target, TrendingUp, Clock, Trophy, Flame, Star,
  BookOpen, ChevronRight, Award, BarChart2
} from 'lucide-react';
import { cn } from '@/lib/utils';
import BackHeader from '@/components/layout/BackHeader';

const COLORS = ['#3b5bdb', '#f59e0b', '#10b981', '#ef4444', '#8b5cf6', '#06b6d4'];

function StatCard({ icon: Icon, label, value, sub, color, bg }) {
  return (
    <div className={cn('rounded-xl p-4 border border-border/40', bg)}>
      <Icon className={cn('h-5 w-5 mb-2', color)} />
      <p className="text-2xl font-bold font-heading">{value}</p>
      <p className="text-xs text-muted-foreground">{label}</p>
      {sub && <p className={cn('text-[11px] font-medium mt-0.5', color)}>{sub}</p>}
    </div>
  );
}

function LevelBadge({ xp }) {
  const level = Math.floor(xp / 100) + 1;
  const xpInLevel = xp % 100;
  const titles = ['Iniciante', 'Aprendiz', 'Praticante', 'Estudioso', 'Avançado', 'Expert', 'Mestre', 'Lenda'];
  const title = titles[Math.min(level - 1, titles.length - 1)];
  return (
    <div className="bg-gradient-to-br from-amber-50 to-amber-100 border border-amber-200 rounded-2xl p-6 flex flex-col items-center justify-center gap-2 text-center">
      <div className="h-16 w-16 rounded-full bg-gradient-to-br from-amber-400 to-amber-600 flex items-center justify-center shadow-lg shadow-amber-200">
        <Trophy className="h-8 w-8 text-white" />
      </div>
      <div>
        <p className="text-3xl font-heading font-bold text-amber-700">Nível {level}</p>
        <p className="text-sm font-medium text-amber-600">{title}</p>
      </div>
      <div className="w-full mt-1">
        <div className="flex justify-between text-[10px] text-amber-600 mb-1">
          <span>{xpInLevel} XP</span><span>100 XP</span>
        </div>
        <div className="h-2 bg-amber-200 rounded-full overflow-hidden">
          <div
            className="h-full bg-gradient-to-r from-amber-400 to-amber-600 rounded-full transition-all duration-700"
            style={{ width: `${xpInLevel}%` }}
          />
        </div>
        <p className="text-[10px] text-amber-500 mt-1">{100 - xpInLevel} XP para o próximo nível</p>
      </div>
    </div>
  );
}

const CustomTooltip = ({ active, payload, label }) => {
  if (!active || !payload?.length) return null;
  return (
    <div className="bg-card border border-border rounded-lg shadow-lg p-3 text-xs">
      <p className="font-semibold mb-1">{label}</p>
      {payload.map((entry, i) => (
        <p key={i} style={{ color: entry.color }} className="font-medium">
          {entry.name}: {entry.value}
        </p>
      ))}
    </div>
  );
};

export default function TrainingDashboard() {
  const navigate = useNavigate();
  const [period, setPeriod] = useState(30);

  const { canAccessStudy, isLoading: loadingAccess, currentUser } = useAccessControl();

  const { data: allProgress = [], isLoading } = useQuery({
    queryKey: ['my-progress-dashboard', currentUser?.id],
    queryFn: () => apiClient.entities.UserProgress.filter({ user_id: currentUser.id }, '-session_date', 500),
    enabled: !!currentUser?.id,
  });

  if (loadingAccess) return null;
  if (!canAccessStudy) return <Navigate to="/" replace />;

  if (isLoading) return (
    <div className="space-y-6 max-w-6xl">
      <Skeleton className="h-8 w-64" />
      <div className="grid grid-cols-2 md:grid-cols-4 gap-3">
        {[...Array(4)].map((_, i) => <Skeleton key={i} className="h-24 rounded-xl" />)}
      </div>
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        {[...Array(4)].map((_, i) => <Skeleton key={i} className="h-64 rounded-xl" />)}
      </div>
    </div>
  );

  // ─── Computed stats ───────────────────────────────────────
  const totalXP = allProgress.reduce((s, p) => s + (p.xp_earned || 0), 0);
  const totalAnswered = allProgress.reduce((s, p) => s + (p.questions_answered || 0), 0);
  const totalCorrect = allProgress.reduce((s, p) => s + (p.questions_correct || 0), 0);
  const totalTime = allProgress.reduce((s, p) => s + (p.time_spent_seconds || 0), 0);
  const accuracy = totalAnswered > 0 ? Math.round((totalCorrect / totalAnswered) * 100) : 0;
  const avgTimePerQ = totalAnswered > 0 ? Math.round(totalTime / totalAnswered) : 0;
  const totalSessions = allProgress.length;

  // ─── XP over last N days ──────────────────────────────────
  const xpByDay = [];
  for (let i = period - 1; i >= 0; i--) {
    const day = startOfDay(subDays(new Date(), i));
    const label = format(day, 'dd/MM', { locale: ptBR });
    const dayXP = allProgress
      .filter(p => startOfDay(new Date(p.session_date)).getTime() === day.getTime())
      .reduce((s, p) => s + (p.xp_earned || 0), 0);
    const dayAnswered = allProgress
      .filter(p => startOfDay(new Date(p.session_date)).getTime() === day.getTime())
      .reduce((s, p) => s + (p.questions_answered || 0), 0);
    xpByDay.push({ date: label, XP: dayXP, Questões: dayAnswered });
  }

  // ─── Cumulative XP ────────────────────────────────────────
  let cumulative = 0;
  const cumulativeXP = xpByDay.map(d => {
    cumulative += d.XP;
    return { date: d.date, 'XP Acumulado': cumulative };
  });

  // ─── By subject ───────────────────────────────────────────
  const bySubject = {};
  allProgress.forEach(p => {
    if (!p.subject) return;
    if (!bySubject[p.subject]) bySubject[p.subject] = { answered: 0, correct: 0, time: 0, xp: 0 };
    bySubject[p.subject].answered += p.questions_answered || 0;
    bySubject[p.subject].correct += p.questions_correct || 0;
    bySubject[p.subject].time += p.time_spent_seconds || 0;
    bySubject[p.subject].xp += p.xp_earned || 0;
  });
  const subjectData = Object.entries(bySubject)
    .map(([subject, s]) => ({
      subject: subject.length > 14 ? subject.slice(0, 14) + '…' : subject,
      fullSubject: subject,
      Acertos: s.answered > 0 ? Math.round((s.correct / s.answered) * 100) : 0,
      Questões: s.answered,
      XP: s.xp,
    }))
    .sort((a, b) => b.Questões - a.Questões)
    .slice(0, 8);

  // ─── Radar data ───────────────────────────────────────────
  const radarData = subjectData.slice(0, 6).map(s => ({ subject: s.subject, Desempenho: s.Acertos }));

  // ─── By exam ─────────────────────────────────────────────
  const byExam = {};
  allProgress.forEach(p => {
    if (!p.exam_name) return;
    if (!byExam[p.exam_name]) byExam[p.exam_name] = { xp: 0, sessions: 0 };
    byExam[p.exam_name].xp += p.xp_earned || 0;
    byExam[p.exam_name].sessions += 1;
  });
  const examPieData = Object.entries(byExam)
    .map(([name, v]) => ({ name: name.length > 20 ? name.slice(0, 20) + '…' : name, value: v.xp, sessions: v.sessions }))
    .sort((a, b) => b.value - a.value)
    .slice(0, 6);

  // ─── Time distribution ────────────────────────────────────
  const recentSessions = [...allProgress]
    .sort((a, b) => new Date(b.session_date) - new Date(a.session_date))
    .slice(0, 10)
    .reverse()
    .map(p => ({
      date: format(new Date(p.session_date), 'dd/MM', { locale: ptBR }),
      'Tempo (min)': Math.round((p.time_spent_seconds || 0) / 60),
      'Acertos': p.questions_correct || 0,
    }));

  const formatTime = (s) => {
    const h = Math.floor(s / 3600);
    const m = Math.floor((s % 3600) / 60);
    return h > 0 ? `${h}h ${m}min` : `${m}min`;
  };

  return (
    <div className="space-y-6 max-w-6xl">
      <BackHeader title="Desempenho" backPath="/training" />
      {/* Header */}
      <div className="flex items-start justify-between flex-wrap gap-3">
        <div>
          <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
            <BarChart2 className="h-6 w-6 text-primary" /> Painel de Desempenho
          </h1>
          <p className="text-sm text-muted-foreground mt-1">Acompanhe sua evolução e progresso nos treinos</p>
        </div>
        <div className="flex gap-2">
          {[7, 30, 90].map(d => (
            <button
              key={d}
              onClick={() => setPeriod(d)}
              className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors ${
                period === d ? 'bg-primary text-primary-foreground' : 'bg-muted text-muted-foreground hover:bg-muted/70'
              }`}
            >
              {d}d
            </button>
          ))}
        </div>
      </div>

      {allProgress.length === 0 ? (
        <div className="py-24 text-center bg-card rounded-2xl border">
          <BarChart2 className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="font-semibold text-muted-foreground">Nenhuma sessão registrada ainda</p>
          <p className="text-sm text-muted-foreground/60 mt-1 mb-6">Complete sua primeira sessão de treino para ver seu progresso aqui</p>
          <button
            onClick={() => navigate('/training')}
            className="inline-flex items-center gap-2 px-4 py-2 bg-primary text-primary-foreground rounded-lg text-sm font-medium hover:bg-primary/90 transition-colors"
          >
            <BookOpen className="h-4 w-4" /> Começar a treinar
          </button>
        </div>
      ) : (
        <>
          {/* Stats row */}
          <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-3">
            <StatCard icon={Zap} label="XP Total" value={totalXP} color="text-amber-500" bg="bg-amber-50" />
            <StatCard icon={Target} label="Questões" value={totalAnswered} color="text-blue-600" bg="bg-blue-50" />
            <StatCard icon={TrendingUp} label="Taxa de Acerto" value={`${accuracy}%`} color="text-green-600" bg="bg-green-50" />
            <StatCard icon={Clock} label="Tempo Total" value={formatTime(totalTime)} color="text-purple-600" bg="bg-purple-50" />
            <StatCard icon={Flame} label="Sessões" value={totalSessions} color="text-orange-500" bg="bg-orange-50" />
            <StatCard icon={Star} label="Média/Questão" value={`${avgTimePerQ}s`} color="text-rose-500" bg="bg-rose-50" />
          </div>

          {/* Level + Cumulative XP */}
          <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
            <LevelBadge xp={totalXP} />
            <div className="md:col-span-2 bg-card rounded-2xl border p-5">
              <h3 className="font-heading font-semibold text-sm mb-4 flex items-center gap-2">
                <Zap className="h-4 w-4 text-amber-500" /> XP Acumulado ({period} dias)
              </h3>
              <ResponsiveContainer width="100%" height={160}>
                <AreaChart data={cumulativeXP}>
                  <defs>
                    <linearGradient id="xpGrad" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#f59e0b" stopOpacity={0.25} />
                      <stop offset="95%" stopColor="#f59e0b" stopOpacity={0} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke="hsl(var(--border))" />
                  <XAxis dataKey="date" tick={{ fontSize: 10 }} tickLine={false} axisLine={false} interval={Math.floor(period / 7)} />
                  <YAxis tick={{ fontSize: 10 }} tickLine={false} axisLine={false} width={36} />
                  <Tooltip content={<CustomTooltip />} />
                  <Area type="monotone" dataKey="XP Acumulado" stroke="#f59e0b" strokeWidth={2} fill="url(#xpGrad)" dot={false} />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          </div>

          {/* XP & Questões por dia */}
          <div className="bg-card rounded-2xl border p-5">
            <h3 className="font-heading font-semibold text-sm mb-4 flex items-center gap-2">
              <BarChart2 className="h-4 w-4 text-primary" /> Atividade Diária ({period} dias)
            </h3>
            <ResponsiveContainer width="100%" height={180}>
              <BarChart data={xpByDay} barGap={2}>
                <CartesianGrid strokeDasharray="3 3" stroke="hsl(var(--border))" />
                <XAxis dataKey="date" tick={{ fontSize: 10 }} tickLine={false} axisLine={false} interval={Math.floor(period / 7)} />
                <YAxis tick={{ fontSize: 10 }} tickLine={false} axisLine={false} width={30} />
                <Tooltip content={<CustomTooltip />} />
                <Legend iconType="circle" iconSize={8} wrapperStyle={{ fontSize: 11 }} />
                <Bar dataKey="XP" fill="#f59e0b" radius={[3, 3, 0, 0]} maxBarSize={20} />
                <Bar dataKey="Questões" fill="#3b5bdb" radius={[3, 3, 0, 0]} maxBarSize={20} />
              </BarChart>
            </ResponsiveContainer>
          </div>

          {/* Subject performance + Radar */}
          {subjectData.length > 0 && (
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div className="bg-card rounded-2xl border p-5">
                <h3 className="font-heading font-semibold text-sm mb-4 flex items-center gap-2">
                  <TrendingUp className="h-4 w-4 text-green-600" /> Acerto por Disciplina
                </h3>
                <ResponsiveContainer width="100%" height={220}>
                  <BarChart data={subjectData} layout="vertical" barSize={14}>
                    <CartesianGrid strokeDasharray="3 3" stroke="hsl(var(--border))" horizontal={false} />
                    <XAxis type="number" domain={[0, 100]} tick={{ fontSize: 10 }} tickLine={false} axisLine={false} unit="%" />
                    <YAxis type="category" dataKey="subject" tick={{ fontSize: 10 }} tickLine={false} axisLine={false} width={90} />
                    <Tooltip content={<CustomTooltip />} formatter={(v) => `${v}%`} />
                    <Bar dataKey="Acertos" radius={[0, 4, 4, 0]}>
                      {subjectData.map((entry, index) => (
                        <Cell key={index} fill={entry.Acertos >= 70 ? '#10b981' : entry.Acertos >= 50 ? '#f59e0b' : '#ef4444'} />
                      ))}
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
              </div>

              {radarData.length >= 3 && (
                <div className="bg-card rounded-2xl border p-5">
                  <h3 className="font-heading font-semibold text-sm mb-4 flex items-center gap-2">
                    <Award className="h-4 w-4 text-purple-600" /> Mapa de Competências
                  </h3>
                  <ResponsiveContainer width="100%" height={220}>
                    <RadarChart data={radarData} margin={{ top: 10, right: 20, bottom: 10, left: 20 }}>
                      <PolarGrid stroke="hsl(var(--border))" />
                      <PolarAngleAxis dataKey="subject" tick={{ fontSize: 10 }} />
                      <Radar name="Desempenho" dataKey="Desempenho" stroke="#3b5bdb" fill="#3b5bdb" fillOpacity={0.2} strokeWidth={2} />
                      <Tooltip content={<CustomTooltip />} />
                    </RadarChart>
                  </ResponsiveContainer>
                </div>
              )}
            </div>
          )}

          {/* Time per session + Exam distribution */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {recentSessions.length > 0 && (
              <div className="bg-card rounded-2xl border p-5">
                <h3 className="font-heading font-semibold text-sm mb-4 flex items-center gap-2">
                  <Clock className="h-4 w-4 text-purple-600" /> Tempo por Sessão (últimas 10)
                </h3>
                <ResponsiveContainer width="100%" height={200}>
                  <AreaChart data={recentSessions}>
                    <defs>
                      <linearGradient id="timeGrad" x1="0" y1="0" x2="0" y2="1">
                        <stop offset="5%" stopColor="#8b5cf6" stopOpacity={0.25} />
                        <stop offset="95%" stopColor="#8b5cf6" stopOpacity={0} />
                      </linearGradient>
                    </defs>
                    <CartesianGrid strokeDasharray="3 3" stroke="hsl(var(--border))" />
                    <XAxis dataKey="date" tick={{ fontSize: 10 }} tickLine={false} axisLine={false} />
                    <YAxis tick={{ fontSize: 10 }} tickLine={false} axisLine={false} width={30} unit="m" />
                    <Tooltip content={<CustomTooltip />} />
                    <Area type="monotone" dataKey="Tempo (min)" stroke="#8b5cf6" strokeWidth={2} fill="url(#timeGrad)" dot={{ r: 3, fill: '#8b5cf6' }} />
                  </AreaChart>
                </ResponsiveContainer>
              </div>
            )}

            {examPieData.length > 0 && (
              <div className="bg-card rounded-2xl border p-5">
                <h3 className="font-heading font-semibold text-sm mb-4 flex items-center gap-2">
                  <Trophy className="h-4 w-4 text-amber-500" /> XP por Prova
                </h3>
                <div className="flex items-center gap-4">
                  <ResponsiveContainer width="100%" height={160}>
                    <PieChart>
                      <Pie data={examPieData} cx="50%" cy="50%" innerRadius={45} outerRadius={70} dataKey="value" paddingAngle={3}>
                        {examPieData.map((_, i) => <Cell key={i} fill={COLORS[i % COLORS.length]} />)}
                      </Pie>
                      <Tooltip formatter={(v, n, p) => [`${v} XP`, p.payload.name]} />
                    </PieChart>
                  </ResponsiveContainer>
                  <div className="flex-shrink-0 space-y-1.5 text-xs min-w-0">
                    {examPieData.map((item, i) => (
                      <div key={i} className="flex items-center gap-1.5">
                        <span className="h-2.5 w-2.5 rounded-full flex-shrink-0" style={{ background: COLORS[i % COLORS.length] }} />
                        <span className="truncate max-w-28 text-muted-foreground">{item.name}</span>
                        <span className="font-bold text-amber-600 flex-shrink-0">{item.value}</span>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            )}
          </div>

          {/* Recent sessions table */}
          <div className="bg-card rounded-2xl border overflow-hidden">
            <div className="p-5 border-b flex items-center justify-between">
              <h3 className="font-heading font-semibold text-sm flex items-center gap-2">
                <Flame className="h-4 w-4 text-orange-500" /> Histórico de Sessões
              </h3>
              <button onClick={() => navigate('/training')} className="text-xs text-primary hover:underline flex items-center gap-1">
                Treinar agora <ChevronRight className="h-3 w-3" />
              </button>
            </div>
            <div className="divide-y">
              {[...allProgress].sort((a, b) => new Date(b.session_date) - new Date(a.session_date)).slice(0, 8).map(p => {
                const acc = p.questions_answered > 0 ? Math.round((p.questions_correct / p.questions_answered) * 100) : 0;
                return (
                  <div key={p.id} className="flex items-center gap-4 px-5 py-3 text-sm hover:bg-muted/30 transition-colors">
                    <div className={cn(
                      'h-8 w-8 rounded-full flex items-center justify-center text-xs font-bold flex-shrink-0',
                      acc >= 70 ? 'bg-green-100 text-green-700' : acc >= 50 ? 'bg-amber-100 text-amber-700' : 'bg-red-100 text-red-600'
                    )}>
                      {acc}%
                    </div>
                    <div className="flex-1 min-w-0">
                      <p className="font-medium truncate text-xs">{p.exam_name || 'Treino Livre'}</p>
                      <p className="text-[11px] text-muted-foreground">
                        {format(new Date(p.session_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}
                        {p.subject && <> · {p.subject}</>}
                      </p>
                    </div>
                    <div className="flex items-center gap-4 flex-shrink-0 text-xs">
                      <span className="text-muted-foreground">{p.questions_correct}/{p.questions_answered}</span>
                      <span className="text-purple-600">{formatTime(p.time_spent_seconds || 0)}</span>
                      <span className="font-bold text-amber-600">+{p.xp_earned} XP</span>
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
