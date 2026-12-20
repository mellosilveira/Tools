import React from 'react';
import { Button } from '@/components/ui/button';
import { Trophy, AlertTriangle, ArrowLeft, BookOpen, Route } from 'lucide-react';
import BackHeader from '@/components/layout/BackHeader';
import { formatPrize, getPrizeForLevel } from './PrizeLadder';

const MIN_QUESTIONS = 5;
const MAX_QUESTIONS = 50;

export default function SessionStartScreen({ exam, trailTitle, trailSubject, available, numQuestions, setNumQuestions, onStart, onBack, availableSubjects = [], selectedSubjects = [], setSelectedSubjects }) {
  const maxQ = Math.min(MAX_QUESTIONS, available);

  return (
    <div className="max-w-2xl mx-auto space-y-6 pt-8">
      <BackHeader title="Show do Milhão" backPath="/training" />

      <div className="bg-card rounded-xl border p-6 shadow-sm space-y-4">
        <div className="text-center space-y-3">
          <div className="h-16 w-16 rounded-full bg-gradient-to-br from-amber-400 to-amber-600 flex items-center justify-center mx-auto shadow-lg shadow-amber-500/30">
            <Trophy className="h-8 w-8 text-white" />
          </div>
          <h2 className="font-heading text-2xl font-bold">Show do Milhão</h2>
          {exam && (
            <p className="text-sm text-muted-foreground flex items-center justify-center gap-1.5">
              <BookOpen className="h-4 w-4" /> {exam.name}
            </p>
          )}
          {trailTitle && !exam && (
            <p className="text-sm text-muted-foreground flex items-center justify-center gap-1.5">
              <Route className="h-4 w-4" /> {trailTitle}
            </p>
          )}
          {trailSubject && !exam && !trailTitle && (
            <p className="text-sm text-muted-foreground">{trailSubject}</p>
          )}
        </div>

        {/* Topic selector - Show do Milhão free mode */}
        {!exam && !trailTitle && !trailSubject && availableSubjects.length > 0 && (
          <div className="space-y-3 pt-2 border-t">
            <div className="text-center">
              <p className="text-sm font-medium">Escolha os temas</p>
              <p className="text-xs text-muted-foreground">
                {selectedSubjects.length === 0
                  ? 'Todos os temas selecionados'
                  : `${selectedSubjects.length} tema(s) selecionado(s)`}
              </p>
            </div>
            <div className="flex flex-wrap gap-2 justify-center max-h-40 overflow-y-auto p-1">
              {availableSubjects.map(subject => {
                const isSelected = selectedSubjects.includes(subject);
                return (
                  <button
                    key={subject}
                    onClick={() => {
                      if (isSelected) {
                        setSelectedSubjects(prev => prev.filter(s => s !== subject));
                      } else {
                        setSelectedSubjects(prev => [...prev, subject]);
                      }
                    }}
                    className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors ${
                      isSelected
                        ? 'bg-amber-500 text-white'
                        : 'bg-muted text-muted-foreground hover:bg-muted/70'
                    }`}
                  >
                    {subject}
                  </button>
                );
              })}
            </div>
          </div>
        )}

        {available < MIN_QUESTIONS ? (
          <div className="space-y-3 text-center pt-2">
            <AlertTriangle className="h-8 w-8 text-amber-400 mx-auto" />
            <p className="text-sm font-medium text-foreground">
              {available === 0
                ? 'Nenhuma questão disponível para esta prova ou trilha.'
                : `Esta prova tem apenas ${available} questão(ões) disponível(is).`}
            </p>
            <p className="text-xs text-muted-foreground max-w-sm mx-auto">
              Você precisa de pelo menos {MIN_QUESTIONS} questões para jogar. Tente juntar mais temas ou escolher outro tema com mais questões.
            </p>
            <Button variant="outline" onClick={onBack} className="mt-2">
              <ArrowLeft className="h-4 w-4 mr-2" /> Voltar
            </Button>
          </div>
        ) : (
          <>
            <div className="space-y-4 pt-2">
              <p className="text-sm text-muted-foreground text-center">
                <span className="font-semibold text-foreground">{available}</span> questões disponíveis. Quantas você quer responder?
              </p>
              <div className="flex items-center justify-center gap-4">
                <input
                  type="range"
                  min={MIN_QUESTIONS}
                  max={maxQ}
                  value={Math.min(numQuestions, maxQ)}
                  onChange={e => setNumQuestions(Number(e.target.value))}
                  className="w-56 accent-amber-500 cursor-pointer"
                />
                <span className="text-3xl font-bold font-heading text-amber-600 w-12 text-center">
                  {Math.min(numQuestions, maxQ)}
                </span>
              </div>
              <div className="flex items-center justify-between text-xs text-muted-foreground px-8">
                <span>Mín: {MIN_QUESTIONS}</span>
                <span>Máx: {maxQ}</span>
              </div>
            </div>

            <div className="bg-gradient-to-r from-amber-50 to-amber-100 dark:from-amber-950/30 dark:to-amber-900/20 rounded-lg border border-amber-200 p-4 text-center">
              <p className="text-xs text-muted-foreground mb-1">Prêmio máximo se acertar todas:</p>
              <p className="text-xl font-bold font-heading text-amber-600">
                {formatPrize(getPrizeForLevel(Math.min(numQuestions, maxQ), Math.min(numQuestions, maxQ)))}
              </p>
            </div>

            <div className="flex justify-center">
              <Button
                className="bg-gradient-to-r from-amber-500 to-amber-600 hover:from-amber-600 hover:to-amber-700"
                onClick={onStart}
              >
                <Trophy className="h-4 w-4 mr-2" /> Começar a Jogar
              </Button>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
