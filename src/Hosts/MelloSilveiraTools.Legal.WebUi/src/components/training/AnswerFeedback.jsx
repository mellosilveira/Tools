import React from 'react';
import { cn } from '@/lib/utils';
import { CheckCircle, XCircle, Lightbulb, BookOpen, Award, ThumbsUp, ThumbsDown } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { formatPrize } from './PrizeLadder';

/**
 * Detailed feedback panel shown right after the user answers a question.
 * - Objetiva: shows correct/incorrect, the correct option text, and explanation.
 * - Discursiva: shows expected answer, keywords, explanation, and self-evaluation buttons.
 */
export default function AnswerFeedback({
  question,
  options,
  answerKey,
  userAnswer,
  isCorrect,
  prizeEarned,
  onSelfEvaluate,
}) {
  if (!question) return null;

  const isObjetiva = question.question_type === 'objetiva';
  const correctOption = options.find(o => o.is_correct);

  // Determine status: true=correct, false=incorrect, null=self-eval pending
  const isRight = isCorrect === true;
  const isWrong = isCorrect === false;
  const isPending = isCorrect === null;

  return (
    <div className="mt-4 space-y-3">
      {/* Status banner */}
      <div className={cn(
        'rounded-lg border p-4 flex items-start gap-3',
        isRight && 'border-green-300 bg-green-50',
        isWrong && 'border-red-300 bg-red-50',
        isPending && 'border-blue-200 bg-blue-50'
      )}>
        <div className="flex-shrink-0 mt-0.5">
          {isRight && <CheckCircle className="h-5 w-5 text-green-600" />}
          {isWrong && <XCircle className="h-5 w-5 text-red-500" />}
          {isPending && <Lightbulb className="h-5 w-5 text-blue-500" />}
        </div>
        <div className="flex-1 min-w-0">
          <p className={cn(
            'font-semibold text-sm',
            isRight && 'text-green-800',
            isWrong && 'text-red-700',
            isPending && 'text-blue-800'
          )}>
            {isRight && 'Resposta Correta!'}
            {isWrong && 'Resposta Incorreta'}
            {isPending && 'Compare sua resposta com o gabarito'}
          </p>
          {isRight && prizeEarned > 0 && (
            <p className="text-xs text-green-700 mt-0.5 flex items-center gap-1">
              <Award className="h-3.5 w-3.5" /> {formatPrize(prizeEarned)}
            </p>
          )}
          {isWrong && isObjetiva && correctOption && (
            <p className="text-xs text-red-600 mt-0.5">
              Gabarito: <span className="font-bold">{correctOption.letter}</span> — {correctOption.text}
            </p>
          )}
          {isWrong && isObjetiva && userAnswer && (
            <p className="text-xs text-red-500 mt-0.5">
              Sua resposta: <span className="font-medium">{userAnswer}</span>
            </p>
          )}
        </div>
      </div>

      {/* Discursiva: expected answer + keywords */}
      {isPending && answerKey && (
        <div className="rounded-lg border border-blue-200 bg-blue-50/50 p-4 space-y-2">
          <p className="font-semibold text-sm text-blue-800 flex items-center gap-1.5">
            <BookOpen className="h-4 w-4" /> Resposta Esperada
          </p>
          <p className="text-sm text-blue-700 leading-relaxed">{answerKey.expected_answer}</p>
          {answerKey.keywords?.length > 0 && (
            <div>
              <p className="text-xs font-medium text-blue-600 mb-1">Palavras-chave:</p>
              <div className="flex flex-wrap gap-1">
                {answerKey.keywords.map(k => (
                  <span key={k} className="text-[11px] px-2 py-0.5 bg-blue-100 text-blue-700 rounded-full">{k}</span>
                ))}
              </div>
            </div>
          )}
          {/* Self-evaluation buttons */}
          <div className="pt-2 border-t border-blue-200">
            <p className="text-xs text-blue-600 mb-2">Você acertou a questão?</p>
            <div className="flex gap-2">
              <Button
                size="sm"
                variant="outline"
                className="border-green-300 text-green-700 hover:bg-green-100"
                onClick={() => onSelfEvaluate(true)}
              >
                <ThumbsUp className="h-3.5 w-3.5 mr-1" /> Sim, acertei
              </Button>
              <Button
                size="sm"
                variant="outline"
                className="border-red-300 text-red-600 hover:bg-red-100"
                onClick={() => onSelfEvaluate(false)}
              >
                <ThumbsDown className="h-3.5 w-3.5 mr-1" /> Não, errei
              </Button>
            </div>
          </div>
        </div>
      )}

      {/* Detailed explanation */}
      {question.explanation && (
        <div className="rounded-lg border border-border bg-muted/40 p-4">
          <p className="font-semibold text-sm text-foreground mb-1.5 flex items-center gap-1.5">
            <Lightbulb className="h-4 w-4 text-amber-500" /> Explicação
          </p>
          <p className="text-sm text-muted-foreground leading-relaxed">{question.explanation}</p>
        </div>
      )}
    </div>
  );
}
